using System;
using System.Collections.Generic;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;
using HeroHQ.Screens;
using HeroHQ.Screens.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Button = HeroHQ.Rules.Button;

namespace HeroHQ.Tests
{
    // Card 99: sound (01 Vision Sound and music, S2, S3, S5, S7; 03 Architecture 12). Nothing here listens: each test reads which
    // file was started, when and how loud (EffectsPlayer.Played), on the real files, the real sound.json and the real heroes.
    public class SoundTests
    {
        static readonly string[] Keys = { BattleScreen.CutInSettingKey, BattleScreen.MusicVolumeKey, BattleScreen.EffectsVolumeKey, BattleScreen.LastTeamKey };
        readonly Dictionary<string, string> savedText = new Dictionary<string, string>();
        readonly Dictionary<string, int> savedNumber = new Dictionary<string, int>();

        GameObject root;
        BattleScreen screen;
        Fight fight;
        SoundData data;
        float now;
        readonly List<(float at, string file, float volume)> played = new List<(float, string, float)>();

        static string Json(string name) => AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Data/{name}.json").text;
        static GameData Real() => GameData.Load(Json("heroes"), Json("classes"), Json("traits"), Json("tuning"), Json("teams"), Json("board"));

        [SetUp]
        public void Open()
        {
            savedText.Clear();
            savedNumber.Clear();
            foreach (var key in Keys.Where(PlayerPrefs.HasKey))
            {
                if (key == BattleScreen.LastTeamKey) savedText[key] = PlayerPrefs.GetString(key);
                else savedNumber[key] = PlayerPrefs.GetInt(key);
                PlayerPrefs.DeleteKey(key);
            }
            played.Clear();
            now = 0;
            root = new GameObject("SoundTests");
            screen = root.AddComponent<BattleScreen>();
            screen.sound = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/sound.json");
            screen.sounds = BattleSceneBuilder.Sounds();
            screen.Data = Real();
            screen.BuildView();
            data = SoundData.Load(screen.sound.text);
            screen.SoundEffects.Played = (clip, volume) => played.Add((now, clip.name, volume));
            fight = Fight.Create(screen.Data, screen.Data.Teams["hero_squad"], screen.Data.Teams["glass_crew"], 1);
            screen.View.ShowFight(fight, fight.Data.Board);
        }

        [TearDown]
        public void Close()
        {
            Time.timeScale = 1;
            UnityEngine.Object.DestroyImmediate(root);
            foreach (var key in Keys) PlayerPrefs.DeleteKey(key);
            foreach (var pair in savedText) PlayerPrefs.SetString(pair.Key, pair.Value);
            foreach (var pair in savedNumber) PlayerPrefs.SetInt(pair.Key, pair.Value);
            PlayerPrefs.Save();
        }

        static FightEvent Event(FightEventKind kind, Fighter who, Button? button = null, int amount = 0, bool crit = false, string effect = null)
        {
            var e = new FightEvent(kind, who, effect);
            void Set(string property, object value) => typeof(FightEvent).GetProperty(property).SetValue(e, value);
            Set("Button", button);
            Set("Amount", amount);
            Set("Crit", crit);
            return e;
        }

        // The sound only: what BattleScreen.Show hands on.
        void Shown(params FightEvent[] events)
        {
            foreach (var e in events) screen.FightSounds.Shown(e, cutIn: false);
        }

        /// <summary>The volume shift only takes away, up to a tenth.</summary>
        static void AssertVolume(float expected, float volume, string what)
        {
            Assert.LessOrEqual(volume, expected + 0.001f, what);
            Assert.GreaterOrEqual(volume, expected * 0.9f - 0.001f, what);
        }

        void AssertPlayed(params string[] names)
        {
            CollectionAssert.AreEqual(names, played.Select(p => data.Effects.Keys.Single(n => screen.SoundEffects.FilesOf(n).Any(f => f.name == p.file))));
            played.Clear();
        }

        // Runs the sound clock (and the cut-in's, if any) at 60 frames a second.
        void Run(float seconds, CutIn cutIn = null)
        {
            for (var end = now + seconds; now < end - 1e-4f;)
            {
                now += 1 / 60f;
                if (cutIn != null && !cutIn.Finished) cutIn.Clock.Advance(1 / 60f);
                screen.StepSound(1 / 60f);
            }
        }

        // ---- the files ------------------------------------------------------------------------------------------------

