#!/bin/bash
set -euo pipefail

cd "$(dirname "$0")"

APP="dist/AGoT_UA.app"

mkdir -p "$APP/Contents/MacOS"
mkdir -p "$APP/Contents/Resources/bin/arm64"
mkdir -p "$APP/Contents/Resources/bin/x64"

cp GUI/Info.plist "$APP/Contents/"

cp GUI/AppIcon.icns "$APP/Contents/Resources/"

cp publish/osx-arm64/AGoT_UA \
    "$APP/Contents/Resources/bin/arm64/"

cp publish/osx-x64/AGoT_UA \
    "$APP/Contents/Resources/bin/x64/"

cp -R Licenses "$APP/Contents/Resources/"
cp README.md "$APP/Contents/Resources/"

swiftc -O -parse-as-library \
    -target arm64-apple-macos13.0 \
    GUI/main.swift \
    -o dist/gui-arm64

swiftc -O -parse-as-library \
    -target x86_64-apple-macos13.0 \
    GUI/main.swift \
    -o dist/gui-x64

lipo -create \
    dist/gui-arm64 \
    dist/gui-x64 \
    -output "$APP/Contents/MacOS/AGoT_UA_GUI"

chmod +x "$APP/Contents/MacOS/AGoT_UA_GUI"
chmod +x "$APP/Contents/Resources/bin/arm64/AGoT_UA"
chmod +x "$APP/Contents/Resources/bin/x64/AGoT_UA"

codesign --force --sign - \
    "$APP/Contents/Resources/bin/arm64/AGoT_UA"

codesign --force --sign - \
    "$APP/Contents/Resources/bin/x64/AGoT_UA"

codesign --force --sign - "$APP"

codesign --verify --deep --strict --verbose=2 "$APP"

rm dist/gui-arm64 dist/gui-x64

echo "Application built successfully."
