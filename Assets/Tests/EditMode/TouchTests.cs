using HeroHQ.Screens;
using NUnit.Framework;

namespace HeroHQ.Tests
{
    // P3-01 (03 Architecture 9.5): how far a finger must move before uGUI calls it a drag. uGUI's 10 px is 0.6 mm on the
    // S24, less than a resting finger wobbles, and a drag swallows the tap and cancels the hold (Drag.Begin).
    public class TouchTests
    {
        [Test]
        public void DragThreshold_IsATenthOfAnInch_NeverUnder10Px()
        {
            Assert.AreEqual(10, BattleScreen.DragThreshold(96), "a PC monitor keeps uGUI's 10 px");
            Assert.AreEqual(42, BattleScreen.DragThreshold(416), "the Galaxy S24: about 2.5 mm");
            Assert.AreEqual(10, BattleScreen.DragThreshold(0), "a phone that reports no dpi keeps 10 px");
        }
    }
}