        [Test]
        public void EveryFile_BelongsToOneSound_AndEverySoundHasItsFiles()
        {
            Assert.AreEqual(31, screen.sounds.Length, "27 effects, 2 loops (S7) and 2 endings (S8)");
            var counts = data.Effects.Keys.ToDictionary(n => n, n => screen.SoundEffects.FilesOf(n).Count);
            Assert.AreEqual(27, counts.Values.Sum(), "each effect file once");
            Assert.AreEqual(4, counts[SoundData.LightHit]);
            Assert.AreEqual(3, counts[SoundData.HeavyHit]);
            foreach (var name in new[] { SoundData.PlaceHero, SoundData.Miss, SoundData.Heal, SoundData.GoodEffect, SoundData.BadEffect, SoundData.Knockout, SoundData.Release })
                Assert.AreEqual(2, counts[name], name);
            foreach (var name in new[] { SoundData.Tap, SoundData.UltimateFills, SoundData.WindUp, SoundData.Slash, SoundData.StingFull, SoundData.StingShort })
                Assert.AreEqual(1, counts[name], name);
            CollectionAssert.AreEquivalent(new[] { SoundData.TeamMusic, SoundData.BattleMusic, SoundData.WinMusic, SoundData.LoseMusic }, data.Music.Keys);
            foreach (var name in data.Music.Keys) Assert.AreEqual(1, screen.sounds.Count(c => c.name == name), name);
        }

        [Test]
        public void Effects_AreReadyAtOnce_AndTheMusicStaysPacked()
        {
            foreach (var clip in screen.sounds)
            {
                var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
                var music = clip.name.StartsWith("mus_");
                var settings = importer.defaultSampleSettings;
                Assert.AreEqual(music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad, settings.loadType, clip.name);
                Assert.AreEqual(AudioCompressionFormat.Vorbis, settings.compressionFormat, clip.name);
                Assert.IsTrue(settings.preloadAudioData, clip.name);
                Assert.IsFalse(importer.forceToMono, clip.name);
            }
        }

        [Test]
        public void TheGameMixesAt48000_AsTheFilesAre()   // OWNER 2026-12-19; left to itself Unity took 24,000 on Android, which dulls the high sounds
        {
            StringAssert.Contains("m_SampleRate: 48000", System.IO.File.ReadAllText("ProjectSettings/AudioManager.asset"));
            foreach (var clip in screen.sounds) Assert.AreEqual(48000, clip.frequency, clip.name);
        }

        [Test]
        public void TheSourcesAndLicences_AreBesideTheSounds()
        {
            var credits = System.IO.File.ReadAllText(BattleSceneBuilder.AudioFolder + "/CREDITS.md");
            StringAssert.Contains("Battle Theme A", credits);
            foreach (var name in data.Music.Keys) StringAssert.Contains(name, credits);
        }

        // ---- one sound ------------------------------------------------------------------------------------------------

        [Test]
        public void NeverTheSameFileTwiceInARow_EachPlayShiftedAtMostFivePercent_AndNeverLouder()
        {
            var pitches = new HashSet<float>();
            for (var i = 0; i < 60; i++)
            {
                screen.SoundEffects.Play(SoundData.Miss);
                pitches.Add(screen.GetComponentsInChildren<AudioSource>()[0].pitch);
                screen.SoundEffects.StopAll();
            }
            for (var i = 1; i < played.Count; i++) Assert.AreNotEqual(played[i - 1].file, played[i].file);
            foreach (var p in played) AssertVolume(1, p.volume, p.file);
            Assert.That(pitches, Is.All.InRange(0.95f, 1.05f));
            Assert.Greater(pitches.Count, 30, "shifted each time");
        }

        [Test]
        public void AtMostEightAtOnce_TheOrdinaryOneNearestItsEndMakesRoom_NeverACutInSound()
        {
            var fx = screen.SoundEffects;
            fx.Play(SoundData.WindUp);
            fx.Play(SoundData.StingFull);
            for (var i = 0; i < 20; i++) fx.Play(SoundData.LightHit);
            Assert.AreEqual(8, fx.Count);
            Assert.IsTrue(fx.Sounding(SoundData.WindUp) && fx.Sounding(SoundData.StingFull));
            fx.Play(SoundData.Release);
            Assert.AreEqual(8, fx.Count);
            Assert.IsTrue(fx.Sounding(SoundData.Release), "a cut-in sound always gets in");
        }

