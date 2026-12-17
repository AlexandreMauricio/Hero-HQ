#!/usr/bin/env bash
# Makes an Android build (an APK) of Battle.unity into Builds/Android/ with AndroidBuild, with no window
# (03 Architecture 9.3, P3-01). The Unity editor must be closed (one project can only be open once).
# Builds/ and *.apk are git-ignored. The first run is slow (every asset is imported for Android, IL2CPP compiles).
# Usage: tools/build-android.sh [--debug-start]      then put it on the phone with tools/install-android.sh
#   --debug-start  compiles in the shot tool's start into battle states (DebugStart.cs; tools/shot.sh --state). Never ship it.
# Writes Builds/Android/HeroHQ.commit beside the APK: the commit it was built from (+ "-dirty" with uncommitted changes)
# and "debug-start" when made so, so a shot or a check can name exactly what it ran.
set -u
cd "$(dirname "$0")/.."
FLAVOUR=release
if [ "${1:-}" = --debug-start ]; then FLAVOUR=debug-start; export HEROHQ_DEBUG_START_BUILD=1; fi
UNITY="${UNITY:-/c/Program Files/Unity/Hub/Editor/6000.3.28f1/Editor/Unity.exe}"
APK=Builds/Android/HeroHQ.apk
mkdir -p TestResults
LOG="$(pwd -W 2>/dev/null || pwd)/TestResults/build-android.log"
STAMP=TestResults/build-android.stamp
touch "$STAMP"
sleep 1
# As in tools/build-pc.sh: a build makes Unity re-save some settings files; put the project's own copies back
# afterwards so a build never changes what is committed (the Android settings it needs are already committed, 9.2).
SAVED="$(mktemp -d)"
cp -a ProjectSettings "$SAVED/ProjectSettings"
cp -a Assets/Settings "$SAVED/Settings"
# -buildTarget Android opens the project already set to Android, so the build doesn't switch platform inside.
"$UNITY" -batchmode -quit -buildTarget Android -projectPath "$(pwd -W 2>/dev/null || pwd)" \
  -executeMethod HeroHQ.Screens.Editor.AndroidBuild.Build -logFile "$LOG"
CODE=$?
cp -a "$SAVED/ProjectSettings/." ProjectSettings/
cp -a "$SAVED/Settings/." Assets/Settings/
rm -rf "$SAVED"
if [ $CODE -ne 0 ]; then
  echo "Unity failed (exit $CODE). See TestResults/build-android.log"
  grep -m5 -E "error CS|Exception|executeMethod|AndroidBuild|FAILURE|What went wrong" TestResults/build-android.log
  exit $CODE
fi
# The APK must be new, not left over from an earlier run.
if [ ! "$APK" -nt "$STAMP" ]; then
  echo "Unity exited 0 but did not write $APK. See TestResults/build-android.log"
  exit 1
fi
COMMIT="$(git rev-parse --short HEAD)$(git diff --quiet HEAD -- Assets ProjectSettings Packages || echo -dirty)"
echo "$COMMIT $FLAVOUR" > Builds/Android/HeroHQ.commit
echo "Built $APK from $COMMIT ($FLAVOUR, $(( $(stat -c %s "$APK") / 1048576 )) MB)"
