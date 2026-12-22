#!/usr/bin/env bash
# Full-size screenshots of HeroHQ in BlueStacks at two phone widths (retro 2026-12-09; second pass, retro 2026-12-17).
# Starts BlueStacks if it's off, reconnects adb, launches the installed app, waits until it's up, then saves
# <folder>/<name>-1920.png (1920x1080) and <folder>/<name>-2340.png (2340x1080, S24-like). Screen size is reset and the app restarted after.
# Usage: tools/shot.sh [--width 1920|2340] [--state S] [--tap P]... [--hold P] [--after s] <folder> [name] [wait-seconds]
#   e.g. tools/shot.sh Shots/b4 teamselect          tools/shot.sh --state miss --after 0 Shots/b42 miss 9
#   --width W   shoot only this width (default both)
#   --state S   start straight into a battle state: ultimate | ultimate:<hero id> (that hero acts first) | waiting[:<hero id>] (as ultimate, Specials cooling) | charging:<0-99>[:<hero id>] (every charge at that number) | burst:<ms>[:<hero id>] (frozen in the fill burst) | roster:<n> (team select with n heroes) | knockout | miss | barrier | broken[:<hero id>] | shielded (Halvard hurt behind a Barrier, Doc Nefer's Ultimate ready) | result | defeat | windup | lunge | hit (needs an APK made with
#               tools/build-android.sh --debug-start; see Assets/Scripts/Screens/DebugStart.cs for what each one is);
#               the shot waits until the game says that the state is on screen
#   --tap P     taps there after the wait, in the order given (2 s between taps), e.g. FIGHT then a skill
#   --hold P    then holds a finger there and takes the shot while it is still held (hero card)
#   --after s   seconds from the last tap to the shot (default 2; e.g. 0.3 to catch an ultimate's cut-in)
#   P is x,y in screen pixels of the 1080-high frame, the same at both widths, or x1920:x2340,y when the point moves
#   with the width (e.g. --tap 1700:2120,980 for something pinned to the right edge).
#   wait-seconds (default 6): extra settle time after the app is up (with --state: after the state is on screen).
# Install the APK first (tools/install-android.sh, or adb -s 127.0.0.1:5555 install -r Builds/Android/HeroHQ.apk).
# After a new install the first launch is slow (one-time setup), so the tool launches once and waits before the first shot.
# Prints the build's commit from Builds/Android/HeroHQ.commit when it is there. Taps only what --tap/--hold name.
set -u
cd "$(dirname "$0")/.."
export MSYS_NO_PATHCONV=1   # Git Bash would rewrite the device path /data/local/tmp into a Windows one
TAPS=(); HOLD=""; WIDTHS="1920 2340"; STATE=""; AFTER=2
while [ $# -gt 0 ]; do
  case "$1" in
    --tap) TAPS+=("$2"); shift 2 ;;
    --hold) HOLD="$2"; shift 2 ;;
    --width) WIDTHS="$2"; shift 2 ;;
    --state) STATE="$2"; shift 2 ;;
    --after) AFTER="$2"; shift 2 ;;
    *) break ;;
  esac
done
[ $# -ge 1 ] || { sed -n 5p "$0" | cut -c3-; exit 2; }
for w in $WIDTHS; do case "$w" in 1920|2340) ;; *) echo "--width is 1920 or 2340, not $w"; exit 2 ;; esac; done
case "$STATE" in ""|ultimate|ultimate:*|waiting|waiting:*|charging:*|burst:*|knockout|miss|barrier|broken|broken:*|shielded|roster:*|fight|result|defeat|windup|lunge|lunge:*|hit) ;; *) echo "--state is ultimate, waiting, charging:<0-99>, burst:<ms>, knockout, miss, barrier, result, defeat, windup, lunge or hit, not $STATE"; exit 2 ;; esac
OUT="$1"; NAME="${2:-shot}"; SETTLE="${3:-6}"
ADB="${ADB:-/c/Program Files/Unity/Hub/Editor/6000.3.28f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe}"
PLAYER="${BLUESTACKS:-/c/Program Files/BlueStacks_nxt/HD-Player.exe}"
DEV="${DEV:-127.0.0.1:5555}"
PKG=com.herohq.game
A() { "$ADB" -s "$DEV" "$@"; }
mkdir -p "$OUT"
[ -f Builds/Android/HeroHQ.commit ] && echo "Last APK built: $(cat Builds/Android/HeroHQ.commit)"

running() { tasklist /FI "IMAGENAME eq HD-Player.exe" 2>/dev/null | grep -qi HD-Player; }
up() { # 1. BlueStacks on?  2. adb connected and Android booted (up to 120 s).
  if ! running; then
    echo "Starting BlueStacks..."
    "$PLAYER" --instance Pie64 >/dev/null 2>&1 &
  fi
  for i in $(seq 1 60); do
    "$ADB" connect "$DEV" >/dev/null 2>&1
    [ "$(A shell getprop sys.boot_completed 2>/dev/null | tr -d '\r')" = 1 ] && return 0
    sleep 2
  done
  echo "BlueStacks didn't answer on adb $DEV within 120 s."; exit 1
}
up
A shell pm path "$PKG" >/dev/null 2>&1 || { echo "HeroHQ ($PKG) isn't installed in BlueStacks."; exit 1; }
ACTIVITY="$(A shell cmd package resolve-activity --brief "$PKG" | tr -d '\r' | tail -1)"

