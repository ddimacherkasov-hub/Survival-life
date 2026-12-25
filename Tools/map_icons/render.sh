#!/bin/sh
# Значки карты рейда: SVG из этой папки → Assets/_Project/Resources/UI/MapIcons/*.png (256×256, прозрачный фон).
# Запуск: sh Tools/map_icons/render.sh (Windows, нужен Edge). Перерисовал — закоммить и SVG, и PNG.
cd "$(dirname "$0")" || exit 1
EDGE="/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe"
OUT="$(cygpath -m "$PWD/../..")/Assets/_Project/Resources/UI/MapIcons"
PROFILE="$(cygpath -m "$(mktemp -d)")"
mkdir -p "$OUT"
for f in *.svg; do
  "$EDGE" --headless --disable-gpu --user-data-dir="$PROFILE" --hide-scrollbars --force-device-scale-factor=1 \
    --default-background-color=00000000 --window-size=256,256 --screenshot="$OUT/${f%.svg}.png" \
    "file:///$(cygpath -m "$PWD/$f" | sed 's/ /%20/g')" >/dev/null 2>&1
done
ls -l "$OUT"/*.png
