using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace HeroHQ.Rules.Data
{
    // Plain classes that mirror the game's JSON files (03 Architecture 3.2, 4.1).
    // Read-only once loaded: every property has a private setter, which Newtonsoft fills in.
    //
    // Words left out of the data read as null (numbers are nullable on purpose): that is how the loader
    // (GameData, P1-02) can tell "Armor left out by mistake" from "Armor is 0". The flags default to false.
    // Words are kept as the text in the file (ids, "damage", "fight_start"…): GameData checks them against the
    // lists in 03 Architecture 3.4, so the code never names a hero, class or trait.

    /// <summary>One hero (heroes.json).</summary>
    public class HeroDef
    {
        [JsonProperty("id")] public string Id { get; private set; }
        [JsonProperty("name")] public string Name { get; private set; }
        /// <summary>What the name tag and the turn line say when the name is too long for the tag (P2b-02): left out in the data for most heroes.</summary>
        [JsonProperty("short_name")] public string ShortNameText { get; private set; }
        /// <summary>The longest a name tag may be (02 GDD 17.3.1: "Doc Nefer" fits).</summary>
        public const int MaxTagLength = 9;
        /// <summary>The name for the name tag and the turn line: <c>short_name</c> if the data has one, else <see cref="Name"/>.</summary>
        [JsonIgnore] public string ShortName => string.IsNullOrWhiteSpace(ShortNameText) ? Name : ShortNameText;
        /// <summary>How tall the hero is in cm; 180 (the eight's average) when left out. Only the battle figure uses it (02 GDD 17.17).</summary>
        [JsonProperty("height_cm")] public double HeightCm { get; private set; } = 180;
        /// <summary>Id of a class in classes.json.</summary>
        [JsonProperty("class")] public string Class { get; private set; }
        /// <summary>Ids of traits in traits.json (one side, one pantheon, one origin).</summary>
        [JsonProperty("traits")] public IReadOnlyList<string> Traits { get; private set; }
        /// <summary>Stat name → value, for the twelve attributes. A stat left out is not in the list.</summary>
        [JsonIgnore] public IReadOnlyDictionary<string, double> Stats { get; private set; }
        // The file fills a plain Dictionary: the phone build's JSON reader can't fill an IReadOnlyDictionary (P3-01, JsonOnPhoneTests).
        [JsonProperty("stats")] Dictionary<string, double> StatsInFile { set => Stats = value; }
        [JsonProperty("basic")] public SkillDef Basic { get; private set; }
        [JsonProperty("special")] public SkillDef Special { get; private set; }
        [JsonProperty("ultimate")] public SkillDef Ultimate { get; private set; }
        [JsonProperty("leader")] public BonusSkillDef Leader { get; private set; }
        /// <summary>A shorter wording of the leader skill for team select's two-line leader panel (02 GDD 8, OWNER 2026-12-04):
        /// left out for most heroes, whose generated sentence fits. Words only; the rules come from <see cref="Leader"/>.</summary>
        [JsonProperty("leader_short")] public string LeaderShort { get; private set; }
        [JsonProperty("passive")] public BonusSkillDef Passive { get; private set; }
        [JsonProperty("cutin")] public CutinDef Cutin { get; private set; }
    }

    /// <summary>A button: a name and a list of pieces done in order (02 GDD 7).</summary>
    public class SkillDef
    {
        [JsonProperty("name")] public string Name { get; private set; }
        /// <summary>The hero's own turns before the Special can be used again; null on Basic and Ultimate.</summary>
        [JsonProperty("cooldown")] public int? Cooldown { get; private set; }
        [JsonProperty("pieces")] public IReadOnlyList<PieceDef> Pieces { get; private set; }
        /// <summary>Shorter words for the battle rail's hint when the first clause is too long (B18, OWNER 2026-12-09). Null = the first clause.</summary>
        [JsonProperty("rail_hint")] public string RailHint { get; private set; }
    }

    /// <summary>One piece of a skill or trigger (02 GDD 7.1). Which settings it needs depends on <see cref="Do"/>.</summary>
    public class PieceDef
    {
        /// <summary>damage, heal, effect, clear or meter.</summary>
        [JsonProperty("do")] public string Do { get; private set; }
        /// <summary>One of the eight targets of 02 GDD 7.2.</summary>
        [JsonProperty("target")] public string Target { get; private set; }
        /// <summary>Damage: % of the hero's Damage stat.</summary>
        [JsonProperty("power")] public double? Power { get; private set; }
        /// <summary>Damage: number of hits.</summary>
        [JsonProperty("hits")] public int? Hits { get; private set; }
        /// <summary>Heal: % of max Health. Meter: % of a full bar, negative drains. Barrier effect: its size, % of the holder's max Health.</summary>
        [JsonProperty("percent")] public double? Percent { get; private set; }
        /// <summary>Effect: which effect.</summary>
        [JsonProperty("effect")] public string Effect { get; private set; }
        /// <summary>Effect: how many turns.</summary>
        [JsonProperty("turns")] public int? Turns { get; private set; }
        /// <summary>Clear: how many bad effects.</summary>
        [JsonProperty("count")] public int? Count { get; private set; }
        [JsonProperty("cant_miss")] public bool CantMiss { get; private set; }
        [JsonProperty("always_crits")] public bool AlwaysCrits { get; private set; }
        [JsonProperty("reaches_back_row")] public bool ReachesBackRow { get; private set; }
        /// <summary>
        /// Effect pieces only: while the effect this piece puts on lasts, Health its holder loses to enemy damage charges their
        /// ultimate this many times as much (Halvard's Shield Wall, 02 GDD 4 and 10.4 *Kits grill* round 3 Q4; P3-02). Null = once.
        /// </summary>
        [JsonProperty("hurt_charge")] public double? HurtCharge { get; private set; }
        /// <summary>At most one condition; null = always.</summary>
        [JsonProperty("if")] public ConditionDef If { get; private set; }
    }

    /// <summary>One of the six conditions of 02 GDD 7.3, on a piece or a bonus.</summary>
    public class ConditionDef
    {
        /// <summary>allies_with, per_ally_with, target_has_effect, target_has, target_not_acted or first_attack.</summary>
        [JsonProperty("test")] public string Test { get; private set; }
        /// <summary>allies_with: how many allies are needed.</summary>
        [JsonProperty("count")] public int? Count { get; private set; }
        [JsonProperty("trait")] public string Trait { get; private set; }
        [JsonProperty("class")] public string Class { get; private set; }
        [JsonProperty("effect")] public string Effect { get; private set; }
    }

    /// <summary>Which heroes a bonus or trigger is for: a trait, a class, or (both null) everyone.</summary>
    public class WhoDef
    {
        [JsonProperty("trait")] public string Trait { get; private set; }
        [JsonProperty("class")] public string Class { get; private set; }
    }

    /// <summary>A % on one stat (02 GDD 8). <see cref="Stat"/> may also be "healing".</summary>
    public class BonusDef
    {
        [JsonProperty("stat")] public string Stat { get; private set; }
        [JsonProperty("percent")] public double? Percent { get; private set; }
        /// <summary>Leader skills: who receives it. Null on a passive (the hero alone).</summary>
        [JsonProperty("who")] public WhoDef Who { get; private set; }
        [JsonProperty("if")] public ConditionDef If { get; private set; }
    }

    /// <summary>Pieces that fire at a set moment (02 GDD 8).</summary>
    public class TriggerDef
    {
        /// <summary>fight_start, turn_start, attack_hits or ally_below_half.</summary>
        [JsonProperty("when")] public string When { get; private set; }
        /// <summary>Leader skills: runs on each matching ally as that ally's own. Null on a passive.</summary>
        [JsonProperty("who")] public WhoDef Who { get; private set; }
        [JsonProperty("pieces")] public IReadOnlyList<PieceDef> Pieces { get; private set; }
    }

    /// <summary>A leader skill or a passive: both are built the same way (02 GDD 8).</summary>
    public class BonusSkillDef
    {
        /// <summary>Optional (03 Architecture 3.2).</summary>
        [JsonProperty("name")] public string Name { get; private set; }
        [JsonProperty("bonuses")] public IReadOnlyList<BonusDef> Bonuses { get; private set; }
        [JsonProperty("triggers")] public IReadOnlyList<TriggerDef> Triggers { get; private set; }
    }

    /// <summary>What the cut-in template needs (03 Architecture 3.3). The rules carry it and never use it.</summary>
    public class CutinDef
    {
        [JsonProperty("shout")] public string Shout { get; private set; }
        /// <summary>Picture name; null = the placeholder silhouette.</summary>
        [JsonProperty("drawing")] public string Drawing { get; private set; }
        /// <summary>Optional behind-layer picture name.</summary>
        [JsonProperty("behind")] public string Behind { get; private set; }
        /// <summary>Where the drawing sits (01 Vision, each hero's cut-in *Placement*); null = Kal's mock-up placement.</summary>
        [JsonProperty("place")] public CutinPlaceDef Place { get; private set; }
    }

    /// <summary>
    /// A drawing's placement on the 1920 x 1080 frame (y down), as the art layout script kept it: the file's pixels times
    /// <see cref="Scale"/>, with its hips pixel <see cref="HipsInFile"/> landing on <see cref="Hips"/>. The tilt is baked
    /// into the file. <see cref="Spread"/>: px the hero moves left and the shout right on a 2340-wide screen.
    /// </summary>
    public class CutinPlaceDef
    {
        [JsonProperty("scale")] public float Scale { get; private set; }
        [JsonProperty("hips")] public IReadOnlyList<float> Hips { get; private set; }
        [JsonProperty("hips_in_file")] public IReadOnlyList<float> HipsInFile { get; private set; }
        [JsonProperty("spread")] public float Spread { get; private set; }
        /// <summary>The shout's lines as the layout sheet set them, when they differ from the mock-up's split; null = that split.</summary>
        [JsonProperty("shout_lines")] public IReadOnlyList<string> ShoutLines { get; private set; }
    }

    /// <summary>One class (classes.json).</summary>
    public class ClassDef
    {
        [JsonProperty("id")] public string Id { get; private set; }
        [JsonProperty("name")] public string Name { get; private set; }
    }

    /// <summary>One trait (traits.json).</summary>
    public class TraitDef
    {
        [JsonProperty("id")] public string Id { get; private set; }
        [JsonProperty("name")] public string Name { get; private set; }
        /// <summary>side, pantheon or origin.</summary>
        [JsonProperty("kind")] public string Kind { get; private set; }
        /// <summary>Pantheon traits only.</summary>
        [JsonProperty("cutin_colors")] public CutinColorsDef CutinColors { get; private set; }
    }

    public class CutinColorsDef
    {
        [JsonProperty("background")] public string Background { get; private set; }
        [JsonProperty("glow")] public string Glow { get; private set; }
    }

    /// <summary>
    /// Where one square of the board is drawn (board.json, 03 Architecture 8.2 B1). The board's shape is a rule and lives in
    /// <see cref="HeroHQ.Rules.Board"/>; this file holds only the drawing, which the UX/UI Designer sets. The rules never read it.
    /// </summary>
    public class BoardSquareDef
    {
        /// <summary>F1–F5 or B1–B5.</summary>
        [JsonProperty("square")] public string Square { get; private set; }
        /// <summary>
        /// Your hero's <b>feet</b> on this square (02 GDD 17.3.1, P2b-09; replaces reading R36): x from the screen's middle
        /// outward (to the left on your side), y down from the <b>screen's</b> top, in reference pixels at 1920 x 1080.
        /// </summary>
        [JsonProperty("at")] public IReadOnlyList<double> At { get; private set; }
        /// <summary>Your side's size on this square: a hero of 180 cm is 330 x scale x figure_size tall (17.17).</summary>
        [JsonProperty("scale")] public double Scale { get; private set; }
        /// <summary>The rival's feet on this square, x from the middle outward to the right (F1's is a little left of the middle, below 0).</summary>
        [JsonProperty("rival_at")] public IReadOnlyList<double> RivalAt { get; private set; }
        /// <summary>The rival's size on this square (17.14.1).</summary>
        [JsonProperty("rival_scale")] public double RivalScale { get; private set; }
    }

    /// <summary>The enemy crew or a target team (teams.json), or a team made in team select (03 Architecture 8.3 C1).</summary>
    public class TeamDef
    {
        /// <summary>For the JSON reader.</summary>
        public TeamDef() { }

        /// <summary>A team built by code (team select, 8.3 C1): <paramref name="placed"/> is square → hero id.</summary>
        public TeamDef(string id, string kind, string leader, IReadOnlyDictionary<string, string> placed)
        {
            Id = id;
            Kind = kind;
            Leader = leader;
            Placed = placed;
        }

        [JsonProperty("id")] public string Id { get; private set; }
        /// <summary>enemy or target.</summary>
        [JsonProperty("kind")] public string Kind { get; private set; }
        /// <summary>Hero id of the named leader.</summary>
        [JsonProperty("leader")] public string Leader { get; private set; }
        /// <summary>Square (F1–F5, B1–B5) → hero id: the five heroes and where each stands (02 GDD 2 *The board*, Q3).</summary>
        [JsonIgnore] public IReadOnlyDictionary<string, string> Placed { get; private set; }
        // The file fills a plain Dictionary: the phone build's JSON reader can't fill an IReadOnlyDictionary (P3-01, JsonOnPhoneTests).
        [JsonProperty("placed")] Dictionary<string, string> PlacedInFile { set => Placed = value; }

        /// <summary>
        /// The placed squares in square order (F1 → F5, then B1 → B5; Q9). Unknown square names are left out (the loader
        /// refuses them). <see cref="HeroHQ.Rules.Fighter.Slot"/> is the place in this list.
        /// </summary>
        [JsonIgnore] public IReadOnlyList<string> Squares =>
            Placed == null ? new string[0] : HeroHQ.Rules.Board.Squares.Where(Placed.ContainsKey).ToList();

        /// <summary>The five hero ids in square order: <c>Slots[i]</c> stands on <c>Squares[i]</c>.</summary>
        [JsonIgnore] public IReadOnlyList<string> Slots => Squares.Select(s => Placed[s]).ToList();
    }
}