# The game writes this file when a --state is on screen (DebugStart.ReadyFile). It was a log line, but BlueStacks' logcat
# sometimes returns an old run's lines for minutes, so good shots were given up (card 95).
FILES="/sdcard/Android/data/$PKG/files"
READY="$FILES/debug_ready"
# Did the game crash since it was launched? BlueStacks runs the phone's ARM code through a translator that now and then breaks
# the game as it starts (card 95: 2 of 30 launches of a clean 61b0e80 too): it closes, or hangs on a dark screen. Either way it leaves a tombstone.
crashed() { [ -n "$(A shell "find $FILES -name 'tombstone_*' -newer $FILES/launched" 2>/dev/null)" ] || [ -z "$(A shell pidof "$PKG")" ]; }
launch() { # [state]
  A shell am force-stop "$PKG"
  A shell "rm -f $READY; touch $FILES/launched"
  if [ -n "${1:-}" ]; then A shell am start -n "$ACTIVITY" --es debug_start "$1" >/dev/null
  else A shell am start -n "$ACTIVITY" >/dev/null; fi
  for i in $(seq 1 30); do   # up = its window has focus (up to 30 s)
    A shell dumpsys window 2>/dev/null | grep -q "mCurrentFocus.*$PKG" && return 0
    sleep 1
  done
  echo "HeroHQ didn't come up within 30 s."; A shell wm size reset; exit 1
}
point() { # <P> <width> -> "x y"
  local x="${1%,*}" y="${1#*,}"
  case "$x" in *:*) [ "$2" = 1920 ] && x="${x%:*}" || x="${x#*:}" ;; esac
  echo "$x $y"
}

# 3. A new install: the first launch sets itself up slowly and its first frame can be blank, so warm it up once.
INSTALLED="$(A shell dumpsys package "$PKG" | tr -d '\r ' | grep -m1 lastUpdateTime)"
if [ "$(A shell cat /data/local/tmp/herohq-warm 2>/dev/null | tr -d '\r')" != "$INSTALLED" ]; then
  echo "New install: warming up once..."
  launch; sleep 15
  A shell "echo '$INSTALLED' > /data/local/tmp/herohq-warm"
fi

shoot() { # <width>
  A shell wm size "$1"x1080 >/dev/null
  launch "$STATE"
  if [ -n "$STATE" ]; then   # up to 90 s
    for i in $(seq 1 90); do
      [ -n "$(A shell ls "$READY" 2>/dev/null)" ] && break
      crashed && { echo "The game crashed while starting (adb logcat -b crash says where)."; exit 5; }
      [ "$i" = 90 ] && { echo "The state didn't show within 90 s: is the APK built with --debug-start?"; A shell wm size reset; exit 1; }
      sleep 1
    done
  fi
  sleep "$SETTLE"
  local n=0
  for t in "${TAPS[@]}"; do [ $((n++)) -gt 0 ] && sleep 2; A shell input tap $(point "$t" "$1"); done
  [ ${#TAPS[@]} -gt 0 ] && sleep "$AFTER"
  local held=""
  if [ -n "$HOLD" ]; then   # a 6 s press, as a swipe that doesn't move; the shot is taken 2 s into it
    local p; p="$(point "$HOLD" "$1")"
    A shell input swipe $p $p 6000 & held=$!; sleep 2
  fi
  A exec-out screencap -p > "$OUT/$NAME-$1.png" || { echo "screencap failed (adb exit $?)."; exit 3; }
  [ -n "$held" ] && wait "$held"
  [ -s "$OUT/$NAME-$1.png" ] || { echo "Screenshot $1 is empty."; A shell wm size reset; exit 1; }
  echo "Saved $OUT/$NAME-$1.png"
}
# B86: when BlueStacks drops mid-shot, say which shot was lost and why, bring it back and retry that shot once.
for w in $WIDTHS; do
  rm -f "$OUT/$NAME-$w.png"
  for try in 1 2 3 4 5; do ( shoot "$w" ); rc=$?; [ $rc = 5 ] || break; done   # crashed while starting: launch again
  [ $rc = 0 ] && [ -s "$OUT/$NAME-$w.png" ] && continue
  if running; then why="BlueStacks is running, adb or the app failed"; else why="BlueStacks closed"; fi
  echo "Lost shot $NAME-$w (exit $rc): $why. Retrying it once..."
  up
  ( shoot "$w" ) && [ -s "$OUT/$NAME-$w.png" ] || { echo "Lost shot $NAME-$w again; giving up."; A shell wm size reset >/dev/null 2>&1; exit 4; }
done
A shell wm size reset >/dev/null
# The battle doesn't re-lay out on a size change, so restart the app at the reset size (B19-B21 handoff).
launch
