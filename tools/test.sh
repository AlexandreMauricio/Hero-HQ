#!/usr/bin/env bash
# Runs every EditMode test with no window and prints the totals.
# The Unity editor must be closed (one project can only be open once).
# Usage: tools/test.sh            (all EditMode tests)
#        tools/test.sh <filter>   (only tests whose name matches, e.g. ProjectSetupTests)
set -u
cd "$(dirname "$0")/.."
UNITY="${UNITY:-/c/Program Files/Unity/Hub/Editor/6000.3.28f1/Editor/Unity.exe}"
mkdir -p TestResults
RESULTS="$(pwd -W 2>/dev/null || pwd)/TestResults/editmode.xml"
LOG="$(pwd -W 2>/dev/null || pwd)/TestResults/editmode.log"
rm -f TestResults/editmode.xml
ARGS=(-batchmode -projectPath "$(pwd -W 2>/dev/null || pwd)" -runTests -testPlatform EditMode
      -testResults "$RESULTS" -logFile "$LOG")
[ $# -gt 0 ] && ARGS+=(-testFilter "$1")
"$UNITY" "${ARGS[@]}"
CODE=$?
# Unity stops the adb server when it quits, which drops BlueStacks; reconnect it quietly if BlueStacks is running (retro 2026-12-09).
ADB="${ADB:-$(dirname "$UNITY")/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe}"
if [ -x "$ADB" ] && tasklist //FI "IMAGENAME eq HD-Player.exe" 2>/dev/null | grep -qi HD-Player; then
  "$ADB" devices 2>/dev/null | grep -q $'127.0.0.1:5555	device' || "$ADB" connect 127.0.0.1:5555 >/dev/null 2>&1
fi
# No licence: Unity quits before any test runs (exit 198). Say so plainly and fail (retro 2026-12-09).
if [ "$CODE" = 198 ] || grep -qi "No valid Unity Editor licen[cs]e" TestResults/editmode.log 2>/dev/null; then
  echo "NO TESTS RAN: Unity has no valid licence on this PC (exit $CODE). Open Unity Hub > Licences, activate, run again."
  exit 3
fi
if [ ! -f TestResults/editmode.xml ]; then
  echo "No results file: Unity did not run the tests (exit $CODE). See TestResults/editmode.log"
  if [ -f TestResults/editmode.log ]; then
    echo "--- last 30 lines of the Unity log (a licence or start-up problem shows here) ---"
    tail -n 30 TestResults/editmode.log
  fi
  exit 1
fi
# The first <test-run> line holds the totals.
LINE=$(grep -m1 -o '<test-run[^>]*>' TestResults/editmode.xml)
get() { echo "$LINE" | grep -o " $1=\"[^\"]*\"" | cut -d'"' -f2; }
[ "$(get total)" -gt 0 ] 2>/dev/null || { echo "NO TESTS RAN (0 in the results file). See TestResults/editmode.log"; exit 1; }
echo "$(get total) tests: $(get passed) passed, $(get failed) failed, $(get inconclusive) inconclusive, $(get skipped) skipped ($(get result))"
grep -o '<test-case [^>]*result="Failed"[^>]*>' TestResults/editmode.xml | grep -o ' fullname="[^"]*"' | sed 's/ fullname=/  FAILED: /'
exit $CODE
