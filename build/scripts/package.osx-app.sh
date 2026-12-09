#!/usr/bin/env bash

set -euo pipefail

cd build

APP="SourceGit K.app"

mkdir -p "$APP/Contents/Resources"
mv SourceGit "$APP/Contents/MacOS"
cp resources/app/App.icns "$APP/Contents/Resources/App.icns"
sed "s/SOURCE_GIT_VERSION/$VERSION/g" resources/app/App.plist > "$APP/Contents/Info.plist"
rm -rf "$APP"/Contents/MacOS/{SourceGit.dsym,*.pdb}

case "$RUNTIME" in
  osx-arm64) ARCH=arm64 ;;
  osx-x64)   ARCH=x86_64 ;;
  *) echo "Unsupported RUNTIME: $RUNTIME" >&2; exit 1 ;;
esac

# Both macOS builds run on Intel runners: make sure the app has the expected architecture.
lipo "$APP/Contents/MacOS/SourceGit" -verify_arch "$ARCH"

clang -arch "$ARCH" ../tools/setsid-macos/setsid.c -o "$APP/Contents/MacOS/setsid" -mmacosx-version-min=13.0
codesign --force --deep --sign - "$APP"
codesign --verify --deep --strict --verbose=2 "$APP"

zip "sourcegitk_$VERSION.$RUNTIME.zip" -r "$APP"
