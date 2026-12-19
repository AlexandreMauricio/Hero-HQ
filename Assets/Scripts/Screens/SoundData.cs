using System.Collections.Generic;
using Newtonsoft.Json;

namespace HeroHQ.Screens
{
    /// <summary>
    /// <c>Assets/Data/sound.json</c> (01 Vision S2, S3, S7): how loud each sound is (0–1 of its file), the cut-in's cue times in
    /// seconds from the freeze, and the few other numbers, so sound is tuned without code. A sound's name is its file's name in
    /// <c>Assets/Audio</c> without the _01, _02… of its variations.
    /// </summary>
    public sealed class SoundData
    {
        public const string Tap = "sfx_01_tap", PlaceHero = "sfx_04_place_hero", LightHit = "sfx_09_light_hit_comic",
            HeavyHit = "sfx_10_heavy_hit_comic", Miss = "sfx_12_miss", Heal = "sfx_13_heal", GoodEffect = "sfx_14_good_effect",
            BadEffect = "sfx_15_bad_effect", Knockout = "sfx_16_knockout", UltimateFills = "sfx_17_ultimate_fills_a_rise_ring",
            WindUp = "sfx_18_windup", Slash = "sfx_19_slash", StingFull = "sfx_20_sting_full", StingShort = "sfx_20_sting_short",
            Release = "sfx_21_release";
        public const string TeamMusic = "mus_m1_team_treasure_hunter", BattleMusic = "mus_m2_battle_cynic",
            WinMusic = "mus_m3_win_a1_short_stop", LoseMusic = "mus_m4_lose_f_strings_sigh";   // the endings play once (S8)

        /// <summary>The cut-in's own sounds: never the ones dropped when too many play at once.</summary>
        public static bool IsCutIn(string effect) =>
            effect == WindUp || effect == Slash || effect == StingFull || effect == StingShort || effect == Release;

        [JsonProperty("effects")] public Dictionary<string, double> Effects { get; private set; }
        [JsonProperty("music")] public Dictionary<string, double> Music { get; private set; }
        [JsonProperty("numbers")] public Dictionary<string, double> Numbers { get; private set; }

        public float this[string number] =>
            Numbers.TryGetValue(number, out var n) ? (float)n : throw new KeyNotFoundException($"sound.json has no number '{number}'");

        public static SoundData Load(string json) => JsonConvert.DeserializeObject<SoundData>(json);
    }
}
