#!/usr/bin/env bash
# Sign an existing build for a development iPad with locally available Xcode assets.
set -euo pipefail
out="$(cd "${1:?Supply the output directory from build.sh}" && pwd -P)"
device=${2:?Supply a paired development iPad name or identifier}
team=${DEVELOPMENT_TEAM:?Set DEVELOPMENT_TEAM to your existing Apple team ID}
cd "$out/project"
xcodebuild -project Overmatch.xcodeproj -scheme Overmatch -configuration Release \
    -destination 'generic/platform=iOS' -derivedDataPath "$out/Signed" \
    CODE_SIGN_STYLE=Automatic DEVELOPMENT_TEAM="$team" CODE_SIGN_IDENTITY="Apple Development" build
app="$out/Signed/Build/Products/Release-iphoneos/Overmatch.app"
codesign --verify --deep --strict "$app"
test -n "$(plutil -extract NSLocalNetworkUsageDescription raw "$app/Info.plist")"
test "$(plutil -extract CFBundleIdentifier raw "$app/Info.plist")" = net.xeeeo.overmatch
xcrun devicectl device install app --device "$device" "$app" --timeout 90
