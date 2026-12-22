# Hero HQ (Unity project)

A turn-based 5v5 hero-squad game for phones held sideways (landscape): Strike Force-style classes and traits, anime cut-in ultimates, a base as the upgrade menu. Working title **Hero HQ**. Original; offline first, online later.

## Start here

The design, decisions and plans live in the owner's Obsidian vault, not in this repo:

1. `C:\Users\guita\Documents\GameDevBrain\07-Projects\Hero HQ\Hero HQ — 04 Roadmap and QA.md`, section **"Start here"**: current state and next step.
2. Same folder: `Hero HQ — 01 Vision.md` (what the game is), `— 02 GDD.md` (rules and numbers, once written), `— 03 Architecture.md` (**how this project is built; it wins on structure**), `— Studio.md` (open threads, owner rulings).
3. The vault's own rules: `C:\Users\guita\Documents\GameDevBrain\CLAUDE.md`. The studio's rules: `_meta/Studio/Studio Manual.md` there.

Build only what an approved spec asks for. Labels in the vault: **OWNER** (approved) vs **PROPOSAL**; never build a proposal as if approved.

**The owner** has some programming experience and no game-development experience. Explain game-dev and Unity terms in plain language, put a plain-language walkthrough beside any code you show, and give click-by-click steps for anything done in the editor.

## Engine

**Unity 6000.3.28f1 LTS** (owner, 2026-11-15), at `C:\Program Files\Unity\Hub\Editor\6000.3.28f1\Editor\Unity.exe`. Made from Unity's 2D template (Universal 2D: URP, 2D packages). Don't change the Unity version, packages or project settings without the owner's OK.

## How the project is laid out (03 Architecture section 2)