        // ---- a moment, its sound (S2) ------------------------------------------------------------------------------------

        [Test]
        public void EachMoment_PlaysItsSound_AndBookkeepingIsSilent()
        {
            var (me, foe) = (fight.Players[0], fight.Enemies[0]);
            Shown(Event(FightEventKind.TurnStarted, me), Event(FightEventKind.SkillUsed, me, Button.Basic), Event(FightEventKind.Damaged, foe, amount: 5));
            AssertPlayed(SoundData.LightHit);
            Shown(Event(FightEventKind.Damaged, foe, amount: 5, crit: true));
            AssertPlayed(SoundData.HeavyHit);   // until a crit has its own
            Shown(Event(FightEventKind.SkillUsed, me, Button.Special), Event(FightEventKind.Damaged, foe, amount: 5), Event(FightEventKind.KnockedOut, foe));
            AssertPlayed(SoundData.HeavyHit, SoundData.Knockout);
            Shown(Event(FightEventKind.CounterAttack, foe), Event(FightEventKind.Damaged, me, amount: 5));
            AssertPlayed(SoundData.LightHit);   // a counter is a Basic
            Shown(Event(FightEventKind.Missed, foe));
            AssertPlayed(SoundData.Miss);
            Shown(Event(FightEventKind.Healed, me, amount: 0), Event(FightEventKind.Healed, me, amount: 40));
            AssertPlayed(SoundData.Heal);
            Shown(Event(FightEventKind.EffectApplied, me, effect: "barrier"), Event(FightEventKind.EffectApplied, me, effect: "offense_up"),
                  Event(FightEventKind.EffectApplied, foe, effect: "stun"));
            AssertPlayed(SoundData.GoodEffect, SoundData.GoodEffect, SoundData.BadEffect);
            foreach (var kind in new[] { FightEventKind.ChargeChanged, FightEventKind.MeterChanged, FightEventKind.EffectExpired, FightEventKind.EffectBlocked,
                                         FightEventKind.EffectUsedUp, FightEventKind.TurnSkipped, FightEventKind.EffectCleared, FightEventKind.FightWon })
                Shown(Event(kind, me, effect: "stun"));
            AssertPlayed();
        }

        [Test]
        public void OneSkillOnSeveralHeroes_OnlyTheFirstIsFull_AndTheNextSkillStartsAgain()
        {
            var e = fight.Enemies;
            Shown(Event(FightEventKind.SkillUsed, fight.Players[0], Button.Special), Event(FightEventKind.Damaged, e[0], amount: 5),
                  Event(FightEventKind.Damaged, e[1], amount: 5), Event(FightEventKind.Damaged, e[0], amount: 5),
                  Event(FightEventKind.SkillUsed, fight.Players[1], Button.Special), Event(FightEventKind.Damaged, e[1], amount: 5));
            var expected = new[] { 1, data["other_target"], 1, 1 };
            for (var i = 0; i < 4; i++) AssertVolume(expected[i], played[i].volume, $"hit {i + 1}");
        }

        [Test]
        public void HitsWhileTheReleaseBooms_PlayAt45Percent_AnotherTargetAt20_ThenFullAgain()
        {
            var e = fight.Enemies;
            Shown(Event(FightEventKind.SkillUsed, fight.Players[0], Button.Ultimate));   // cut-ins off: the release alone
            AssertPlayed(SoundData.Release);
            Shown(Event(FightEventKind.Damaged, e[0], amount: 5), Event(FightEventKind.Damaged, e[1], amount: 5));
            AssertVolume(0.45f, played[0].volume, "first target");
            AssertVolume(0.2f, played[1].volume, "second target");
            Run(1.4f);   // the boom is 1.2 s
            Shown(Event(FightEventKind.Damaged, e[0], amount: 5));
            AssertVolume(1, played[2].volume, "the boom is over");
        }

        // ---- the Ultimate, in order (S7's cue times) ---------------------------------------------------------------------------

        CutIn StartCutIn(CutInSetting setting, bool seen)
        {
            var hero = fight.Players[0];
            var key = BattleScreen.SeenKeyPrefix + hero.Hero.Id;
            var before = PlayerPrefs.GetInt(key, 0);
            try
            {
                PlayerPrefs.SetInt(key, seen ? 1 : 0);
                screen.CutInSetting = setting;
                screen.Show(fight, new Playback(fight), Event(FightEventKind.SkillUsed, hero, Button.Ultimate), out var cutIn);
                return cutIn;
            }
            finally { PlayerPrefs.SetInt(key, before); }
        }

