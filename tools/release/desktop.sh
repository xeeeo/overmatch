#!/usr/bin/env bash
# Run on macOS with Xcode command line tools and the matching Godot Mono templates.
set -euo pipefail
cd "$(git rev-parse --show-toplevel)"
mkdir "${1:?Pass a fresh destination directory outside the worktree}"
out="$(cd "$1" && pwd -P)"
rev=$(git rev-parse HEAD)
engine=${GODOT_BIN:-godot-mono}
mkdir "$out/source" "$out/packages"
git archive "$rev" | tar -xf - -C "$out/source"
cd "$out/source"
version=$(sed -n 's/^config\/version="\(.*\)"$/\1/p' game/project.godot)
test -n "$version"
echo "$rev" > "$out/revision"
dotnet test sim.tests -c Release
dotnet build game/Overmatch.csproj
"$engine" --headless --path game --import
mkdir -p build/macos build/windows
"$engine" --headless --path game --export-release macOS
"$engine" --headless --path game --export-release Windows
python3 tools/obc/check_exports.py
ditto -x -k build/macos/Overmatch.zip "$out/mac"
app="$out/mac/Overmatch.app"
codesign --verify --deep --strict "$app"
for arch in x86_64 arm64; do
    lipo -verify_arch "$arch" "$app/Contents/MacOS/Overmatch"
    test -s "$app/Contents/Resources/data_Overmatch_macos_$arch/Overmatch.dll"
done
test -s "$app/Contents/Resources/Overmatch.pck"
python3 tools/release/check_windows.py build/windows
mkdir "$out/notices"
cp LICENSE LICENSE-ASSETS CREDITS.md game/ui/command/assets/fonts/OFL-*.txt "$out/notices/"
"$engine" --headless --path game --script "$PWD/tools/release/notices.gd" -- "$out/notices/Godot.txt"
test -s "$out/notices/Godot.txt"
for platform in macOS-universal Windows-x64; do
    if [[ $platform = macOS-universal ]]; then
        folder="$out/mac"
        rid=osx-arm64
    else
        folder="$out/Overmatch"
        cp -R build/windows "$folder"
        rid=win-x64
    fi
    cp -R "$out/notices" "$folder/Licences"
    deps=$(find "$folder" -name Overmatch.deps.json -print -quit)
    runtime=$(python3 - "$deps" <<'PY'
import json, sys
libs=json.load(open(sys.argv[1]))["libraries"]
print(next(k.split("/")[-1] for k in libs if "microsoft.netcore.app.runtime." in k.lower()))
PY
)
    pack="${NUGET_PACKAGES:-$HOME/.nuget/packages}/microsoft.netcore.app.runtime.$rid/$runtime"
    for text in LICENSE.TXT THIRD-PARTY-NOTICES.TXT; do
        cp "$pack/$text" "$folder/Licences/Dotnet-$text"
    done
    {
        echo "Overmatch $version / $platform"
        echo "Corresponding source and build tools: https://github.com/xeeeo/overmatch/tree/$rev"
        echo
        cat docs/operations/broken-crossing/PLAY.md
    } > "$folder/Play.txt"
    zip="$out/packages/Overmatch-$version-$platform.zip"
    if [[ $platform = macOS-universal ]]; then
        ditto --norsrc -c -k "$folder" "$zip"
    else
        ditto --norsrc -c -k --keepParent "$folder" "$zip"
    fi
    unzip -tq "$zip"
done
cd "$out/packages"
shasum -a 256 *.zip > SHA256SUMS.txt
shasum -a 256 -c SHA256SUMS.txt