| Folder | What |
|---|---|
| `Assets/Data/` | Content as JSON, six files: heroes, classes, traits, tuning, teams (each team's five heroes placed by square, F1–F5 and B1–B5) and board (where each of the ten squares is drawn). The board's shape (which squares touch and cover) is a rule in `Rules/Board.cs`, not data. The code never names a hero, class or trait |
| `Assets/Scripts/Rules/` | The fight's logic as plain C#: no scene objects, nothing drawn, no waiting. Tested by EditMode tests |
| `Assets/Scripts/Screens/` | What you see and touch; asks `Rules` what happens and plays it back. Assembly `HeroHQ.Screens` (uses `HeroHQ.Rules`, uGUI, the Input System). `BattleScreen` is the one script in the Battle scene, and **the one scene holds three screens** it shows and hides: team select (`TeamSelectView`, drawing the plain-C# `TeamPicker`) → the fight → the result → team select, the team kept in memory (03 Architecture 8.3 C4; there is no separate TeamSelect scene); `BattleView` builds every box by code under one Canvas (1920 × 1080, safe area, the four zones of 02 GDD 17.3). `Editor/` (assembly `HeroHQ.Screens.Editor`, editor only) holds `BattleSceneBuilder`, which makes the Battle scene |
| `Assets/Scenes/` | `Battle.unity`, **made by `tools/make-scene.sh`, never edited by hand** (change `BattleSceneBuilder` and run it again); `SampleScene` from the template until it's replaced. The build's scene list is unchanged: open `Battle.unity` directly in the editor |
| `Assets/Art/` | Placeholder art and the cut-in template's pieces |
| `Assets/Audio/` | The effects and two music loops, with `CREDITS.md` (sources, licences). Their levels and cue times are in `Assets/Data/sound.json` (03 Architecture 12); a new file needs `tools/make-scene.sh` |
| `Assets/Tests/EditMode/` | Automated tests (assembly `HeroHQ.Tests.EditMode`) |
| `tools/` | `test.sh` (tests), `make-scene.sh` (remakes the Battle scene), `build-pc.sh` (Windows build into `Builds/PC/`), `build-android.sh` (Android APK into `Builds/Android/`), `install-android.sh` (puts the APK on the phone over USB), `shot.sh` (BlueStacks screenshots at 1920 and 2340) |

Screen: **landscape only** (Player Settings); UI on a Canvas scaled from **1920 × 1080**, kept inside the phone's safe area; **uGUI**. Test on PC first (Game view set to a landscape phone), Android later.

## Test

The Unity editor must be **closed** (a project can be open only once).

```bash
tools/test.sh
```

Starts Unity with no window, runs every EditMode test, prints `N tests: P passed, F failed`, and exits 0 only if all pass. `tools/test.sh ProjectSetupTests` runs a subset. With no Unity licence it prints `NO TESTS RAN` and exits 3 (never 0); afterwards it reconnects BlueStacks' adb, which Unity drops when it quits. Results and log: `TestResults/` (git-ignored). The first run after a fresh clone is slow (Unity rebuilds `Library/`).

## Make the scene

The Unity editor must be **closed**.

```bash
tools/make-scene.sh
```

Runs `HeroHQ.Screens.Editor.BattleSceneBuilder.Build` with no window and writes `Assets/Scenes/Battle.unity`: a camera, an EventSystem on the Input System, and one `Battle` object holding `BattleScreen` with the six data files. Exits 0 only if the scene was written. Log: `TestResults/make-scene.log`. In an open editor the same builder is the menu **Hero HQ > Make the Battle scene**. Run it whenever the builder changes, then `tools/test.sh` (`BattleSceneTests` checks the scene file). Commit the scene with the change: each run gives its objects new ids, so the file shows a diff even when nothing else changed.

## Build for PC

The Unity editor must be **closed**.

```bash
tools/build-pc.sh
```

Runs `HeroHQ.Screens.Editor.PcBuild.Build` with no window: a Windows 64-bit build of `Battle.unity` (passed straight to the build, so the project's build-scene list is not used) into `Builds/PC/` (git-ignored); run `Builds/PC/HeroHQ.exe`. It opens on team select (03 Architecture 8.4, 8.10). Exits 0 only if the exe is new. Log: `TestResults/build-pc.log`. A build makes Unity re-save `ProjectSettings/ProjectSettings.asset` and the URP files in `Assets/Settings/`; the script puts them back afterwards, so a build changes nothing that is committed. In an open editor the same code is the menu **Hero HQ > Build for PC**; then use `git checkout ProjectSettings Assets/Settings` if they show as changed. Remake the scene first (`tools/make-scene.sh`) if the builder changed.

## Build for Android (the Galaxy S24)

The Unity editor must be **closed**. Android Build Support (SDK, NDK, OpenJDK) is installed inside Unity's own folder; nothing else is needed on the PC (03 Architecture 9.1).

```bash
tools/build-android.sh
tools/install-android.sh
```

`build-android.sh` opens Unity with no window already set to Android (`-buildTarget Android`) and runs `HeroHQ.Screens.Editor.AndroidBuild.Build`: it checks the Android Player Settings (package name `com.herohq.game`, IL2CPP, ARM64; committed in `ProjectSettings.asset`, guarded by `ProjectSetupTests`), then builds `Battle.unity` as an APK into `Builds/Android/HeroHQ.apk` (git-ignored, as is every `*.apk`). Release build, signed with Unity's debug key. Exits 0 only if the APK is new, and writes `Builds/Android/HeroHQ.commit` (commit, `-dirty` if uncommitted, `release` or `debug-start`). Log: `TestResults/build-android.log`. Like the PC build, it puts back the settings files a build re-saves. The first build takes long (every asset imported for Android, IL2CPP compiling); later ones are minutes. Menu in an open editor: **Hero HQ > Build for Android**.

`install-android.sh` uses `adb` from Unity's Android SDK (`Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe`) to install the APK on the one phone plugged in by USB (`adb install -r`: replaces the old copy, keeps its saved settings), then the owner taps **Pactbreakers** (the name under the icon, set by `AndroidBuild`; the project and the PC build keep the name HeroHQ). The phone needs Developer options and USB debugging on and this PC allowed (03 Architecture 9.9). The game's log while it runs: `adb logcat -s Unity`.

`tools/shot.sh [--width 1920|2340] [--state S] [--tap P]... [--hold P] [--after s] <folder> [name] [wait-seconds]` starts BlueStacks if it's off, reconnects adb (`127.0.0.1:5555`), launches the installed HeroHQ, waits until it's up and saves full-size `<name>-1920.png` and `<name>-2340.png` (screen size reset afterwards). After a new install it launches once to warm up first. `--tap`/`--hold` take `x,y`, or `x1920:x2340,y` for a point that moves with the width; `--after` waits after the taps. `--state ultimate|miss|barrier|result` starts straight into that battle state and shoots when the game writes the file `debug_ready` (it no longer reads the log); all the states are listed in the script; `fight` plays a whole fight, logs every sound and records the mix (`sound_mix.f32` beside `debug_ready`); it needs an APK built with `tools/build-android.sh --debug-start` (the define `HEROHQ_DEBUG_START` compiles in `Assets/Scripts/Screens/DebugStart.cs`; a normal build has none of it, so never ship a `--debug-start` APK). `Builds/Android/HeroHQ.commit` names the commit and flavour of the last APK; shot.sh prints it. Full usage: the comment at the top of the script.

Touch: uGUI's Input System module treats a finger as the mouse, so no screen code reads touches directly. `BattleScreen.Start` sets 60 frames a second and the drag threshold from the screen's dpi (`DragThreshold`, 03 Architecture 9.5).

## Computer use in Unity

When a session drives the Unity editor by screen (computer use):

- Close Unity Hub and Chrome first, so they don't steal focus or cover the editor.
- The first click on the Unity window only focuses it; click again to act.
- Never press alt+F4 (it can close the editor without saving, or the wrong window).
- Only one session runs Unity at a time (editor, `tools/test.sh` or a build): check that no other session is using it.
- Phone checks: run the APK in BlueStacks first (install with `adb`), then on the owner's S24.

## Git

Own repository; remote `origin` = https://github.com/AlexandreMauricio/Hero-HQ (**OWNER 2026-11-19**: first push of `main` at `802a726`). **Push only when the owner asks.** Commit only when the owner asks. **Standing permission (owner, 2026-11-16):** during phase 1, commit after each finished task of 03 Architecture 4.12 once `tools/test.sh` passes, one commit per task, named after the task (e.g. `P1-01: Rules assembly and data classes`). **Extended (owner, 2026-11-17):** the same during phase 2a, for each finished task of 03 Architecture section 7 (the Lead Gameplay Programmer's 2a task list). **Extended (owner, 2026-11-18):** the same during phase 2b, for each finished task of 03 Architecture section 8 (the Lead Gameplay Programmer's 2b task list). **Extended (owner, 2026-11-26, "Approve all four"):** the same during phase 3 (*First playable*), for each finished task, named after it (e.g. `P3-01: first Android build`). Never commit `Library/`, `Temp/`, `Logs/`, `UserSettings/`, builds or test results (`.gitignore`).