        void AssertTimes(params (float at, string name)[] expected)
        {
            var times = played.Select(p => p.at).ToArray();
            AssertPlayed(expected.Select(e => e.name).ToArray());
            for (var i = 0; i < expected.Length; i++)
                Assert.That(times[i], Is.InRange(expected[i].at - 0.001f, expected[i].at + 0.018f), expected[i].name + ": within a frame of its cue");
        }

        [Test]
        public void TheFullCutIn_PlaysSlashStingRelease_OnTheirCues()
        {
            Run(2.5f, StartCutIn(CutInSetting.AlwaysFull, seen: false));
            AssertTimes((0.15f, SoundData.Slash), (0.65f, SoundData.StingFull), (2.12f, SoundData.Release));
        }

        [Test]
        public void TheShortCutIn_PlaysItsOwnTimesAndTheShortSting()
        {
            Run(0.8f, StartCutIn(CutInSetting.FirstTimeFullThenShort, seen: true));
            AssertTimes((0, SoundData.Slash), (0.15f, SoundData.StingShort), (0.62f, SoundData.Release));
        }

        [Test]
        public void CutInsOff_TheReleaseAlone_AtTheFlash()
        {
            screen.FightSounds.WindUp(CutInVersion.Off);
            Assert.IsNull(StartCutIn(CutInSetting.Off, seen: false));
            AssertTimes((0, SoundData.Release));
            screen.FightSounds.WindUp(CutInVersion.Short);
            AssertPlayed(SoundData.WindUp);
        }

        [Test]
        public void ASkip_FadesTheSting_AndGoesStraightToTheRelease_Once()
        {
            var cutIn = StartCutIn(CutInSetting.AlwaysFull, seen: false);
            Run(1, cutIn);
            played.Clear();
            cutIn.Tap();
            Run(0.12f, cutIn);
            AssertTimes((1, SoundData.Release));
            Assert.IsFalse(screen.SoundEffects.Sounding(SoundData.StingFull), "faded out in 0.1 s");
            Run(2, cutIn);
            AssertPlayed();

            played.Clear();   // skipped before the sting: neither it nor the slash comes late
            cutIn = StartCutIn(CutInSetting.AlwaysFull, seen: false);
            cutIn.Tap();
            Run(2.5f, cutIn);
            AssertPlayed(SoundData.Release);

            cutIn = StartCutIn(CutInSetting.AlwaysFull, seen: false);   // a tap after the release plays it no second time
            Run(2.15f, cutIn);
            cutIn.Tap();
            Run(0.5f, cutIn);
            AssertPlayed(SoundData.Slash, SoundData.StingFull, SoundData.Release);
        }

        // ---- the charge sound (UI Kit 93.5) --------------------------------------------------------------------------------------

        [Test]
        public void TheChargeSound_StartsWithTheGoldFill_OncePerFill()
        {
            fight.AdvanceToChoice();
            while (fight.Acting.Side != Side.Player) { fight.Act(EnemyAI.Choose(fight)); fight.AdvanceToChoice(); }
            fight.Acting.Charge = 100;
            screen.View.ShowActing(fight.Acting);
            screen.BeginYourTurn(fight);
            var burst = screen.View.Buttons[2].Burst;
            Assert.IsTrue(burst.Playing, "set-up: the first time this hero's rail shows 100");
            burst.Advance(BattleView.RailSlideSeconds - 0.02f);
            AssertPlayed();                                   // the rail is still sliding in
            burst.Advance(0.03f);
            AssertPlayed(SoundData.UltimateFills);            // the fill starts
            burst.Advance(1);
            Assert.IsFalse(burst.Playing);
            screen.TapButton(Button.Ultimate);
            screen.TapButton(Button.Ultimate);
            AssertPlayed(SoundData.Tap, SoundData.Tap);       // armed, taken back: no second fill
        }

        // ---- taps -------------------------------------------------------------------------------------------------------------------

