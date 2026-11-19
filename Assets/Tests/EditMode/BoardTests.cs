using System.Collections.Generic;
using System.Linq;
using HeroHQ.Rules;
using NUnit.Framework;

namespace HeroHQ.Tests
{
    // P2b-07 (03 Architecture 8.2 B2): the board's shape, against 02 GDD 2 *The board* (OWNER 2026-11-18, board grill
    // Q1–Q19). The expected answers are written out here from the GDD's own lists, not worked out by a formula, so a slip in
    // Board.cs's arithmetic shows up as a failing pair.
    public class BoardTests
    {
        // 02 GDD 2 "Touching": next to each other in a column (8), straight across (5), diagonal (8) = 21 pairs.
        static readonly string[] TouchingPairs =
        {
            "F1 F2", "F2 F3", "F3 F4", "F4 F5", "B1 B2", "B2 B3", "B3 B4", "B4 B5",
            "F1 B1", "F2 B2", "F3 B3", "F4 B4", "F5 B5",
            "F1 B2", "F2 B1", "F2 B3", "F3 B2", "F3 B4", "F4 B3", "F4 B5", "F5 B4",
        };

        // 02 GDD 2 "Front row first: cover": B1 ← F1 + F2, B2 ← F1 + F2 + F3, B3 ← F2 + F3 + F4, B4 ← F3 + F4 + F5, B5 ← F4 + F5.
        static readonly Dictionary<string, string[]> CoverTable = new Dictionary<string, string[]>
        {
            { "B1", new[] { "F1", "F2" } },
            { "B2", new[] { "F1", "F2", "F3" } },
            { "B3", new[] { "F2", "F3", "F4" } },
            { "B4", new[] { "F3", "F4", "F5" } },
            { "B5", new[] { "F4", "F5" } },
        };

        [Test]
        public void TheTenSquares_AreInSquareOrder_F1ToF5ThenB1ToB5()
        {
            Assert.AreEqual(new[] { "F1", "F2", "F3", "F4", "F5", "B1", "B2", "B3", "B4", "B5" }, Board.Squares.ToArray());
        }

        [Test]
        public void IsFront_IsTrueForF1ToF5_Only()
        {
            foreach (var square in Board.Squares)
                Assert.AreEqual(square.StartsWith("F"), Board.IsFront(square), square);
            foreach (var other in new[] { null, "", "F0", "F6", "f1", "front", "C1" })
            {
                Assert.IsFalse(Board.IsFront(other), other ?? "null");
                Assert.IsFalse(Board.IsSquare(other), other ?? "null");
            }
        }

        [Test]
        public void Touch_OnAllHundredPairs_IsExactlyTheGddsTwentyOnePairs_BothWays_NeverItself()
        {
            Assert.AreEqual(21, TouchingPairs.Length, "set-up");
            var touching = new HashSet<(string, string)>();
            foreach (var pair in TouchingPairs)
            {
                var two = pair.Split(' ');
                touching.Add((two[0], two[1]));
                touching.Add((two[1], two[0]));
            }

            var count = 0;
            foreach (var a in Board.Squares)
                foreach (var b in Board.Squares)
                {
                    Assert.AreEqual(touching.Contains((a, b)), Board.Touch(a, b), $"{a}–{b}");
                    count++;
                }
            Assert.AreEqual(100, count);
        }

        [Test]
        public void Touch_AnUnknownName_TouchesNothing()
        {
            foreach (var square in Board.Squares)
            {
                Assert.IsFalse(Board.Touch(square, null));
                Assert.IsFalse(Board.Touch("F0", square));
                Assert.IsFalse(Board.Touch(square, "B6"));
            }
        }

        [Test]
        public void Test15_F3sNeighbours_OnAFullBoard_AreF2F4B2B3B4()
        {
            Assert.AreEqual(new[] { "F2", "F4", "B2", "B3", "B4" }, Board.Squares.Where(s => Board.Touch("F3", s)).ToArray());
            Assert.AreEqual(new[] { "F1", "F2", "B2" }, Board.Squares.Where(s => Board.Touch("B1", s)).ToArray());
        }

        [Test]
        public void Covered_OnAllTenSquares_EachBackSquareByExactlyItsTouchingFrontSquares()
        {
            foreach (var square in Board.Squares)
                foreach (var front in Board.Squares.Where(Board.IsFront))
                {
                    var expected = CoverTable.TryGetValue(square, out var cover) && cover.Contains(front);
                    Assert.AreEqual(expected, Board.Covered(square, new[] { front }), $"{square} with only {front} filled");
                }
        }

        [Test]
        public void Covered_AFullBoard_CoversEveryBackSquare_AndNoFrontSquare()
        {
            foreach (var square in Board.Squares)
                Assert.AreEqual(!Board.IsFront(square), Board.Covered(square, Board.Squares), square);
        }

        [Test]
        public void Covered_AnEmptySquareCoversNothing_AndBackSquaresNeverCover()
        {
            foreach (var square in Board.Squares)
            {
                Assert.IsFalse(Board.Covered(square, new string[0]), $"{square} with nobody on the board");
                Assert.IsFalse(Board.Covered(square, Board.Squares.Where(s => !Board.IsFront(s))), $"{square} with only the back column filled");
            }
            Assert.IsFalse(Board.Covered("B6", Board.Squares), "an unknown square is never covered");
        }

        [Test]
        public void Covered_TheOwnersPicture_F3DownKeepsBothCovered_F1AndF3DownOpensB2Only()
        {
            // 02 GDD 2's worked example: F1, F3, F5 · B2, B4
            var standing = new[] { "F1", "F3", "F5", "B2", "B4" };
            Assert.IsTrue(Board.Covered("B2", standing) && Board.Covered("B4", standing));

            var f3Down = standing.Where(s => s != "F3").ToArray();
            Assert.IsTrue(Board.Covered("B2", f3Down), "B2 still covered by F1");
            Assert.IsTrue(Board.Covered("B4", f3Down), "B4 still covered by F5");

            var f1AndF3Down = standing.Where(s => s != "F1" && s != "F3").ToArray();
            Assert.IsFalse(Board.Covered("B2", f1AndF3Down), "B2 open");
            Assert.IsTrue(Board.Covered("B4", f1AndF3Down), "B4 still covered by F5");
        }
    }
}
