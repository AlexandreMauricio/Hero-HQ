#!/usr/bin/env bash
# Puts the APK from tools/build-android.sh on the phone plugged in by USB (or BlueStacks, if no phone is), with adb from Unity's own Android SDK
# (03 Architecture 9.4, P3-01). The phone needs USB debugging on and this PC allowed (03 Architecture 9.9).
# -r replaces the copy already on the phone and keeps its saved settings. Then tap Pactbreakers on the phone.
# Usage: tools/install-android.sh            (both connected: ANDROID_SERIAL=127.0.0.1:5555 picks BlueStacks)
set -u
cd "$(dirname "$0")/.."
ADB="${ADB:-/c/Program Files/Unity/Hub/Editor/6000.3.28f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe}"
APK=Builds/Android/HeroHQ.apk
if [ ! -f "$APK" ]; then
  echo "No $APK yet: run tools/build-android.sh first."
  exit 1
fi
# No phone ready? Reach BlueStacks on its usual adb port (it is not listed until connected).
if ! "$ADB" devices | tr -d '\r' | grep -q $'\tdevice$'; then
  "$ADB" connect 127.0.0.1:5555 >/dev/null 2>&1
fi
# adb lists one phone per line as "<serial><TAB><state>"; "device" means ready, "unauthorized" means not allowed yet.
LIST="$("$ADB" devices | tail -n +2 | tr -d '\r')"
READY=$(printf '%s\n' "$LIST" | grep -c $'\tdevice$')
if printf '%s\n' "$LIST" | grep -q $'\tunauthorized$'; then
  echo "The phone is plugged in but hasn't allowed this PC: unlock it and tap Allow on \"Allow USB debugging?\"."
  exit 1
fi
if [ "$READY" -eq 0 ]; then
  echo "No phone or BlueStacks found. Plug the phone in with a data cable, unlock it and check USB debugging is on (03 Architecture 9.9), or start BlueStacks with adb on (Settings > Advanced)."
  exit 1
fi
# BlueStacks lists itself twice (emulator-5554 and 127.0.0.1:5555): with no real phone, count it once.
PHONES=$(printf '%s\n' "$LIST" | grep $'\tdevice$' | grep -vc '^emulator-\|^127\.0\.0\.1:')
if [ "$PHONES" -eq 0 ] && [ "$READY" -gt 0 ] && [ -z "${ANDROID_SERIAL:-}" ]; then
  export ANDROID_SERIAL=$(printf '%s\n' "$LIST" | grep $'\tdevice$' | head -1 | cut -f1); READY=1
fi
if [ "$READY" -gt 1 ] && [ -z "${ANDROID_SERIAL:-}" ]; then
  echo "More than one device is connected; unplug all but the S24, or pick one: ANDROID_SERIAL=127.0.0.1:5555 tools/install-android.sh"
  exit 1
fi
"$ADB" install -r "$APK" || { echo "Install failed (see the line above)."; exit 1; }
echo "Installed. Tap Pactbreakers on the phone (or in BlueStacks)."
