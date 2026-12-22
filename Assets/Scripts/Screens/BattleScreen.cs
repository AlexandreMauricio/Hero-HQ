using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HeroHQ.Screens
{
    // The one script in the Battle scene (03 Architecture 7.2). BattleSceneBuilder fills in the six data files;
    // nothing here is set by hand in the editor. P2a-07: the fight plays itself, the computer choosing for both sides.
    // P2a-08: each action is played event by event, with beats, numbers, the banner and the off look.
    // P2a-09: your side waits for your taps (arm, then commit); the enemy side is still chosen by EnemyAI.
    // P2b-01: an ultimate plays the real cut-in (CutIn) and the hits wait for it; "seen it" is kept per hero id.
    // P2b-03: a hold on a figure or a turn-bar entry opens the hero card; a hold on a button reads its sentence.
    // P2b-04: a tap on a hero you can't pick shakes it; the view slides the buttons in on your choice and out on your commit.
    // P2b-05: the gear opens the settings panel, which pauses the game (Time.timeScale 0); Cut-ins is kept in PlayerPrefs.
    // P2b-06: the fight ends on the result panel (VICTORY or DEFEAT, the turns, your heroes standing, one Play again button).
    // P2b-11: the scene holds three screens, shown and hidden by this one script: team select (TeamSelectView, driving
    // TeamPicker) → the fight → the result → team select again, with the same five kept in memory. The rival crew is picked by the seed (CrewFor).
    public class BattleScreen : MonoBehaviour
    {
        [Header("The six data files (set by BattleSceneBuilder)")]
        public TextAsset heroes;
        public TextAsset classes;
        public TextAsset traits;
        public TextAsset tuning;
        public TextAsset teams;
        public TextAsset board;

        [Tooltip("How long one beat lasts, in seconds (02 GDD 17.6). Change it while playing to feel the pace.")]
        public float beatSeconds = 0.4f;

        [Tooltip("The cut-in pictures in Assets/Art/CutIns (set by BattleSceneBuilder); heroes.json names them.")]
        public Sprite[] cutInArt;

        [Tooltip("The battle figures in Assets/Art/Figures, named by hero id (set by BattleSceneBuilder; 03 Architecture 8.11). A hero without one stands as the placeholder.")]
        public Sprite[] figureArt;
        [Tooltip("The drawings of the quick moves in Assets/Art/Moves, named <hero id>_<drawing> (set by BattleSceneBuilder; card 111). A hero without a <hero id>_ready is one picture, moved by code.")]
        public Sprite[] moveArt;
        /// <summary>The eight portraits by hero id (D1c); the faces everywhere are crops of these.</summary>
        public Sprite[] portraitArt;
        /// <summary>UI kit v2 by file name, frames first (D1d, 03 Architecture 11.1).</summary>
        public Sprite[] uiArt;

        [Tooltip("The FigureLook shader the figures' rims and dimming use (set by BattleSceneBuilder; the scene refers to it so a build carries it).")]
        public Shader figureShader;

        [Tooltip("The two painted backgrounds in Assets/Art/Backgrounds (set by BattleSceneBuilder; 03 Architecture 11.2). Missing = the clear colour.")]
        public Sprite[] backgroundArt;
        public const string BattleBackground = "bg_skyport_battle";
        public const string TeamBackground = "bg_skyport_team";

        [Tooltip("The font of the cut-in shout, the name line, RIVAL, VICTORY and DEFEAT: Bangers (set by BattleSceneBuilder; 03 Architecture 8.5). Empty = Unity's built-in font.")]
        public Font letteringFont;

        [Tooltip("The font of every other label and number: Barlow Condensed ExtraBold Italic (set by BattleSceneBuilder; 03 Architecture 11.1 D1b). Empty = Unity's built-in font.")]
        public Font labelFont;
        /// <summary>Plain Barlow for the rail's hint sentence (B20).</summary>
        public Font sentenceFont;

        [Tooltip("Every sound and both music loops in Assets/Audio (set by BattleSceneBuilder; 01 Vision Sound and music).")]
        public AudioClip[] sounds;
        [Tooltip("Their levels and cue times, Assets/Data/sound.json (set by BattleSceneBuilder). Empty = a silent game.")]
        public TextAsset sound;

        /// <summary>
        /// The cut-in setting (02 GDD 17.8), kept between runs in PlayerPrefs (a small built-in store of named values that
        /// survives closing the game; 03 Architecture 8.5). <i>First time full, then short</i> until somebody changes it;
        /// a stored number that is no setting also reads as that.
        /// </summary>
        public CutInSetting CutInSetting
        {
            get
            {
                var stored = PlayerPrefs.GetInt(CutInSettingKey, (int)CutInSetting.FirstTimeFullThenShort);
                return System.Enum.IsDefined(typeof(CutInSetting), stored) ? (CutInSetting)stored : CutInSetting.FirstTimeFullThenShort;
            }
            set
            {
                if (CutInSetting == value && PlayerPrefs.HasKey(CutInSettingKey)) return;
                PlayerPrefs.SetInt(CutInSettingKey, (int)value);
                PlayerPrefs.Save();
            }
        }

        public const string CutInSettingKey = "cutin_setting";

        /// <summary>The three rival crews (02 GDD 18.1, OWNER 2026-12-17); the old enemy_crew is retired (tests only).</summary>
        public static readonly string[] EnemyCrews = { "medic_crew", "brawler_crew", "glass_crew" };

        /// <summary>The fight's seed picks the crew, each equally often, so replaying a seed brings back its crew.</summary>
        public static TeamDef CrewFor(GameData data, int seed) => data.Teams[EnemyCrews[seed % EnemyCrews.Length]];

        /// <summary>
        /// P3-01 (03 Architecture 9.5): how many screen pixels a finger must move before uGUI calls it a drag. A tenth of
        /// an inch (about 2.5 mm), never under uGUI's own 10 px: 42 px on the S24, still 10 px on a PC monitor. uGUI's
        /// 10 px alone is 0.6 mm on a phone, so a tap's wobble became a drag, which swallows the tap (Drag.Begin).
        /// <paramref name="dpi"/> is <c>Screen.dpi</c>, which is 0 when the device doesn't say.
        /// </summary>
        public static int DragThreshold(float dpi) => Mathf.Max(10, Mathf.RoundToInt(dpi * 0.1f));

        /// <summary>P3-01 (03 Architecture 9.2, OWNER D2): phones draw at 30 frames a second unless told; the cut-in and the turn bar's slide want 60.</summary>
        public const int FramesPerSecond = 60;

        /// <summary>The six files, loaded by <c>Start</c>. Public to set so a test can start fights without the scene.</summary>
        public GameData Data { get; set; }
        public BattleView View { get; private set; }
        /// <summary>The sound: effects, music, and what each moment of a fight plays. Null without <see cref="sound"/> (most tests).</summary>
        public EffectsPlayer SoundEffects { get; private set; }
        public MusicPlayer Music { get; private set; }
        public FightSounds FightSounds { get; private set; }
        SoundData soundData;
        bool asking;          // AskOtherApps has our output stopped
        bool ultimatePlays;   // from the wind-up until the last hit: the music is ducked
        /// <summary>Team select's view (P2b-11), over the battle while you pick.</summary>
        public TeamSelectView TeamSelect { get; private set; }
        /// <summary>Your five as placed on team select: made empty the first time and kept until the game closes (Q13; 03 8.5).</summary>
        public TeamPicker Picker { get; private set; }

        Fight fight;
        Playback playback;
        int turns;
        bool playAgainPressed, startPressed;
#if UNITY_EDITOR || HEROHQ_DEBUG_START
        DebugStart.State? debugState;   // the shot tool's debug start, until its fight ends (null: a normal start)
#endif

        void Start()
        {
            Application.targetFrameRate = FramesPerSecond;
            // Android's back button arrives as Escape.
            // An action and not a look at the key each frame: that lost the first press, since the phone's keyboard only exists from then on.
            back = new InputAction("Back", InputActionType.Button, "<Keyboard>/escape");
            back.performed += _ => GoBack();
            back.Enable();
            var events = UnityEngine.EventSystems.EventSystem.current;
            if (events != null) events.pixelDragThreshold = DragThreshold(Screen.dpi);

            // GameData.Load collects every problem in the files and throws once with the whole list,
            // which Unity shows in the Console.
            var roster = heroes.text;
#if UNITY_EDITOR || HEROHQ_DEBUG_START
            var standIns = DebugStart.Requested() == DebugStart.State.Roster;
            if (standIns) roster = DebugStart.WithStandIns(roster, DebugStart.Number);
#endif
            Data = GameData.Load(roster, classes.text, traits.text, tuning.text, teams.text, board.text);
#if UNITY_EDITOR || HEROHQ_DEBUG_START
            if (standIns)
            {
                portraitArt = DebugStart.WithStandIns(portraitArt, Data);
                figureArt = DebugStart.WithStandIns(figureArt, Data);
            }
#endif
            BuildView();
            if (Music != null) StartCoroutine(AskOtherApps());
#if UNITY_EDITOR || HEROHQ_DEBUG_START
            DebugStart.LogSounds(this);
#endif
            StartCoroutine(Run());
        }

        /// <summary>Builds the screen's boxes and hands the view's taps to <see cref="TapHero"/>, <see cref="TapEmpty"/>
        /// and <see cref="TapButton"/>. Public so a test can build it without playing the scene.</summary>
        public void BuildView()
        {
            CutIn.LetteringFont = letteringFont;
            BattleView.SetUiArt(uiArt);
            BattleView.SentenceFont = sentenceFont;
            BattleView.LabelFont = labelFont;   // before the view: the result panel's VICTORY / DEFEAT is made in Build
            View = new BattleView();
            View.ArtFor = FigureLook;
            View.FaceFor = FaceOf;
            View.Build(transform);
            View.BattleBackdrop = Background(BattleBackground);
            View.HeroTapped = TapHero;
            View.EmptyTapped = TapEmpty;
            View.ButtonTapped = TapButton;
            View.HeroHeld = HoldHero;
            View.ButtonHeld = HoldButton;
            View.HoldEnded = EndHold;
            View.MayPick = MayPick;   // P2b-09: FieldTap asks who may be picked for the armed skill
            View.Settings.GearTapped = OpenSettings;
            View.Settings.CloseTapped = Resume;
            View.Settings.QuitTapped = QuitFight;
            View.Settings.CutInChosen = ChooseCutIn;

            if (sound != null) BuildSound();
            View.UltimateFills = () => SoundEffects?.Play(SoundData.UltimateFills);

            TeamSelect = new TeamSelectView { FaceFor = FaceOf, FigureFor = id => FigureLook(id)?.Sprite };
            TeamSelect.Build(View.SafeArea, View.Card.Root.transform);
            TeamSelect.StartTapped = StartFight;
            TeamSelect.HeroHeld = HoldTeamHero;
            TeamSelect.HoldEnded = EndHold;
            TeamSelect.Placed = () => SoundEffects?.Play(SoundData.PlaceHero);
            TeamSelect.Tapped = PlayTap;
            TeamSelect.TagsShown = View.Settings.DimGear;
        }

        // ---- sound (01 Vision Sound and music; 03 Architecture 12) ---------------------------------------------------------

        public const string MusicVolumeKey = "music_volume", EffectsVolumeKey = "effects_volume";

        void BuildSound()
        {
            soundData = SoundData.Load(sound.text);
            var box = new GameObject("Sound");
            box.transform.SetParent(transform, false);
            SoundEffects = new EffectsPlayer(box, soundData, sounds);
            Music = new MusicPlayer(box, soundData, sounds);
            FightSounds = new FightSounds(SoundEffects, soundData);
            SoundEffects.Volume = SavedVolume(EffectsVolumeKey, "start_effects") / 100f;
            Music.Volume = SavedVolume(MusicVolumeKey, "start_music") / 100f;

            // The gear panel's sliders: heard while you drag, kept when the finger lifts (02 GDD 17.8).
            var (music, effects) = (View.Settings.Music, View.Settings.Effects);
            music.Changed = value => Music.Volume = value / 100f;
            music.Released = value => SaveVolume(MusicVolumeKey, value);
            effects.Changed = value => SoundEffects.Volume = value / 100f;
            effects.PassedTen = () => SoundEffects.Play(SoundData.LightHit);
            effects.Released = value =>
            {
                SoundEffects.Play(SoundData.LightHit);
                SaveVolume(EffectsVolumeKey, value);
            };
        }

        int SavedVolume(string key, string start) =>
            soundData == null ? 0 : Mathf.Clamp(PlayerPrefs.GetInt(key, (int)soundData[start]), 0, 100);

        static void SaveVolume(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
        }

        void PlayTap() => SoundEffects?.Play(SoundData.Tap);

        void PlayMusic(string loop, string fade)
        {
            if (Music != null) Music.Play(loop, soundData[fade]);
        }

        /// <summary>One frame of sound. Real seconds, not the game's: the settings panel's pause stops neither the music nor the panel's own sounds.</summary>
        public void StepSound(float seconds)
        {
            if (SoundEffects == null) return;
            FightSounds.Step();
            SoundEffects.Step(seconds);
            Music.Ducked = ultimatePlays && !SettingsOpen;   // the panel's Music slider is heard as it is
            Music.Step(seconds);
        }

        // A call, or leaving the game: Unity stops the game, and all sound waits where it is.
        void OnApplicationPause(bool paused)
        {
            AudioListener.pause = paused;
            if (!paused && Music != null) StartCoroutine(AskOtherApps());
        }

        // Another app's music keeps playing and ours stays silent (OWNER 2026-12-19). Android only says whether anything plays, ours
        // included, so our own output stops for the moment of asking. It needs up to 0.3 s to fall quiet (measured): still playing
        // after a second means another app. Asked at the start and on every return to the game.
        IEnumerator AskOtherApps()
        {
            asking = true;
            var plays = false;
#if UNITY_ANDROID && !UNITY_EDITOR
            AudioSettings.Mobile.StopAudioOutput();
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var audio = activity.Call<AndroidJavaObject>("getSystemService", "audio"))
                for (var i = 0; i < 10 && (plays = audio.Call<bool>("isMusicActive")); i++)
                    yield return new WaitForSecondsRealtime(0.1f);
            AudioSettings.Mobile.StartAudioOutput();
#endif
            asking = false;
            Music.Silent = plays;
            yield break;
        }

        // The panel pauses the game; if the screen goes while it is open (the scene closes), time must not stay stopped.
        InputAction back;

        void OnDestroy()
        {
            back?.Dispose();
            if (SettingsOpen) Time.timeScale = 1;
        }

        void Update()
        {
            // The phone turns between its two landscape sides, which moves the notch: keep the boxes clear of it.
            View?.FitSafeArea();
            View?.ShowGearUnlessCovered();
            StepSound(Mathf.Min(Time.unscaledDeltaTime, 0.1f));   // the first frame after a pause would count the whole pause
        }

        // The loop of 03 Architecture 7.2 (4.3 with the waiting added). A coroutine is a method Unity runs a piece
        // at a time: at each `yield` it stops and carries on from there a later frame, so the game keeps drawing
        // while the fight waits (see the Glossary).
        IEnumerator Run()
        {
            var barLength = (int)Data.Tuning["turn_bar_length"];
#if UNITY_EDITOR || HEROHQ_DEBUG_START
            debugState = DebugStart.Requested();   // shot tool: straight into one battle state (DebugStart.cs)
            if (debugState == DebugStart.State.Roster)   // a normal start, with more heroes
            {
                debugState = null;
                DebugStart.SayReady(DebugStart.State.Roster);
            }
            if (debugState != null) Debug.Log($"Battle: debugState start {debugState}");
            if (debugState == DebugStart.State.Fight || debugState == DebugStart.State.Result || debugState == DebugStart.State.Defeat) FindAnyObjectByType<AudioListener>().gameObject.AddComponent<MixRecorder>();
#endif
            while (true)
            {
                TeamDef players;
                int seed;
#if UNITY_EDITOR || HEROHQ_DEBUG_START
                if (debugState != null)
                {
                    ShowTeamSelect();   // the same clearing as a normal start
                    players = DebugStart.TeamFor(Data);
                    seed = DebugStart.SeedFor(Data, debugState.Value);
                }
                else
#endif
                {
                    // P2b-11: team select first; Start fight (five placed) carries on.
                    ShowTeamSelect();
                    yield return new WaitUntil(() => startPressed);
                    players = Picker.ToTeam();
                    PlayerPrefs.SetString(LastTeamKey, Picker.Saved());
                    PlayerPrefs.Save();
                    // A new seed every fight, printed in the corner and the Console so a strange fight can be replayed.
                    seed = Random.Range(1, 1000000);
                }
                TeamSelect.Hide();
                PlayMusic(SoundData.BattleMusic, "music_change_fade");
                View.BottomBand.gameObject.SetActive(true);

                var enemies = CrewFor(Data, seed);
                Debug.Log($"Battle: {Describe(players)} against {enemies.Id}, seed {seed}");
                fight = Fight.Create(Data, players, enemies, seed);
                var autoplay = false;
#if UNITY_EDITOR || HEROHQ_DEBUG_START
                if (debugState != null)
                {
                    DebugStart.Prepare(fight, debugState.Value);
                    autoplay = DebugStart.PlaysYourSide(debugState.Value);
                }
#endif
                PlayerLeaderId = players.Leader;
                EnemyLeaderId = enemies.Leader;
                playback = new Playback(fight);
                FigureMotion.Tune = FigureMotion.Timing.From(Data.Tuning);
                turns = 0;
                View.ShowFight(fight, Data.Board);
                View.ShowLeaders(PlayerLeaderId, EnemyLeaderId);
                View.ShowSeed(seed);
                yield return StartCoroutine(Play(fight.StartEvents));   // the fight-start leader skills and passives
#if UNITY_EDITOR || HEROHQ_DEBUG_START
                if (debugState != null)   // the plates show the charge and Health that Prepare gave
                {
                    foreach (var h in fight.Players.Concat(fight.Enemies))
                    {
                        playback.SetCharge(h, h.Charge);
                        playback.SetHealth(h, h.Health);
                    }
                    View.SyncAfterAction(fight, playback);
                }
#endif

                while (fight.Outcome == Outcome.Going)
                {
                    yield return StartCoroutine(Play(fight.AdvanceToChoice()));   // turn starts; a stunned turn is skipped here
                    if (fight.Acting == null) break;                    // nobody left to choose: the fight is over
                    View.ShowBar(fight.PredictTurns(barLength));        // NOW first
                    View.ShowActing(fight.Acting);

                    Choice choice;
                    if (fight.Acting.Side == Side.Player && !autoplay)
                    {
                        BeginYourTurn(fight);                           // P2a-09: your side waits for your taps
#if UNITY_EDITOR || HEROHQ_DEBUG_START
                        if (debugState == DebugStart.State.Burst) yield return Freeze(BattleView.RailSlideSeconds + DebugStart.Number / 1000f);
                        if (debugState != null && !DebugStart.PlaysYourSide(debugState.Value)) DebugStart.SayReady(debugState.Value);
#endif
                        yield return new WaitUntil(() => Committed.HasValue);
                        choice = Committed.Value;
                    }
                    else
                    {
                        choice = EnemyAI.Choose(fight);
                        View.ShowEnemyAction(fight.Acting, choice);     // banner and a red outline on the target (17.7)
                        yield return new WaitForSeconds(beatSeconds);   // one beat to see whom it aims at
                        View.ClearAim();
                    }

                    var acted = fight.Act(choice);
                    yield return StartCoroutine(Play(acted, choice.Target));
                    View.ShowActing(null);
#if UNITY_EDITOR || HEROHQ_DEBUG_START
                    if (autoplay && DebugStart.Reached(debugState.Value, acted)) autoplay = false;   // from here, your taps again
#endif
                }

                Debug.Log($"Battle: {fight.Outcome} after {turns} turns (seed {seed})");
                if (View.ShowWin(fight.Outcome == Outcome.Won ? Side.Player : Side.Enemy)) yield return new WaitForSeconds(FigureMoves.WinSeconds);
                ShowResult();
#if UNITY_EDITOR || HEROHQ_DEBUG_START
                if (debugState == DebugStart.State.Fight || debugState == DebugStart.State.Result || debugState == DebugStart.State.Defeat) DebugStart.SayReady(debugState.Value);
                debugState = null;   // Play again is a normal start
#endif
                yield return new WaitUntil(() => playAgainPressed);    // Play again goes back to team select, the same five on the same squares
            }
        }

        // "kal@F2, …, leader kal": the team in the Console line, so a strange fight can be set up again.
        static string Describe(TeamDef team) =>
            string.Join(", ", team.Squares.Select((square, i) => $"{team.Slots[i]}@{square}")) + $", leader {team.Leader}";

        // ---- team select (P2b-11; 02 GDD 17.2; 03 Architecture 8.3 C3 + C4) -----------------------------------------------

        /// <summary>
        /// Team select comes up over the battle: the result and anything left of a fight go, and the picker (empty the first time,
        /// then your last five on the same squares with the same leader) is drawn. Public so a test can open it.
        /// </summary>
        /// <summary>B45: where the last team (<see cref="TeamPicker.Saved"/>) is kept between runs.</summary>
        public const string LastTeamKey = "last_team";

        public void ShowTeamSelect()
        {
            if (Data == null) throw new System.InvalidOperationException("Team select needs the data files.");
            if (Picker == null)
            {
                // B45 (OWNER 2026-12-10): the last squad and leader come back after a restart (PlayerPrefs).
                Picker = new TeamPicker(Data);
                Picker.Restore(PlayerPrefs.GetString(LastTeamKey, ""));
            }
            startPressed = false;
            PlayMusic(SoundData.TeamMusic, "music_change_fade");
            CardOf = null;
            View.HideHold();
            View.ClearShow();
            View.ClearFight();   // B1: team select is see-through (D2), so no figures, plates or turn bar stay behind it
            View.Result.Hide();
            View.HideButtons(slide: false);
            View.ShowActing(null);
            TeamSelect.Show(Picker, Data);
            View.BottomBand.gameObject.SetActive(false);   // B40: the fight's rail is not drawn under team select's hint band
            View.ShowBackground(Background(TeamBackground));
        }

        Sprite Background(string name) => backgroundArt?.FirstOrDefault(s => s != null && s.name == name);

        /// <summary>Start fight with five placed: the loop makes the fight from <see cref="TeamPicker.ToTeam"/>.</summary>
        public void StartFight()
        {
            if (SettingsOpen || TeamSelect == null || !TeamSelect.Visible || Picker == null || !Picker.CanStart) return;
            PlayTap();
            startPressed = true;
        }

        /// <summary>Start fight was pressed and the loop has not yet made the fight.</summary>
        public bool StartPressed => startPressed;

        /// <summary>
        /// A hold on a roster card or a placed hero (17.1): their card opens, with this team's final stats if placed, and the
        /// leader skill if they hold the crown. Nothing is placed or picked up.
        /// </summary>
        public void HoldTeamHero(string heroId)
        {
            if (SettingsOpen || Data == null || Picker == null) return;
            var hero = TeamSelect.FighterOf(heroId);
            CardOf = hero;
            View.ShowCard(HeroCard.Of(Data, hero, Picker.IsPlaced(heroId) && Picker.Leader == heroId));
        }

        // ---- the result (P2b-06; 02 GDD 17.8; 03 Architecture 8.1 A6, R34) --------------------------------------------------

        /// <summary>
        /// The turns in a batch of events, counted as the fight report counts them (4.10): every <c>TurnStarted</c>, a
        /// stunned, skipped turn included.
        /// </summary>
        public static int TurnsIn(IReadOnlyList<FightEvent> batch) => batch.Count(e => e.Kind == FightEventKind.TurnStarted);

        /// <summary>
        /// The fight is decided: the result panel opens with the turns counted so far and how many of <b>your</b> heroes are
        /// standing (a defeat gives 0 of 5, R34). Public so a test can open it without playing a whole fight.
        /// </summary>
        public void ShowResult()
        {
            playAgainPressed = false;
            PlayMusic(null, "music_end_fade");
            Music?.PlayOnce(fight.Outcome == Outcome.Won ? SoundData.WinMusic : SoundData.LoseMusic);   // S8: over the fade, as the word lands
            var standing = fight.Players.Count(h => !h.KnockedOut);
            View.ShowEnd(fight.Outcome, turns, standing, fight.Players.Count, PlayAgain, Rewards(Data), fight.Outcome == Outcome.Won ? PlayerLeaderId : EnemyLeaderId);
        }

        /// <summary>The kit icons of the placeholder rewards (card 70) and their tuning names; which rewards exist is a /designer task.</summary>
        public static readonly (string icon, string tuning)[] RewardKinds =
            { ("ink_reward_coins", "reward_coins"), ("ink_reward_crystal", "reward_crystals"), ("ink_reward_shard", "reward_shards") };

        /// <summary>The Victory rewards from tuning.json (placeholders, card 70); a missing or zero amount is left out.</summary>
        public static List<(string icon, int amount)> Rewards(GameData data) =>
            RewardKinds.Where(k => data != null && data.Tuning.TryGetValue(k.tuning, out var n) && n > 0)
                       .Select(k => (k.icon, (int)data.Tuning[k.tuning])).ToList();

        /// <summary>The Play again button: the loop goes back to team select with the same five (P2b-11).</summary>
        public void PlayAgain()
        {
            PlayTap();
            playAgainPressed = true;
        }

        /// <summary>The result's button was pressed and the loop has not yet started the next fight.</summary>
        public bool PlayAgainPressed => playAgainPressed;

        // Shows a batch of events one at a time (P2a-08). Show takes each event into Playback, draws it and says how
        // long to wait: a beat for what shows over a hero, 0.8 s for a skipped turn's banner, nothing for bookkeeping;
        // an ultimate waits for its cut-in to hand the screen back (P2b-01), or 0.3 s for the off look. At the end the
        // effect chips and the Barrier are redrawn from the fighters. A turn counts when it starts, a skipped one too
        // (as the fight report counts them, 4.10).
        IEnumerator Play(IReadOnlyList<FightEvent> batch, Fighter aimed = null)
        {
            turns += TurnsIn(batch);
            View.AimedAt = aimed;
            FigureMoves move = null;
            foreach (var e in batch)
            {
                // 01 Vision Battle animation: an Ultimate winds up before its cut-in; every skill lunges after it, and the
                // hits that follow show once the lunge reaches the enemy.
                HeroFigure actor = null;
                if (e.Kind == FightEventKind.SkillUsed && e.Who != null) View.Figures.TryGetValue(e.Who, out actor);
                if (actor != null && e.Button == HeroHQ.Rules.Button.Ultimate)
                {
                    actor.WindUp();
                    FightSounds?.WindUp(CutInTiming.Pick(CutInSetting, HasSeen(e.Who.Hero.Id)));
                    ultimatePlays = true;
#if UNITY_EDITOR || HEROHQ_DEBUG_START
                    if (debugState == DebugStart.State.Windup) yield return Freeze(FigureMotion.Tune.WindUpSeconds * 0.8f);
#endif
                    yield return new WaitForSeconds(FigureMotion.Tune.WindUpSeconds);
                }
                var hold = Show(fight, playback, e, out var cutIn);
#if UNITY_EDITOR || HEROHQ_DEBUG_START
                if (debugState != null && DebugStart.FreezeAfter(debugState.Value) >= 0 && DebugStart.Shows(debugState.Value, e))
                {
                    yield return new WaitForSeconds(DebugStart.FreezeAfter(debugState.Value));
                    Time.timeScale = 0;   // the shot tool's still: a debug start ends here, the fight held for good
                    DebugStart.SayReady(debugState.Value);
                    while (true) yield return null;
                }
#endif
                if (cutIn != null) yield return new WaitUntil(() => cutIn == null || cutIn.BattleShows);
                else if (hold > 0) yield return new WaitForSeconds(hold);
                if (actor != null && !SkillResolver.TouchesEnemies(SkillResolver.Skill(e.Who, e.Button.Value))) actor.Settle();   // B123: a heal or a shield goes nowhere
                else if (actor != null)
                {
                    // At the hero it was aimed at, or for a skill with no choice the first enemy it touches.
                    var foe = aimed != null && aimed.Side != e.Who.Side ? aimed : batch.FirstOrDefault(b => Strikes(b, e.Who))?.Who;
                    var lands = batch.Any(b => b.Kind == FightEventKind.Damaged && b.Who == foe);
                    var reach = actor.Attack(foe == null ? null : View.Figures[foe], e.Button == HeroHQ.Rules.Button.Special, lands, View.LungeBy(actor));
                    move = actor.Moves;
#if UNITY_EDITOR || HEROHQ_DEBUG_START
                    if (debugState == DebugStart.State.Lunge && DebugStart.Shows(debugState.Value, e)) yield return Freeze(reach * 0.8f);
#endif
                    yield return new WaitForSeconds(reach);
                }
            }
            View.SyncAfterAction(fight, playback);
            ultimatePlays = false;
            while (move != null && move.Playing) yield return null;   // home again before the next hero starts
        }

        static bool Strikes(FightEvent e, Fighter actor) =>
            (e.Kind == FightEventKind.Damaged || e.Kind == FightEventKind.Missed) && e.Who.Side != actor.Side;

#if UNITY_EDITOR || HEROHQ_DEBUG_START
        // The shot tool's still of a moment: wait, then hold the fight for good (as the MISS freeze above).
        IEnumerator Freeze(float after)
        {
            yield return new WaitForSeconds(after);
            Time.timeScale = 0;
            DebugStart.SayReady(debugState.Value);
            while (true) yield return null;
        }
#endif

        // ---- the cut-in (P2b-01; 03 Architecture 8.1 A1, 8.5; 02 GDD 17.7) -------------------------------------------

        /// <summary>
        /// Shows one event and says how many seconds to wait. An ultimate's use starts the cut-in instead, when the
        /// setting and the "seen" flags give full or short (<paramref name="cutIn"/> is then set: wait until it hands the
        /// screen back, acceptance 3); with "off" it is the 0.3 s off look as in 2a. Every other event is
        /// <see cref="BattleView.ShowEvent"/>'s. Public so a test can play events without the coroutine.
        /// </summary>
        public float Show(Fight fight, Playback playback, FightEvent e, out CutIn cutIn)
        {
            cutIn = null;
            if (e.Kind == FightEventKind.SkillUsed && e.Button == HeroHQ.Rules.Button.Ultimate)
            {
                var hero = e.Who.Hero;
                var version = CutInTiming.Pick(CutInSetting, HasSeen(hero.Id));
                if (version != CutInVersion.Off)
                {
                    if (version == CutInVersion.Full) MarkSeen(hero.Id);   // reading R30: seen when the full one starts
                    playback.Apply(e);
                    var colours = Colours(fight.Data, hero);
                    cutIn = CutIn.Show(View.Canvas.transform, e.Who, version, colours.background, colours.glow,
                                       CutInDrawing(hero), Art(hero.Cutin.Behind));
                    FightSounds?.Shown(e, cutIn: true);
                    FightSounds?.CutInStarted(cutIn.Clock);
                    return 0;
                }
            }
            FightSounds?.Shown(e, cutIn: false);
            return View.ShowEvent(e, playback, beatSeconds);
        }

        Material silhouette, dimmed;
        /// <summary>The move drawings' one scale: a standing hero is this many px, head to feet (cut_moves.py).</summary>
        const float MovesStand = 432;

        /// <summary>
        /// The picture hero <paramref name="id"/> stands as on the board and the two looks drawn on it (03 Architecture 8.11), or
        /// null: no file in <c>Assets/Art/Figures</c> with that id for the builder to find (or no shader), so the placeholder.
        /// The looks are two materials of the FigureLook shader, shared by every figure: <i>silhouette</i> (a flat colour in
        /// the picture's shape, for the glow, aim and acting rims) and <i>dimmed</i> (halfway to grey).
        /// </summary>
        public HeroFigure.ArtLook FigureLook(string id)
        {
            var sprite = id == null || figureArt == null || figureShader == null ? null : figureArt.FirstOrDefault(s => s != null && s.name == id);
            if (sprite == null) return null;
            var moves = moveArt?.Where(s => s != null && s.name.StartsWith(id + "_")).ToDictionary(s => s.name.Substring(id.Length + 1));
            if (moves != null && moves.TryGetValue(FigureMoves.Ready, out var ready))
            {
                Material Bending(string name, string property = null, float value = 0)
                {
                    var material = new Material(figureShader) { name = name };
                    material.EnableKeyword("BEND");
                    material.SetTexture("_BendTex", moves["ready_bend"].texture);
                    if (property != null) material.SetFloat(property, value);
                    return material;
                }
                return new HeroFigure.ArtLook
                {
                    Sprite = ready, Moves = moves, Stands = MovesStand,
                    Bending = Bending("Figure bending"), Silhouette = Bending("Figure bending silhouette", "_Fill", 1), Dimmed = Bending("Figure bending dimmed", "_Grey", 0.5f),
                };
            }
            if (silhouette == null)
            {
                silhouette = new Material(figureShader) { name = "Figure silhouette" };
                silhouette.SetFloat("_Fill", 1);
                dimmed = new Material(figureShader) { name = "Figure dimmed" };
                dimmed.SetFloat("_Grey", 0.5f);
            }
            return new HeroFigure.ArtLook { Sprite = sprite, Silhouette = silhouette, Dimmed = dimmed };
        }

        /// <summary>
        /// The hero's face crop in the shape asked for (hero-card fast lane, <see cref="HeroFace"/>), or null: the hero has no
        /// portrait (D1c), or the portraits are missing, so the hero keeps their letters.
        /// </summary>
        public Sprite FaceOf(HeroDef hero, HeroFace.Shape shape)
        {
            var id = hero?.Id;
            var portrait = id == null || portraitArt == null ? null : portraitArt.FirstOrDefault(s => s != null && s.name == id);
            return HeroFace.Crop(portrait, shape);
        }

        /// <summary>The picture <paramref name="name"/> names (heroes.json's <c>drawing</c> or <c>behind</c>), or null.</summary>
        /// <summary>
        /// The picture in hero <paramref name="hero"/>'s cut-in: their drawing, or until it exists (OWNER 2026-12-10) their
        /// battle figure from <c>Assets/Art/Figures</c>, so the cut-in still reads as that hero; null, the placeholder.
        /// </summary>
        public Sprite CutInDrawing(HeroDef hero) =>
            Art(hero.Cutin.Drawing) ?? (figureArt == null ? null : figureArt.FirstOrDefault(s => s != null && s.name == hero.Id));

        public Sprite Art(string name) =>
            name == null || cutInArt == null ? null : cutInArt.FirstOrDefault(s => s != null && s.name == name);

        /// <summary>The hero's pantheon trait's cut-in colours (03 Architecture 3.3).</summary>
        public static (Color background, Color glow) Colours(GameData data, HeroDef hero)
        {
            var colours = hero.Traits.Select(t => data.Traits[t]).First(t => t.Kind == "pantheon").CutinColors;
            return (Hex(colours.Background), Hex(colours.Glow));
        }

        static Color Hex(string hex) =>
            ColorUtility.TryParseHtmlString(hex, out var colour) ? colour : throw new System.FormatException($"not a colour: {hex}");

        /// <summary>
        /// "Seen it" per hero id, both sides (02 GDD 17.7), kept between runs in PlayerPrefs (a small built-in store of
        /// named values that survives closing the game; 03 Architecture 8.5). The key is this prefix and the hero's id.
        /// </summary>
        public const string SeenKeyPrefix = "cutin_seen_";

        public static bool HasSeen(string heroId) => PlayerPrefs.GetInt(SeenKeyPrefix + heroId, 0) == 1;

        public static void MarkSeen(string heroId)
        {
            if (HasSeen(heroId)) return;
            PlayerPrefs.SetInt(SeenKeyPrefix + heroId, 1);
            PlayerPrefs.Save();
        }

        // ---- settings and pause (P2b-05; 02 GDD 17.8; 03 Architecture 8.1 A5, R33) -----------------------------------------
        //
        // The gear opens one panel. While it is open Time.timeScale is 0 (Unity's game clock stops: every wait of the fight,
        // the cut-in, the sliding boxes and the floating numbers count that clock, so all of them stand still) and a shade
        // over the whole screen takes every tap. The tap methods below also refuse while it is open, so no path reaches the
        // field or the buttons. Resume changes nothing but the clock: the buttons stay where they were.

        /// <summary>The settings panel is open, and the game is paused.</summary>
        public bool SettingsOpen { get; private set; }

        /// <summary>The gear was tapped: the panel opens (a card held open closes), and the game pauses. Public so a test can tap it.</summary>
        public void OpenSettings()
        {
            if (SettingsOpen) return;
            SettingsOpen = true;
            SoundEffects?.Hold();
            PlayTap();
            CardOf = null;
            View.HideHold();
            View.SettleBar();   // B88: a bar slide frozen by the pause left the old NOW entry on screen beside the new one
            Time.timeScale = 0;
            View.Settings.Show(CutInSetting, SavedVolume(MusicVolumeKey, "start_music"), SavedVolume(EffectsVolumeKey, "start_effects"), 
                               noFight: View.Result.gameObject.activeSelf || (TeamSelect != null && TeamSelect.Visible));
        }

        /// <summary>The cross, the wide Close or the back button: the panel closes and the game runs again. Nothing else moves (the buttons are not slid again).</summary>
        public void Resume()
        {
            if (!SettingsOpen) return;
            SettingsOpen = false;
            Time.timeScale = 1;
            View.Settings.Hide();
            SoundEffects?.CarryOn();
            PlayTap();
        }

        /// <summary>A Cut-ins choice: kept at once (it applies to the next ultimate, also in this fight) and lit in the panel.</summary>
        public void ChooseCutIn(CutInSetting setting)
        {
            PlayTap();
            CutInSetting = setting;
            View.Settings.ShowChoice(setting);
        }

        /// <summary>
        /// Quit fight (17.8): the fight ends with no result and team select comes back with the same five (P2b-11). Every
        /// wait stops with the coroutines, a cut-in or banner on screen goes, nothing is armed, and the clock runs again.
        /// The new fight puts the buttons away at once, so it starts with them hidden until your first choice (03 8.10).
        /// </summary>
        public void QuitFight()
        {
            StopAllCoroutines();
            if (asking) StartCoroutine(AskOtherApps());   // cut short, it would leave the game without sound
            SoundEffects?.StopAll();
            FightSounds?.Clear();
            ultimatePlays = false;
            PlayTap();
            if (SettingsOpen)
            {
                SettingsOpen = false;
                View.Settings.Hide();
            }
            Time.timeScale = 1;
            fight = null;
            playback = null;
            Armed = null;
            Aimed = null;
            Committed = null;
            Reason = null;
            CardOf = null;
            View.HideHold();
            View.ClearShow();
            View.HideButtons(slide: false);
            if (Data != null) StartCoroutine(Run());   // back to team select (a test with no data has none to show)
        }

        // ---- holds (P2b-03; 02 GDD 17.1, 17.4, 17.5; 03 Architecture 8.1 A3) ------------------------------------------
        //
        // A finger held 0.4 s (Hold) opens the hero card, or reads a button's sentence; lifting closes it. A hold never
        // arms, commits or re-aims: these methods touch no tap state, and the click that ends a hold is dropped by Hold.

        /// <summary>The hero ids of the two named leaders (teams.json), set when a fight starts; the card shows the leader skill only for them.</summary>
        public string PlayerLeaderId { get; set; }
        public string EnemyLeaderId { get; set; }

        /// <summary>The hero whose card is open, or null.</summary>
        public Fighter CardOf { get; private set; }

        /// <summary>
        /// A hold on a hero's figure: their card opens. A hold on one of their turn-bar entries (<paramref name="fromBar"/>):
        /// every entry of theirs lights and their figure gets the bright ring, and no card opens, so nothing hides the ring
        /// (17.4, finding H1 option A). Public so a test can hold.
        /// </summary>
        public void HoldHero(Fighter hero, bool fromBar)
        {
            if (fromBar) { View.ShowSpot(hero); return; }
            var data = View.Fight?.Data ?? Data;
            if (data == null) return;
            var leader = hero.Hero.Id == (hero.Side == Side.Player ? PlayerLeaderId : EnemyLeaderId);
            CardOf = hero;
            View.ShowCard(HeroCard.Of(data, hero, leader));
        }

        /// <summary>
        /// A hold on a skill button (17.5): the info strip shows that skill's sentence, even for a button that is grey
        /// (what will my ultimate do?). Nothing is armed. Only while your hero is choosing, when there are skills to read.
        /// </summary>
        public void HoldButton(Button button)
        {
            if (!Choosing) return;
            var skill = fight.Options[(int)button].Skill;
            View.ShowInfo(BattleView.RailHintOf(skill), skill.Name);   // B4: the name leads the hint in gold
        }

        /// <summary>Android's back button: closes the settings panel as its cross does (card 133), else puts an open hero card away (card 136).</summary>
        public void GoBack()
        {
            if (SettingsOpen) Resume();
            else if (TeamSelect.TagsOpen) TeamSelect.OpenTags(false);
            else if (CardOf != null) EndHold();
        }

        /// <summary>The finger lifted: the card closes, the lights go out, and the info strip says what it said before.</summary>
        public void EndHold()
        {
            CardOf = null;
            View.HideHold();
            if (Choosing) ShowChoosing();
        }

        // ---- your turn (P2a-09; 02 GDD 17.5: arm, then commit) -----------------------------------------------------
        //
        // Plain methods, so a test can tap without a mouse. The rules decide who may be chosen (Fight.Options), what a
        // skill will touch (SkillResolver.WillTouch) and who is covered (Targeting.Covered); these methods only keep
        // which button is armed and which hero is aimed at, and say when the choice is made.

        /// <summary>The armed button, or null.</summary>
        public Button? Armed { get; private set; }
        /// <summary>The hero an area skill is aimed at (its first tap), or null.</summary>
        public Fighter Aimed { get; private set; }
        /// <summary>Set by the committing tap; the fight loop then plays it. Null while you are still choosing.</summary>
        public Choice? Committed { get; private set; }
        /// <summary>Why the last tap did nothing ("Front row first."), or null; shown in the info strip until the next tap.</summary>
        public string Reason { get; private set; }

        public const string FrontRowFirst = "Front row first.";

        /// <summary>Your hero is choosing: nothing armed, the buttons unlocked. Public so a test can start a turn.</summary>
        public void BeginYourTurn(Fight fight)
        {
            if (fight.Acting == null || fight.Acting.Side != Side.Player)
                throw new System.InvalidOperationException("Only your own hero's turn waits for taps.");
            this.fight = fight;
            Armed = null;
            Aimed = null;
            Committed = null;
            Reason = null;
            ShowChoosing();
        }

        // Taps count only while your hero is choosing: on an enemy's turn and while it plays back the buttons are hidden (17.3.1).
        // The panel counts as not choosing: no tap reaches the field or the buttons while it is open (P2b-05).
        bool Choosing => !SettingsOpen && fight != null && fight.Acting != null && fight.Acting.Side == Side.Player && !Committed.HasValue;

        /// <summary>
        /// A button: an unusable one does nothing (its grey look and number say why); another button arms it; the armed
        /// one again commits a skill with no choice, or an area skill already aimed, and otherwise takes it back.
        /// </summary>
        public void TapButton(Button button)
        {
            if (!Choosing) return;
            var option = fight.Options[(int)button];
            Reason = null;
            if (option.Usable) PlayTap();   // a button you can't use gets its own sound later (S2, 3)
            if (Armed == button)
            {
                if (!option.NeedsChoice) { Commit(new Choice(button, null)); return; }
                if (Aimed != null) { Commit(new Choice(button, Aimed)); return; }
                Armed = null;
            }
            else if (option.Usable)
            {
                Armed = button;
                Aimed = null;
            }
            else if (button == Button.Special)
            {
                // 17.15: a waiting Special shakes and says when it is ready; it arms nothing.
                Reason = BattleView.ReadyWhen(option.Skill.Name, fight.Acting.Cooldown);
                View.ShakeButton(button);
            }
            ShowChoosing();
        }

        /// <summary>
        /// A hero: with a one-hero skill armed, a hero you may choose commits at once; with an area skill, the first tap
        /// aims (the heroes it will hit are outlined), the same hero again commits, another re-aims. A hero you can't
        /// choose commits nothing and the info strip says why. With nothing armed, nothing happens. A skill that needs
        /// no choice commits on a tap on any hero it will touch (they are outlined); another hero does nothing.
        /// </summary>
        public void TapHero(Fighter hero)
        {
            if (!Choosing || !Armed.HasValue) return;
            var option = fight.Options[(int)Armed.Value];
            if (!option.NeedsChoice)
            {
                // No choice (17.5, OWNER 2026-11-18): a tap on any outlined hero fires it; any other hero does nothing.
                if (SkillResolver.WillTouch(fight, fight.Acting, option.Button, null).Contains(hero))
                    Commit(new Choice(Armed.Value, null));
                else if (!hero.KnockedOut) View.Figures[hero].Shake();   // P2b-09 (17.3.1 Q4): a hero you can't pick shakes
                return;
            }
            if (option.Choosable.Contains(hero))
            {
                Reason = null;
                if (!AimsFirst(option) || Aimed == hero)
                {
                    Commit(new Choice(Armed.Value, hero));
                    return;
                }
                Aimed = hero;
            }
            else
            {
                Reason = WhyNot(option, hero);
                if (!hero.KnockedOut) View.Figures[hero].Shake();   // 17.3.1 Q4: a hero you can't pick shakes and nothing else happens
            }
            ShowChoosing();
        }

        /// <summary>
        /// Who a tap on the field may pick now (17.3.1 *Taps on the field*): with a skill armed on your hero's choice, the
        /// glowing heroes, or for a skill with no choice the outlined ones (17.5). Nobody otherwise.
        /// </summary>
        public bool MayPick(Fighter hero)
        {
            if (!Choosing || !Armed.HasValue) return false;
            var option = fight.Options[(int)Armed.Value];
            return option.NeedsChoice ? option.Choosable.Contains(hero)
                                      : SkillResolver.WillTouch(fight, fight.Acting, option.Button, null).Contains(hero);
        }

        /// <summary>The field where no hero stands: takes the armed skill back.</summary>
        public void TapEmpty()
        {
            if (!Choosing) return;
            Armed = null;
            Aimed = null;
            Reason = null;
            ShowChoosing();
        }

        // 17.5's middle shape: a skill that hits the chosen hero and their neighbours aims on the first tap.
        static bool AimsFirst(ButtonOption option) => option.Skill.Pieces.Any(p => p.Target == "enemy_and_neighbours");

        // The reason for a hero you can't choose, on the side the skill picks from: Taunt first (it wins over the lane
        // rule, as in Targeting.Choosable), then a covered back-row hero. Anything else: no reason.
        string WhyNot(ButtonOption option, Fighter hero)
        {
            if (hero.KnockedOut || option.Choosable.Count == 0 || hero.Side != option.Choosable[0].Side) return null;
            var taunting = option.Choosable.Where(f => f.Effects.Any(e => e.Kind == "taunt")).Select(f => f.Hero.Name).ToList();
            if (taunting.Count > 0)
                return $"{string.Join(" and ", taunting)} {(taunting.Count == 1 ? "has" : "have")} Taunt: pick them.";
            return Targeting.Covered(fight, hero) ? FrontRowFirst : null;
        }

        void Commit(Choice choice)
        {
            Committed = choice;
            Armed = null;
            Aimed = null;
            Reason = null;
            View.ClearChoosing();   // the buttons slide out while what happened plays back
        }

        // Redraws the buttons, the info strip and every hero's glow, dim, outline and hit chip from the rules.
        void ShowChoosing()
        {
            var actor = fight.Acting;
            var options = fight.Options;
            // The Special's turns left and the Ultimate's charge are read from the acting hero at a choice, between two
            // played-back batches, where they equal what Playback counted (P2a-05's 60-fight test): not mid-playback.
            View.ShowButtons(options, Armed, actor.Cooldown, actor.Charge);
            var option = Armed.HasValue ? options[(int)Armed.Value] : null;
            View.ShowInfo(Reason ?? (option == null ? "" : BattleView.RailHintOf(option.Skill)), Reason == null ? option?.Skill.Name : null);

            var touched = option == null ? new List<Fighter>()
                        : !option.NeedsChoice ? SkillResolver.WillTouch(fight, actor, option.Button, null).ToList()
                        : Aimed != null ? SkillResolver.WillTouch(fight, actor, option.Button, Aimed).ToList()
                        : new List<Fighter>();
            // Dimming is on the side the skill picks from only; skills that need no choice never dim (17.5).
            Side? pickSide = option != null && option.NeedsChoice && option.Choosable.Count > 0 ? option.Choosable[0].Side : (Side?)null;
            var cantMiss = option != null && option.Skill.Pieces.Any(p => p.CantMiss);
            foreach (var pair in View.Figures)
            {
                var hero = pair.Key;
                var glow = option != null && option.Choosable.Contains(hero);
                var aimed = touched.Contains(hero);
                // The hit chip (OWNER 2026-11-17/18): on the heroes you may tap for a one-hero skill, on the outlined ones
                // otherwise; on every enemy the skill can hit, "Hit 100 %" included. None for heals and buffs (Options gives
                // them no miss chance) and none for a "can't miss" skill.
                var chipped = option != null && !cantMiss && (option.NeedsChoice && !AimsFirst(option) ? glow : aimed);
                double? hit = chipped && option.MissChance.TryGetValue(hero, out var miss) ? 100 - miss : (double?)null;
                pair.Value.ShowChoosing(glow, pickSide == hero.Side && !glow, aimed, hit);
            }
            View.OrderPlates();   // plates stay far to near: an aimed hero's plate doesn't come to the front (17.3.1)
            View.PlaceHitChips();
        }
    }
}