        [Test]
        public void TeamSelect_AHeroLanding_HasItsStamp_OtherTapsClick_AndNothingHappeningIsSilent()
        {
            screen.ShowTeamSelect();
            var view = screen.TeamSelect;
            view.TapRoster("kal");
            AssertPlayed(SoundData.Tap);
            view.TapSlot("F2");
            AssertPlayed(SoundData.PlaceHero);
            view.TapSlot("F2");                 // picked up
            AssertPlayed(SoundData.Tap);
            view.TapSlot("F4");                 // moved
            AssertPlayed(SoundData.PlaceHero);
            view.Drop("strix", "B1");
            AssertPlayed(SoundData.PlaceHero);
            view.Drop("ibis", null);            // let go over nothing
            view.TapSlot("B5");                 // an empty square, nothing in hand
            view.TapStart();                    // two of five
            AssertPlayed();
            view.TapRemove("B1");
            AssertPlayed(SoundData.Tap);
            foreach (var (hero, square) in new[] { ("strix", "B1"), ("ibis", "B3"), ("hori", "B5"), ("thordis", "F2") }) view.Drop(hero, square);
            played.Clear();
            view.TapStart();
            AssertPlayed(SoundData.Tap);
        }

        // ---- music (S3) ------------------------------------------------------------------------------------------------------------------

        [Test]
        public void Music_TeamSelect_ThenTheBattle_AfterAFadeOf0_3Seconds_AndSilenceAfterTheResult()
        {
            var music = screen.Music;
            Run(0.1f);
            Assert.IsNull(music.Playing);
            screen.ShowTeamSelect();
            Run(0.02f);
            Assert.AreEqual(SoundData.TeamMusic, music.Playing);
            Assert.AreEqual(0.7f, music.Level, 0.001f, "first run: 70");
            music.Play(SoundData.BattleMusic, data["music_change_fade"]);   // what Start does
            Run(0.15f);
            Assert.AreEqual(SoundData.TeamMusic, music.Playing);
            Assert.AreEqual(0.35f, music.Level, 0.04f, "half-way down");
            Run(0.2f);
            Assert.AreEqual(SoundData.BattleMusic, music.Playing);
            Assert.AreEqual(0.7f, music.Level, 0.001f);
            music.Play(SoundData.BattleMusic, 0.3f);
            Run(1);
            Assert.AreEqual(0.7f, music.Level, 0.001f, "the same loop plays on");
            music.Play(null, data["music_end_fade"]);
            Run(0.5f);
            Assert.Greater(music.Level, 0, "fading");
            Run(0.6f);
            Assert.IsNull(music.Playing);
            Assert.AreEqual(0, music.Level);
            Assert.IsTrue(screen.GetComponentsInChildren<AudioSource>().Single(s => s.clip != null && s.clip.name == SoundData.BattleMusic).loop);
        }

        // S8: the ending plays once, from the moment of the result, while the battle loop fades for 1 s.
        [TestCase(Outcome.Won, SoundData.WinMusic)]
        [TestCase(Outcome.Lost, SoundData.LoseMusic)]
        public void Music_TheResult_PlaysItsEndingOnce_OverTheBattlesFade_ThenSilence(Outcome outcome, string ending)
        {
            InTheBattle(outcome);
            var music = screen.Music;
            screen.ShowResult();
            Assert.AreEqual(ending, music.Ending, "at once");
            Assert.AreEqual(0.7f, music.EndingLevel, 0.001f, "the Music slider's");
            Run(0.5f);
            Assert.AreEqual(SoundData.BattleMusic, music.Playing);
            Assert.AreEqual(0.35f, music.Level, 0.03f, "the battle is half-way down");
            Assert.AreEqual(0.7f, music.EndingLevel, 0.001f, "the ending is not");
            Run(0.6f);
            Assert.IsNull(music.Playing);
            Assert.AreEqual(ending, music.Ending);

            screen.OpenSettings();
            Panel.Music.Press(0, At(20));
            Run(0.02f);
            Assert.AreEqual(0.2f, music.EndingLevel, 0.001f, "heard while you drag");
            Panel.Music.Lift(0);
            screen.Resume();
            music.Silent = true;   // another app plays
            Assert.IsTrue(screen.GetComponentsInChildren<AudioSource>().Where(s => s.clip != null && s.clip.name.StartsWith("mus_")).All(s => s.mute));

            Run(screen.sounds.Single(c => c.name == ending).length);
            Assert.IsNull(music.Ending, "once");
            Assert.IsFalse(screen.GetComponentsInChildren<AudioSource>().Single(s => s.clip != null && s.clip.name == ending).loop);
            Assert.IsNull(music.Playing, "then silence");
        }

