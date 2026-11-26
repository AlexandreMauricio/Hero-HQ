using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;

namespace HeroHQ.Tests
{
    // Checks the project settings that 03 Architecture section 2 fixes (OWNER, 2026-11-15), and the Android ones of 9.2
    // (OWNER, 2026-11-26).
    public class ProjectSetupTests
    {
        [Test]
        public void Screen_IsLandscapeOnly()
        {
            Assert.AreEqual(UIOrientation.AutoRotation, PlayerSettings.defaultInterfaceOrientation,
                "The phone should turn between the two landscape sides.");
            Assert.IsTrue(PlayerSettings.allowedAutorotateToLandscapeLeft, "Landscape left must be allowed.");
            Assert.IsTrue(PlayerSettings.allowedAutorotateToLandscapeRight, "Landscape right must be allowed.");
            Assert.IsFalse(PlayerSettings.allowedAutorotateToPortrait, "Portrait must be off.");
            Assert.IsFalse(PlayerSettings.allowedAutorotateToPortraitUpsideDown, "Upside-down portrait must be off.");
        }

        // 9.2 (D3): the app's id on the phone; a different one would install a second copy beside the first.
        [Test]
        public void Android_PackageName_IsComHerohqGame()
        {
            Assert.AreEqual("com.herohq.game", PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android));
        }

        // 9.2: IL2CPP and 64-bit ARM only, the S24's chip.
        [Test]
        public void Android_BuildsWithIl2cppForArm64()
        {
            Assert.AreEqual(ScriptingImplementation.IL2CPP, PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android));
            Assert.AreEqual(AndroidArchitecture.ARM64, PlayerSettings.Android.targetArchitectures);
        }
    }
}
