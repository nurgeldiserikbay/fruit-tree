using NUnit.Framework;
using UnityEngine;

namespace FruitTree.Tests
{
    public sealed class UiSkinTests
    {
        [Test]
        public void ButtonLabelsReadInFriendlyTitleCase()
        {
            Assert.AreEqual("How to Play", UiStyle.ButtonCase("HOW TO PLAY"));
            Assert.AreEqual("My Garden", UiStyle.ButtonCase("MY GARDEN"));
            Assert.AreEqual("Sound: On", UiStyle.ButtonCase("SOUND: ON"), "a word after a colon starts big");
            Assert.AreEqual("For Parents - Hold", UiStyle.ButtonCase("FOR PARENTS - HOLD"));
            Assert.AreEqual("Planted 5 Days Ago  -  1 Harvest", UiStyle.ButtonCase("PLANTED 5 DAYS AGO  -  1 HARVEST"));
        }

        [Test]
        public void MixedCaseAndShortMarksAreLeftAlone()
        {
            Assert.AreEqual("HOLD 3s", UiStyle.ButtonCase("HOLD 3s"), "already mixed case");
            Assert.AreEqual("II", UiStyle.ButtonCase("II"), "the pause mark is not a word");
            Assert.AreEqual("", UiStyle.ButtonCase(""));
            Assert.AreEqual("", UiStyle.ButtonCase(null));
        }

        [Test]
        public void ACoveredWindowHidesButStaysOpenForTheScreenFlow()
        {
            var window = new GameObject("Window Under");
            try
            {
                PanelEntrance entrance = PanelEntrance.For(window);
                entrance.SetCovered(true);
                var group = window.GetComponent<CanvasGroup>();
                Assert.IsNotNull(group);
                Assert.AreEqual(0f, group.alpha, "its card edges no longer peek out");
                Assert.IsFalse(group.blocksRaycasts, "and its hidden buttons take no taps");
                Assert.IsTrue(window.activeSelf, "still open, so Back and the screen flow see it as before");
                entrance.SetCovered(false);
                Assert.IsTrue(group.blocksRaycasts);
                Assert.IsFalse(entrance.IsCovered);
            }
            finally { Object.DestroyImmediate(window); }
        }
    }
}
