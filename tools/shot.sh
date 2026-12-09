#!/usr/bin/env bash
# Full-size screenshots of HeroHQ in BlueStacks at two phone widths (retro 2026-12-09, screenshot fast lane).
# Starts BlueStacks if it's off, reconnects adb, launches the installed app, waits until it's up, then saves
# <folder>/<name>-1920.png (1920x1080) and <folder>/<name>-2340.png (2340x1080, S24-like). Screen size is reset and the app restarted after.
# Usage: tools/shot.sh <folder> [name] [wait-seconds]   e.g. tools/shot.sh Shots/b4 teamselect
#   wait-seconds (default 6): extra settle time after the app is up, so the first screen has drawn.
# Install the APK first (adb -s 127.0.0.1:5555 install -r Builds/Android/HeroHQ.apk). Does not tap anything.
set -u
[ $# -ge 1 ] || { echo "Usage: tools/shot.sh <folder> [name] [wait-seconds]"; exit 2; }
OUT="$1"; NAME="${2:-shot}"; SETTLE="${3:-6}"
ADB="${ADB:-/c/Program Files/Unity/Hub/Editor/6000.3.28f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe}"
PLAYER="${BLUESTACKS:-/c/Program Files/BlueStacks_nxt/HD-Player.exe}"
DEV="${DEV:-127.0.0.1:5555}"
PKG=com.herohq.game
A() { "$ADB" -s "$DEV" "$@"; }
mkdir -p "$OUT"

# 1. BlueStacks on?
if ! tasklist //FI "IMAGENAME eq HD-Player.exe" 2>/dev/null | grep -qi HD-Player; then
  echo "Starting BlueStacks..."
  "$PLAYER" --instance Pie64 >/dev/null 2>&1 &
fi
# 2. adb connected and Android booted (up to 120 s).
for i in $(seq 1 60); do
  "$ADB" connect "$DEV" >/dev/null 2>&1
  [ "$(A shell getprop sys.boot_completed 2>/dev/null | tr -d '\r')" = 1 ] && break
  [ "$i" = 60 ] && { echo "BlueStacks didn't answer on adb $DEV within 120 s."; exit 1; }
  sleep 2
done
A shell pm path "$PKG" >/dev/null 2>&1 || { echo "HeroHQ ($PKG) isn't installed in BlueStacks."; exit 1; }

shoot() { # <width>
  A shell wm size "$1"x1080 >/dev/null
  A shell am force-stop "$PKG"
  A shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 >/dev/null 2>&1
  for i in $(seq 1 30); do   # up = its window has focus (up to 30 s)
    A shell dumpsys window 2>/dev/null | grep -q "mCurrentFocus.*$PKG" && break
    [ "$i" = 30 ] && { echo "HeroHQ didn't come up within 30 s."; A shell wm size reset; exit 1; }
    sleep 1
  done
  sleep "$SETTLE"
  A exec-out screencap -p > "$OUT/$NAME-$1.png"
  [ -s "$OUT/$NAME-$1.png" ] || { echo "Screenshot $1 is empty."; A shell wm size reset; exit 1; }
  echo "Saved $OUT/$NAME-$1.png"
}
shoot 1920
shoot 2340
A shell wm size reset >/dev/null
# The battle doesn't re-lay out on a size change, so restart the app at the reset size (B19-B21 handoff).
A shell am force-stop "$PKG"
A shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 >/dev/null 2>&1
