using System;
using System.Collections.Generic;
using System.Linq;
using HeroHQ.Rules;
using HeroHQ.Rules.Data;

namespace HeroHQ.Screens
{
    /// <summary>
    /// Team select's placing rules (02 GDD 17.2, OWNER board grill Q13–Q17; 03 Architecture 8.3 C1): which hero stands on which
    /// of your ten squares, who is held, who is leader, and what the team gets. Plain C#, no Unity: the screen (P2b-11) only
    /// draws this and sends it taps and drops, so every placing case is tested without the editor, as the fight is.
    ///
    /// <b>Tap, tap</b> (<see cref="TapRoster"/>, <see cref="TapSquare"/>): a tap on a roster card holds that hero; a tap on a
    /// square puts the held hero there. A taken square <b>swaps</b>: the hero who was there goes back to the roster, or, when
    /// you were moving a placed hero, to that hero's old square. A tap on a placed hero with nothing held picks them up; a tap
    /// on the held hero lets go. <see cref="Remove"/> is the small x. <see cref="Drop"/> is the same thing in one go, for a
    /// drag: the same result as the two taps. Never a sixth hero, never a hero twice.
    ///
    /// Ties and defaults follow square order (F1 → F5, then B1 → B5; Q9). The shields come from <see cref="Board.Covered"/>,
    /// the very function the fight uses, so this screen can't show a shield the fight won't have. The bonus list is
    /// <see cref="Rules.Bonuses.Preview"/>, the call <see cref="Fight.Create"/> makes.
    /// </summary>
    public class TeamPicker
    {
        /// <summary>Five heroes make a team (02 GDD 2).</summary>
        public const int TeamSize = 5;

        readonly GameData data;
        readonly Dictionary<string, string> placed = new Dictionary<string, string>();   // square → hero id
        string chosenLeader;                                                              // null: the default leader

        /// <summary>Starts <b>empty</b> (Q13). <paramref name="data"/> gives the roster: every hero of heroes.json, in the file's order.</summary>
        public TeamPicker(GameData data)
        {
            this.data = data ?? throw new ArgumentNullException(nameof(data));
            Roster = data.Heroes.Keys.ToList();
        }

        /// <summary>Every hero you may pick, in the file's order. Placed heroes stay in it (the card shows dimmed with the square's name).</summary>
        public IReadOnlyList<string> Roster { get; }

        // ---- what stands where ---------------------------------------------------------------------------------------

        /// <summary>Square → hero id, for the placed heroes.</summary>
        public IReadOnlyDictionary<string, string> Placed => placed;

        public int Count => placed.Count;

        /// <summary>The hero on a square, or null for an empty or unknown square.</summary>
        public string HeroAt(string square) => square != null && placed.TryGetValue(square, out var hero) ? hero : null;

        /// <summary>The square a hero stands on, or null while they are in the roster.</summary>
        public string SquareOf(string hero) => placed.FirstOrDefault(p => p.Value == hero).Key;

        public bool IsPlaced(string hero) => SquareOf(hero) != null;

        /// <summary>The placed squares in square order (F1 → F5, then B1 → B5).</summary>
        public IReadOnlyList<string> Squares => Board.Squares.Where(placed.ContainsKey).ToList();

        /// <summary>The placed heroes in square order: <c>Slots[i]</c> stands on <c>Squares[i]</c>.</summary>
        public IReadOnlyList<string> Slots => Squares.Select(s => placed[s]).ToList();

        // ---- start --------------------------------------------------------------------------------------------------

        public bool CanStart => placed.Count == TeamSize;

        /// <summary>How many more heroes Start fight waits for.</summary>
        public int Missing => TeamSize - placed.Count;

        /// <summary>What the Start fight button says: "Start fight", or "Pick 2 more" while it is grey (02 GDD 17.2).</summary>
        public string StartLabel => CanStart ? "Start fight" : $"Pick {Missing} more";

        /// <summary>
        /// The team to fight with: the placed squares and the leader, in the shape <see cref="Fight.Create"/> reads from teams.json,
        /// so the fight is the same as one made from data. Only once five are placed.
        /// </summary>
        public TeamDef ToTeam()
        {
            if (!CanStart) throw new InvalidOperationException($"A team needs {TeamSize} heroes; {StartLabel.ToLowerInvariant()}.");
            return new TeamDef("picked", "target", Leader, new Dictionary<string, string>(placed));
        }

        // ---- remembered between runs (B45) ------------------------------------------------------------------------------

        /// <summary>
        /// B45 (OWNER 2026-12-10): the team as one line to keep between runs: the chosen leader (empty for the default), then
        /// each square and hero id, e.g. <c>kal|F1=kal,F2=strix</c>. Ids, never names (03 Architecture 3.4).
        /// </summary>
        public string Saved() => (chosenLeader ?? "") + "|" + string.Join(",", Squares.Select(s => s + "=" + placed[s]));

        /// <summary>
        /// Puts back a team from <see cref="Saved"/>. A hero the roster no longer has, an unknown square or a broken line is
        /// dropped; a leader who isn't placed is dropped too (the default leader then leads).
        /// </summary>
        public void Restore(string saved)
        {
            if (string.IsNullOrEmpty(saved)) return;
            var parts = saved.Split('|');
            if (parts.Length != 2) return;
            foreach (var pair in parts[1].Split(','))
            {
                var kv = pair.Split('=');
                if (kv.Length == 2 && !IsPlaced(kv[1])) Drop(kv[1], kv[0]);
            }
            MakeLeader(parts[0]);
        }

