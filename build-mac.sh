#!/bin/bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")" && pwd)"
PROJECT="$ROOT/TermDeck.MacHost/TermDeck.MacHost.csproj"
PUBLISH="$ROOT/publish-mac-arm64"
APP="$ROOT/out/TermDeck.app"

echo "Building TermDeck for Apple Silicon..."
rm -rf "$PUBLISH" "$APP"
dotnet publish "$PROJECT" -c Release -r osx-arm64 --self-contained true -o "$PUBLISH"

mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp -R "$PUBLISH/." "$APP/Contents/MacOS/"
cat > "$APP/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>CFBundleName</key><string>TermDeck</string>
  <key>CFBundleDisplayName</key><string>TermDeck</string>
  <key>CFBundleIdentifier</key><string>app.termdeck.desktop</string>
  <key>CFBundleVersion</key><string>0.1.0</string>
  <key>CFBundleShortVersionString</key><string>0.1.0</string>
  <key>CFBundleExecutable</key><string>TermDeck</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>LSMinimumSystemVersion</key><string>11.0</string>
  <key>NSHighResolutionCapable</key><true/>
</dict></plist>
PLIST
chmod +x "$APP/Contents/MacOS/TermDeck"

echo
echo "Built: $APP"
echo "Open it with:"
echo "  open \"$APP\""
