#!/usr/bin/env bash
# Сборка для Linux: AppImage и .deb (x86_64).
# Использование: packaging/linux/build.sh <версия> <папка для результата>
set -euo pipefail
VERSION="${1:-2.2.0}"
OUT="$(realpath -m "${2:-dist}")"
HERE="$(cd "$(dirname "$0")" && pwd)"
CROSS="$(cd "$HERE/../.." && pwd)"
WORK="$(mktemp -d)"
mkdir -p "$OUT"

dotnet publish "$CROSS/Screenshoter/Screenshoter.csproj" -c Release -r linux-x64 --self-contained \
  -p:Version="$VERSION" -p:PublishReadyToRun=true -p:DebugType=none -o "$WORK/app"
chmod +x "$WORK/app/klatsk"

icons() {   # $1 — корень, куда положить значки hicolor
  for s in 16 32 64 256; do
    install -Dm644 "$CROSS/Screenshoter/Assets/icon-$s.png" "$1/usr/share/icons/hicolor/${s}x${s}/apps/klatsk.png"
  done
}

# ---------- AppImage ----------
APPDIR="$WORK/AppDir"
mkdir -p "$APPDIR/usr/lib"
cp -a "$WORK/app" "$APPDIR/usr/lib/klatsk"
icons "$APPDIR"
install -Dm644 "$HERE/klatsk.desktop" "$APPDIR/usr/share/applications/klatsk.desktop"
cp "$HERE/klatsk.desktop" "$APPDIR/klatsk.desktop"
cp "$CROSS/Screenshoter/Assets/icon-256.png" "$APPDIR/klatsk.png"
cat > "$APPDIR/AppRun" <<'RUN'
#!/bin/sh
HERE="$(dirname "$(readlink -f "$0")")"
exec "$HERE/usr/lib/klatsk/klatsk" "$@"
RUN
chmod +x "$APPDIR/AppRun"

TOOL="$WORK/appimagetool"
curl -fsSL -o "$TOOL" https://github.com/AppImage/appimagetool/releases/download/1.9.0/appimagetool-x86_64.AppImage
chmod +x "$TOOL"
ARCH=x86_64 APPIMAGE_EXTRACT_AND_RUN=1 "$TOOL" --no-appstream "$APPDIR" "$OUT/Klatsk-x86_64.AppImage"

# ---------- .deb ----------
PKG="$WORK/deb"
mkdir -p "$PKG/DEBIAN" "$PKG/opt" "$PKG/usr/bin"
cp -a "$WORK/app" "$PKG/opt/klatsk"
ln -s /opt/klatsk/klatsk "$PKG/usr/bin/klatsk"
icons "$PKG"
install -Dm644 "$HERE/klatsk.desktop" "$PKG/usr/share/applications/klatsk.desktop"
SIZE=$(du -sk "$PKG" | cut -f1)
cat > "$PKG/DEBIAN/control" <<CTRL
Package: klatsk
Version: $VERSION
Section: graphics
Priority: optional
Architecture: amd64
Installed-Size: $SIZE
Maintainer: BusinBurg <https://github.com/BusinBurg/Klatsk>
Depends: libc6, libgcc-s1, libstdc++6, zlib1g, libx11-6, libice6, libsm6, libfontconfig1
Recommends: xclip, wl-clipboard, xdg-desktop-portal, xdg-utils
Provides: screenshoter
Conflicts: screenshoter
Replaces: screenshoter
Homepage: https://github.com/BusinBurg/Klatsk
Description: Screenshot tool with an editor
 Capture an area, a window or the whole screen, draw on it
 (pen, highlighter, arrows, shapes, text, mosaic) and copy or save.
 15 interface languages.
CTRL
dpkg-deb --root-owner-group --build "$PKG" "$OUT/klatsk_${VERSION}_amd64.deb"

rm -rf "$WORK"
ls -la "$OUT"