        // ---- the leader ---------------------------------------------------------------------------------------------

        /// <summary>
        /// The named leader (crown): the one you tapped, else <b>the first placed hero in square order</b> (Q9). Null while nobody is placed.
        /// A leader who goes back to the roster loses the crown.
        /// </summary>
        public string Leader => chosenLeader ?? Slots.FirstOrDefault();

        /// <summary>True once a leader was chosen on purpose; false while the leader is only the default (02 GDD 17.2: the
        /// panel and the hint bar then say "Drag a hero here to lead").</summary>
        public bool LeaderChosen => chosenLeader != null;

        /// <summary>
        /// The leader spot (02 GDD 17.2, OWNER grill Q7; P2b-11b): a placed hero dropped there, or lifted and then the spot
        /// tapped, becomes the leader and <b>stays on their square</b> (only the crown moves). The hand is empty afterwards.
        /// Does nothing for a hero in the roster (a roster card dropped on the spot is ignored).
        /// </summary>
        public bool MakeLeader(string hero)
        {
            if (hero == null || !IsPlaced(hero)) return false;
            chosenLeader = hero;
            Held = null;
            return true;
        }

        // ---- shields and the bonus list -------------------------------------------------------------------------------

        /// <summary>True for a placed back hero with a placed front hero touching them (02 GDD 2, Q14): the same rule the fight uses.</summary>
        public bool IsShielded(string square) => placed.ContainsKey(square) && Board.Covered(square, placed.Keys);

        /// <summary>The placed squares that wear a shield, in square order.</summary>
        public IReadOnlyList<string> Shielded => Squares.Where(IsShielded).ToList();

        /// <summary>
        /// What the team gets (02 GDD 17.2), one entry per placed hero in square order: lines, triggers and the badge. The same call
        /// the fight makes to build its fighters. Empty while nobody is placed.
        /// </summary>
        public IReadOnlyList<HeroBonuses> Bonuses =>
            placed.Count == 0 ? new HeroBonuses[0] : Rules.Bonuses.Preview(data, Slots, Leader);

        // ---- holding, tapping, dragging ----------------------------------------------------------------------------------

        /// <summary>The hero in your hand (lit in the roster, or lifted off the board), or null.</summary>
        public string Held { get; private set; }

        /// <summary>The square a held placed hero was lifted from; null when nothing is held or the hero came from the roster.</summary>
        public string HeldFrom => Held == null ? null : SquareOf(Held);

        /// <summary>
        /// A tap on a roster card: it lights up (and a hero already held is put down); a tap on the held card lets go. A card
        /// of a hero who is already placed does nothing: they are on the board (reading R48). Returns whether anything changed.
        /// </summary>
        public bool TapRoster(string hero)
        {
            if (hero == null || !data.Heroes.ContainsKey(hero) || IsPlaced(hero)) return false;
            Held = Held == hero ? null : hero;
            return true;
        }

        /// <summary>
        /// A tap on a square (empty or not). Holding a hero: they go there, and a taken square swaps (see the class summary); the
        /// held hero's own square lets go. With nothing held, a placed hero is picked up and an empty square does nothing.
        /// Refused (returns false, the hero stays in your hand) when it would be a sixth hero.
        /// </summary>
        public bool TapSquare(string square)
        {
            if (!Board.IsSquare(square)) return false;
            if (Held == null)
            {
                Held = HeroAt(square);
                return Held != null;
            }
            if (HeldFrom == square)
            {
                Held = null;
                return true;
            }
            if (!Put(Held, square)) return false;
            Held = null;
            return true;
        }

        /// <summary>
        /// A drag ended: <paramref name="hero"/> (a roster card or a placed hero) was dropped on <paramref name="square"/>. The same
        /// result as tapping them and then the square. Dropping anywhere else (a null or unknown square) just lets go. The hand is
        /// empty afterwards either way. Returns whether the team changed.
        /// </summary>
        public bool Drop(string hero, string square)
        {
            Held = null;
            if (hero == null || !data.Heroes.ContainsKey(hero) || !Board.IsSquare(square)) return false;
            return Put(hero, square);
        }

        /// <summary>Whether a drop of <paramref name="hero"/> on <paramref name="square"/> would change the team: not their own square, never a sixth hero.</summary>
        public bool MayDrop(string hero, string square) =>
            SquareOf(hero) != square && (HeroAt(square) != null || IsPlaced(hero) || Count < TeamSize);

        /// <summary>The small x on a placed hero: back to the roster.</summary>
        public bool Remove(string square)
        {
            var hero = HeroAt(square);
            if (hero == null) return false;
            Leave(hero);
            return true;
        }

        /// <summary>
        /// Puts a hero on a square. From the roster: a taken square's hero goes back to the roster. From a square: an empty square
        /// is a move, a taken one a swap. False (and nothing changes) for the square the hero is already on, and for a sixth hero.
        /// </summary>
        bool Put(string hero, string square)
        {
            if (!MayDrop(hero, square)) return false;
            var from = SquareOf(hero);
            var there = HeroAt(square);
            if (from != null) placed.Remove(from);
            if (there != null)
            {
                if (from != null) placed[from] = there;       // swap
                else Leave(there);                            // back to the roster
            }
            placed[square] = hero;
            return true;
        }

        /// <summary>A hero goes back to the roster: off the board, out of the hand, and the crown stays behind.</summary>
        void Leave(string hero)
        {
            placed.Remove(SquareOf(hero));
            if (Held == hero) Held = null;
            if (chosenLeader == hero) chosenLeader = null;
        }
    }
}
