#!/usr/bin/env bash
# Produce an unsigned iPad-only app and a portable Xcode project from a clean commit.
set -euo pipefail
cd "$(git rev-parse --show-toplevel)"
out=${1:?Supply a fresh output directory}
mkdir "$out"
out="$(cd "$out" && pwd -P)"
engine="${GODOT_BIN:-godot-mono}"
git rev-parse HEAD >"$out/revision"
mkdir "$out/source" "$out/project"
git archive HEAD | tar -x -C "$out/source"
(
    cd "$out/source"
    dotnet build game/Overmatch.csproj
    "$engine" --headless --path game --import
    "$engine" --headless --path game --export-release iPad "$out/project/Overmatch.zip"
)
cd "$out/project"
# Godot requires a nonempty team string even for project-only exports. Never select a team.
python3 - <<'PY'
from pathlib import Path
import plistlib
project = Path("Overmatch.xcodeproj/project.pbxproj")
project.write_text(project.read_text().replace("DEVELOPMENT_TEAM = UNSIGNED00;", 'DEVELOPMENT_TEAM = "";')
                   .replace('"Apple Distribution"', '"Apple Development"'))
scheme = Path("Overmatch.xcodeproj/xcshareddata/xcschemes/Overmatch.xcscheme")
scheme.write_text(scheme.read_text().replace('buildConfiguration = "Debug"', 'buildConfiguration = "Release"'))
for path in (Path("Overmatch/export_options.plist"), Path("Overmatch/Overmatch-Info.plist")):
    p = plistlib.loads(path.read_bytes())
    p.pop("teamID", None)
    if path.name == "Overmatch-Info.plist":
        p["NSLocalNetworkUsageDescription"] = "Join a private Overmatch skirmish hosted by a computer on your local network."
    for key in ["NSCameraUsageDescription", "NSPhotoLibraryUsageDescription", "NSMicrophoneUsageDescription"]:
        if p.get(key) == "":
            del p[key]
    if "UISupportedInterfaceOrientations~ipad" in p:
        p["UISupportedInterfaceOrientations~ipad"] = ["UIInterfaceOrientationLandscapeLeft", "UIInterfaceOrientationLandscapeRight"]
    path.write_bytes(plistlib.dumps(p))
PY
xcodebuild -project Overmatch.xcodeproj -scheme Overmatch -configuration Release \
    -destination 'generic/platform=iOS' -derivedDataPath "$out/Derived" \
    CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO DEVELOPMENT_TEAM= build
app="$out/Derived/Build/Products/Release-iphoneos/Overmatch.app"
test -s "$app/Overmatch.pck"
test -s "$app/icudt.dat"
framework="$app/Frameworks/Overmatch.framework/Overmatch"
lipo -verify_arch arm64 "$app/Overmatch"
lipo -verify_arch arm64 "$framework"
nm -gU "$framework" | grep ' _godotsharp_game_main_init$'
otool -L "$app/Overmatch" | grep '@rpath/Overmatch.framework/Overmatch'
python3 - "$app" <<'PY'
import sys, plistlib, pathlib
app = pathlib.Path(sys.argv[1])
p = plistlib.loads((app/'Info.plist').read_bytes())
assert p['UIDeviceFamily'] == [2] and p['DTPlatformName'] == 'iphoneos'
assert len(p['UISupportedInterfaceOrientations~ipad']) == 2
assert p["NSLocalNetworkUsageDescription"]
assert not (app/'embedded.mobileprovision').exists()
print("Verified unsigned iPad build", p['MinimumOSVersion'], app)
PY
