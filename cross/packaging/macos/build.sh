#!/usr/bin/env bash
# Сборка для macOS: Screenshoter.app в .dmg для Apple Silicon и Intel.
# Использование: packaging/macos/build.sh <версия> <папка для результата>
set -euo pipefail
VERSION="${1:-2.0.0}"
OUT="$(cd "$(dirname "${2:-dist}")" && pwd)/$(basename "${2:-dist}")"
HERE="$(cd "$(dirname "$0")" && pwd)"
CROSS="$(cd "$HERE/../.." && pwd)"
WORK="$(mktemp -d)"
mkdir -p "$OUT"

# Значок .icns из PNG
ICONSET="$WORK/screenshoter.iconset"
mkdir -p "$ICONSET"
SRC="$CROSS/Screenshoter/Assets/icon-256.png"
for s in 16 32 128 256; do
  sips -z $s $s "$SRC" --out "$ICONSET/icon_${s}x${s}.png" >/dev/null
  d=$((s * 2)); [ $d -le 256 ] && sips -z $d $d "$SRC" --out "$ICONSET/icon_${s}x${s}@2x.png" >/dev/null
done
iconutil -c icns "$ICONSET" -o "$WORK/screenshoter.icns"

for RID in osx-arm64 osx-x64; do
  ARCH="${RID#osx-}"
  dotnet publish "$CROSS/Screenshoter/Screenshoter.csproj" -c Release -r "$RID" --self-contained \
    -p:Version="$VERSION" -p:UseAppHost=true -p:DebugType=none -o "$WORK/$RID"

  APP="$WORK/dmg-$ARCH/Screenshoter.app"
  mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
  cp -a "$WORK/$RID/." "$APP/Contents/MacOS/"
  chmod +x "$APP/Contents/MacOS/screenshoter"
  sed "s/@VERSION@/$VERSION/g" "$HERE/Info.plist" > "$APP/Contents/Info.plist"
  cp "$WORK/screenshoter.icns" "$APP/Contents/Resources/screenshoter.icns"

  # Подпись «ad hoc»: без неё Apple Silicon не запустит программу.
  # Платной подписи Apple нет, поэтому при первом запуске нужно «Открыть» через правый щелчок.
  codesign --force --deep --sign - "$APP"
  codesign --verify --deep "$APP"

  ln -s /Applications "$WORK/dmg-$ARCH/Applications"
  hdiutil create -volname "Screenshoter" -srcfolder "$WORK/dmg-$ARCH" -ov -format UDZO "$OUT/Screenshoter-mac-$ARCH.dmg"
  (cd "$WORK/dmg-$ARCH" && ditto -c -k --keepParent Screenshoter.app "$OUT/Screenshoter-mac-$ARCH.app.zip")
done

rm -rf "$WORK"
ls -la "$OUT"
