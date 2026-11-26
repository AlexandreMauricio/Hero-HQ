#!/usr/bin/env bash
# Puts the APK from tools/build-android.sh on the phone plugged in by USB, with adb from Unity's own Android SDK
# (03 Architecture 9.4, P3-01). The phone needs USB debugging on and this PC allowed (03 Architecture 9.9).
# -r replaces the copy already on the phone and keeps its saved settings. Then tap HeroHQ on the phone.
# Usage: tools/install-android.sh
set -u
cd "$(dirname "$0")/.."
ADB="${ADB:-/c/Program Files/Unity/Hub/Editor/6000.3.28f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe}"
APK=Builds/Android/HeroHQ.apk
if [ ! -f "$APK" ]; then
  echo "No $APK yet: run tools/build-android.sh first."
  exit 1
fi
# adb lists one phone per line as "<serial><TAB><state>"; "device" means ready, "unauthorized" means not allowed yet.
LIST="$("$ADB" devices | tail -n +2 | tr -d '\r')"
READY=$(printf '%s\n' "$LIST" | grep -c $'\tdevice$')
if printf '%s\n' "$LIST" | grep -q $'\tunauthorized$'; then
  echo "The phone is plugged in but hasn't allowed this PC: unlock it and tap Allow on \"Allow USB debugging?\"."
  exit 1
fi
if [ "$READY" -eq 0 ]; then
  echo "No phone found. Plug it in with a data cable, unlock it, and check USB debugging is on (03 Architecture 9.9)."
  exit 1
fi
if [ "$READY" -gt 1 ]; then
  echo "More than one phone is plugged in; unplug all but the S24."
  exit 1
fi
"$ADB" install -r "$APK" || { echo "Install failed (see the line above)."; exit 1; }
echo "Installed. Tap HeroHQ on the phone."
