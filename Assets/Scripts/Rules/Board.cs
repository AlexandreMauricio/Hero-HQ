using System.Collections.Generic;
using System.Linq;

namespace HeroHQ.Rules
{
    /// <summary>
    /// The board's shape (02 GDD 2 *The board*, OWNER 2026-11-18, board grill Q1–Q19; 03 Architecture 8.2 B2): each side
    /// has ten squares in two columns of five, the front column F1–F5 and the back column B1–B5, B3 straight behind F3.
    /// The shape is a rule, so it lives here and nowhere else; board.json only says where each square is drawn.
    ///
    /// Plain functions on square names. They work on a set of squares, not on a fight, so the fight (the squares of the
    /// standing heroes) and team select's shields (the squares of the placed heroes) ask the same question.
    /// </summary>
    public static class Board
    {
        /// <summary>The ten squares in square order (Q9): F1 → F5, then B1 → B5. Every tie in the rules follows it.</summary>
        public static readonly IReadOnlyList<string> Squares = new[] { "F1", "F2", "F3", "F4", "F5", "B1", "B2", "B3", "B4", "B5" };

        /// <summary>True for one of the ten square names, written exactly as above.</summary>
        public static bool IsSquare(string square) => square != null && Squares.Contains(square);

        /// <summary>True for F1–F5.</summary>
        public static bool IsFront(string square) => IsSquare(square) && square[0] == 'F';

        /// <summary>
        /// Two squares touch when they are next to each other in a column (F2–F3), straight across (F3–B3) or diagonal
        /// (F2–B3). With two columns that is: different squares whose numbers are at most one apart. A square never
        /// touches itself, and an unknown name touches nothing.
        /// </summary>
        public static bool Touch(string a, string b) =>
            IsSquare(a) && IsSquare(b) && a != b && System.Math.Abs(a[1] - b[1]) <= 1;

        /// <summary>
        /// A back square is covered while at least one front square touching it is in <paramref name="occupied"/>
        /// (three cover it, or two at a corner: B1 ← F1 + F2, B3 ← F2 + F3 + F4). An empty square covers nothing; a front
        /// square is never covered.
        /// </summary>
        public static bool Covered(string square, IEnumerable<string> occupied) =>
            IsSquare(square) && !IsFront(square) && occupied.Any(o => IsFront(o) && Touch(o, square));
    }
}
