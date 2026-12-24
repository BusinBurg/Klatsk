#!/usr/bin/env bash
# Сквозная проверка готового AppImage на виртуальном X-сервере:
# глобальная клавиша → экран выбора → выделение мышью → сохранение файла.
# Нужны: Xvfb, openbox, xdotool, xmessage, imagemagick, dbus-run-session.
# Использование: packaging/linux/e2e.sh <путь к AppImage> <папка для снимков>
set -euo pipefail
APP="$(realpath "$1")"
SHOTS="$(realpath -m "${2:-e2e}")"
mkdir -p "$SHOTS"
export APPIMAGE_EXTRACT_AND_RUN=1
export HOME="$(mktemp -d)"
# На машинах GitHub XDG_CONFIG_HOME указывает в настоящий домашний каталог
export XDG_CONFIG_HOME="$HOME/.config"
unset XDG_DOWNLOAD_DIR
export DISPLAY=:99
unset WAYLAND_DISPLAY
export XDG_SESSION_TYPE=x11

Xvfb :99 -screen 0 1280x800x24 >/dev/null 2>&1 &
sleep 2
openbox >/dev/null 2>&1 &
sleep 1
xmessage -geometry 420x160+300+200 "Hello from Klatsk CI" &
sleep 1

# Настройки заранее, чтобы при первом запуске не открывалось окно настроек
# Папка со старым именем программы: заодно проверяем перенос настроек
CONF="$HOME/.config/Screenshoter"
mkdir -p "$CONF"
printf 'area=Ctrl+Shift+D1\nfull=Ctrl+Shift+D2\nwindow=Ctrl+Shift+D3\nanimations=0\nnotify=1\n' > "$CONF/settings.ini"

"$APP" --version
"$APP" --tray > "$SHOTS/app.log" 2>&1 &
sleep 8
import -window root "$SHOTS/0-desktop.png"

# Глобальное сочетание открывает экран выбора
xdotool key ctrl+shift+1
sleep 3
xdotool mousemove 500 280
sleep 1
import -window root "$SHOTS/1-hover.png"

# Выделение мышью
xdotool mousemove 100 100 mousedown 1 mousemove 300 250 mousemove 640 480 mouseup 1
sleep 1
import -window root "$SHOTS/2-selected.png"

# Стрелка и сохранение
xdotool key a
xdotool mousemove 150 400 mousedown 1 mousemove 300 300 mousemove 450 200 mouseup 1
sleep 1
import -window root "$SHOTS/3-arrow.png"
xdotool key ctrl+s
sleep 3
import -window root "$SHOTS/4-saved.png"

"$APP" --quit || true
sleep 2

[ -f "$HOME/.config/Klatsk/settings.ini" ] || { echo "E2E: old settings were not moved"; exit 1; }
FILE="$(ls "$HOME"/Downloads/*.png 2>/dev/null | head -1 || true)"
if [ -z "$FILE" ]; then
  echo "E2E: screenshot file was not saved"; cat "$SHOTS/app.log"; exit 1
fi
cp "$FILE" "$SHOTS/5-result.png"
SIZE="$(identify -format '%wx%h' "$FILE")"
echo "E2E: saved $FILE ($SIZE)"
[ "$SIZE" = "541x381" ] || { echo "E2E: unexpected size $SIZE"; exit 1; }