        [TestCase(Outcome.Won)]
        [TestCase(Outcome.Lost)]
        public void Music_PlayAgain_FadesTheEndingIn0_3Seconds_ThenTeamSelect(Outcome outcome)
        {
            InTheBattle(outcome);
            var music = screen.Music;
            screen.ShowResult();
            Run(1.5f);
            screen.PlayAgain();
            screen.ShowTeamSelect();   // what the loop does after Play again
            Run(0.15f);
            Assert.AreEqual(0.35f, music.EndingLevel, 0.04f, "half-way down");
            Assert.IsNull(music.Playing, "no two tunes at once");
            Run(0.2f);
            Assert.IsNull(music.Ending);
            Assert.AreEqual(SoundData.TeamMusic, music.Playing);
            Assert.AreEqual(0.7f, music.Level, 0.001f);
        }

        void InTheBattle(Outcome outcome)
        {
            typeof(Fight).GetProperty("Outcome").SetValue(fight, outcome);
            typeof(BattleScreen).GetField("fight", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(screen, fight);
            screen.Music.Play(SoundData.BattleMusic, data["music_change_fade"]);
            Run(0.02f);
            Assert.AreEqual(SoundData.BattleMusic, screen.Music.Playing);
        }

        [Test]
        public void Music_Ducks12Decibels_In0_1Seconds_AndIsBackIn0_5()
        {
            screen.ShowTeamSelect();
            Run(0.1f);
            screen.Music.Ducked = true;
            screen.Music.Step(0.1f);
            Assert.AreEqual(0.7f * Mathf.Pow(10, -12 / 20f), screen.Music.Level, 0.001f);
            screen.Music.Ducked = false;
            screen.Music.Step(0.25f);
            Assert.AreEqual(0.7f * Mathf.Pow(10, -6 / 20f), screen.Music.Level, 0.001f);
            screen.Music.Step(0.25f);
            Assert.AreEqual(0.7f, screen.Music.Level, 0.001f);
            Assert.AreEqual(SoundData.TeamMusic, screen.Music.Playing, "it played on underneath");
        }

        // ---- the pause ---------------------------------------------------------------------------------------------------------------------

        [Test]
        public void ThePanel_HoldsTheFightsSounds_ThePanelsOwnStillPlay_AndResumeCarriesOn()
        {
            screen.SoundEffects.Play(SoundData.StingFull);
            Run(0.5f);
            played.Clear();
            screen.OpenSettings();
            AssertPlayed(SoundData.Tap);
            Run(5);
            Assert.IsTrue(screen.SoundEffects.Sounding(SoundData.StingFull), "waiting, not over");
            screen.Resume();
            AssertPlayed(SoundData.Tap);
            Run(0.5f);
            Assert.IsTrue(screen.SoundEffects.Sounding(SoundData.StingFull), "0.2 s of it left");
            Run(0.4f);
            Assert.IsFalse(screen.SoundEffects.Sounding(SoundData.StingFull));
        }

        // ---- the gear panel's sliders (UI Kit, Settings panel with sound) ---------------------------------------------------------------

        SettingsPanel Panel => screen.View.Settings;
        static float At(float value) => Mathf.Lerp(VolumeSlider.ThumbFrom, VolumeSlider.ThumbTo, value / 100);

        [Test]
        public void FirstRun_70And100_AndAnotherRunRemembersWhatYouLeft()
        {
            screen.OpenSettings();
            Assert.AreEqual("70", Panel.Music.Number.text);
            Assert.AreEqual("100", Panel.Effects.Number.text);
            Panel.Music.Press(0, At(35));
            Panel.Music.Lift(0);
            Panel.Effects.Press(0, At(0));
            Panel.Effects.Lift(0);
            Assert.AreEqual("OFF", Panel.Effects.Number.text);
            Assert.IsFalse(Panel.Effects.Fill.gameObject.activeSelf, "no fill at 0");
            UnityEngine.Object.DestroyImmediate(root);

            root = new GameObject("SoundTests");
            screen = root.AddComponent<BattleScreen>();
            screen.sound = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/sound.json");
            screen.sounds = BattleSceneBuilder.Sounds();
            screen.BuildView();
            Assert.AreEqual(0.35f, screen.Music.Volume, 0.001f);
            Assert.AreEqual(0, screen.SoundEffects.Volume);
            screen.OpenSettings();
            Assert.AreEqual((35, 0), (Panel.Music.Value, Panel.Effects.Value));
        }

        [Test]
        public void ATouch_MovesTheThumbThere_PastEitherEndIsTheEnd_AndOnlyThatFingerCounts()
        {
            screen.OpenSettings();
            var music = Panel.Music;
            music.Press(1, 0);
            Assert.AreEqual(0, music.Value);
            Assert.IsTrue(music.Dragging);
            Assert.AreEqual(SettingsPanel.InkGold, music.Number.color, "held: gold");
            music.Press(2, At(80));
            music.Move(2, At(80));
            music.Lift(2);
            Assert.AreEqual(0, music.Value, "a second finger does nothing");
            Assert.IsTrue(music.Dragging);
            music.Move(1, 5000);
            Assert.AreEqual(100, music.Value);
            music.Move(1, At(42));
            music.Lift(1);
            Assert.AreEqual(42, music.Value);
            Assert.IsFalse(music.Dragging);
            Assert.AreEqual(BattleView.InkBone, music.Number.color);
            music.Move(1, At(90));
            Assert.AreEqual(42, music.Value, "lifted");
        }

        [Test]
        public void Music_IsHeardWhileYouDrag_AndThePanelLiftsTheDucking()
        {
            screen.ShowTeamSelect();
            Run(0.1f);
            screen.OpenSettings();
            Panel.Music.Press(0, At(20));
            Run(0.02f);
            Assert.AreEqual(0.2f, screen.Music.Level, 0.001f);
            Assert.AreEqual(70, PlayerPrefs.GetInt(BattleScreen.MusicVolumeKey, 70), "not kept until the finger lifts");
            Panel.Music.Move(0, At(0));
            Run(0.02f);
            Assert.AreEqual(0, screen.Music.Level, "0 is silence");
            Assert.AreEqual(SoundData.TeamMusic, screen.Music.Playing);
        }

        [Test]
        public void Effects_PlaysALightHit_EachTenPassed_AndOneOnLettingGo_AtTheNewLevel()
        {
            screen.OpenSettings();
            played.Clear();
            var effects = Panel.Effects;
            effects.Press(0, At(95));
            AssertPlayed();
            effects.Move(0, At(88));
            AssertVolume(0.88f, played[0].volume, "at the new level");
            effects.Move(0, At(83));
            effects.Move(0, At(79));
            AssertPlayed(SoundData.LightHit, SoundData.LightHit);
            effects.Move(0, At(0));
            played.Clear();
            effects.Lift(0);
            Assert.AreEqual(0, played.Single().volume, "at 0 nothing is heard");
        }

        [Test]
        public void ClosingThePanel_WithAFingerDown_KeepsTheValue()
        {
            screen.OpenSettings();
            Panel.Music.Press(0, At(55));
            Panel.Music.OnPanelClosed();
            Assert.AreEqual(55, PlayerPrefs.GetInt(BattleScreen.MusicVolumeKey));
            Assert.IsFalse(Panel.Music.Dragging);
        }

        // Every word in its box, every touch box big enough, nothing outside the panel, the panel inside the screen: both panels and the result's.
        [Test]
        public void EverythingFits_OnBothPanels_AndOverTheResult()
        {
            UnityEngine.Object.DestroyImmediate(root);
            root = new GameObject("SoundTests");
            screen = root.AddComponent<BattleScreen>();
            screen.letteringFont = BattleSceneBuilder.LetteringFont();
            screen.labelFont = BattleSceneBuilder.LabelFont();
            screen.sentenceFont = BattleSceneBuilder.SentenceFont();
            screen.uiArt = BattleSceneBuilder.UiArt();
            try
            {
                screen.BuildView();
                foreach (var (team, height) in new[] { (false, 970f), (true, 910f) })   // in a fight; on team select and over the result (17.16)
                {
                    Panel.Show(CutInSetting.AlwaysFull, 100, 0, team);
                    var box = Panel.Box;
                    Assert.AreEqual(new Vector2(1140, height), box.sizeDelta);
                    Assert.LessOrEqual(height, 1080 - 2 * 24, "inside the safe height");
                    Assert.AreEqual(!team, Panel.PausedNote.gameObject.activeSelf);

                    (float top, float bottom, float left, float right) Edges(RectTransform r)
                    {
                        var c = new Vector3[4];
                        r.GetWorldCorners(c);
                        var (a, b) = (box.InverseTransformPoint(c[0]), box.InverseTransformPoint(c[2]));
                        return (height / 2 - b.y, height / 2 - a.y, a.x + 570, b.x + 570);
                    }
                    void Is(float expected, float was, string what) => Assert.AreEqual(expected, was, 0.5f, what);
                    Is(354, Edges((RectTransform)Panel.Music.transform).top, "MUSIC row");
                    Is(474, Edges((RectTransform)Panel.Effects.transform).top, "EFFECTS row");
                    Is(team ? 622 : 682, Edges((RectTransform)(team ? Panel.WideClose : Panel.QuitButton).transform).top, "the buttons");
                    Is(team ? 831 : 891, (Edges(Panel.Credits.rectTransform).top + Edges(Panel.Credits.rectTransform).bottom) / 2, "the credits' middle");
                    Is(team ? 1140 - 44 : 570 + 257, Edges((RectTransform)(team ? Panel.WideClose : Panel.QuitButton).transform).right, "CLOSE from margin to margin, QUIT FIGHT in the middle");
                    Is(team ? 68 : 72, (Edges((RectTransform)Panel.CloseButton.transform).top + Edges((RectTransform)Panel.CloseButton.transform).bottom) / 2, "the cross");
                    foreach (var slider in new[] { Panel.Music, Panel.Effects })
                    {
                        var touch = Edges(slider.Touch);
                        Is(238, touch.left, "touch");
                        Is(1028, touch.right, "touch");
                        Is(120, touch.bottom - touch.top, "touch");
                        Is(slider.Value == 100 ? 964 + 50 : 302 + 50, Edges(slider.Thumb.rectTransform).right, "the thumb's picture, its air included");
                        Assert.AreEqual((slider.Value == 100 ? 964 - 258 : 302 - 258) / 750f, slider.Fill.fillAmount, 0.001f, "the fill ends at the thumb's middle");
                        Assert.LessOrEqual(slider.Number.preferredWidth, 1094 - 1008, slider.Number.text + " clear of the trough");
                        Assert.LessOrEqual(slider.Label.preferredWidth, 202, slider.Label.text);
                    }
                    if (!team)
                    {
                        Assert.LessOrEqual(Panel.PausedNote.preferredWidth, 1140 - 2 * 230, "the paused line");
                        Assert.LessOrEqual(Panel.QuitText.preferredWidth, 514 - 60, "QUIT FIGHT");
                    }
                    foreach (var choice in Panel.CutInTexts)
                    {
                        Assert.LessOrEqual(choice.preferredWidth, 334 - 32, choice.text);
                        Assert.LessOrEqual(choice.preferredHeight, 142 - 16, choice.text);
                    }
                    Assert.LessOrEqual(Panel.Title.preferredWidth, 540, "SETTINGS");
                    Assert.LessOrEqual(Panel.Credits.preferredWidth, 1140 - 2 * 44, "credits");
                    Assert.LessOrEqual(Panel.Credits.preferredHeight, 80, "credits: two lines");
                    StringAssert.Contains("Battle Theme A by Alex Smith", Panel.Credits.text);
                    foreach (var graphic in box.GetComponentsInChildren<UnityEngine.UI.Graphic>())
                    {
                        var e = Edges(graphic.rectTransform);
                        Assert.IsTrue(e.top >= -14.5f && e.left >= -14.5f && e.right <= 1154.5f && e.bottom <= height + 16.5f, graphic.name + " leaves the panel");
                    }
                }
            }
            finally
            {
                BattleView.SetUiArt(null);
            }
        }

        // ---- the built scene ---------------------------------------------------------------------------------------------------------------

        [Test]
        public void TheBattleScene_CarriesTheSounds_AndOnePairOfEars()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(BattleSceneBuilder.ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                Assert.AreEqual(1, roots.SelectMany(r => r.GetComponentsInChildren<AudioListener>()).Count());
                var s = roots.SelectMany(r => r.GetComponentsInChildren<BattleScreen>()).Single();
                Assert.AreEqual(31, s.sounds.Count(c => c != null), "run tools/make-scene.sh");
                Assert.IsNotNull(s.sound);
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
