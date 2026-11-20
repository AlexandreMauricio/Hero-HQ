#!/usr/bin/env bash
# Makes a Windows build of Battle.unity into Builds/PC/ with PcBuild, with no window (03 Architecture 8.4, 8.10).
# The Unity editor must be closed (one project can only be open once). Builds/PC/ is git-ignored.
# Usage: tools/build-pc.sh
set -u
cd "$(dirname "$0")/.."
UNITY="${UNITY:-/c/Program Files/Unity/Hub/Editor/6000.3.28f1/Editor/Unity.exe}"
EXE=Builds/PC/HeroHQ.exe
mkdir -p TestResults
LOG="$(pwd -W 2>/dev/null || pwd)/TestResults/build-pc.log"
STAMP=TestResults/build-pc.stamp
touch "$STAMP"
sleep 1
# A build makes Unity re-save some settings files (it adds a batching entry to ProjectSettings.asset and rewrites the
# URP shader-prefilter flags under Assets/Settings). The build keeps what it used; the project's own files are put
# back afterwards so a build never changes what is committed (03 Architecture 8.4: Player Settings stay untouched).
SAVED="$(mktemp -d)"
cp -a ProjectSettings "$SAVED/ProjectSettings"
cp -a Assets/Settings "$SAVED/Settings"
"$UNITY" -batchmode -quit -projectPath "$(pwd -W 2>/dev/null || pwd)" \
  -executeMethod HeroHQ.Screens.Editor.PcBuild.Build -logFile "$LOG"
CODE=$?
cp -a "$SAVED/ProjectSettings/." ProjectSettings/
cp -a "$SAVED/Settings/." Assets/Settings/
rm -rf "$SAVED"
if [ $CODE -ne 0 ]; then
  echo "Unity failed (exit $CODE). See TestResults/build-pc.log"
  grep -m5 -E "error CS|Exception|executeMethod|PcBuild" TestResults/build-pc.log
  exit $CODE
fi
# The build must be new, not left over from an earlier run.
if [ ! "$EXE" -nt "$STAMP" ]; then
  echo "Unity exited 0 but did not write $EXE. See TestResults/build-pc.log"
  exit 1
fi
echo "Built $EXE"
