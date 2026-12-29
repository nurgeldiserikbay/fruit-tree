using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace FruitTree.Tests
{
    /// <summary>Menu veils reach under the camera cutout; their buttons stay in the safe area.</summary>
    public sealed class SafeAreaVeilTests
    {
        [Test]
        public void StripsCoverExactlyWhatTheSafeAreaLeavesOut()
        {
            var strips = new List<Rect>();
            var screen = new Rect(0f, 0f, 1080f, 2400f);

            // A phone with a punch-hole camera: only the band at the top is outside.
            CutoutTint.Strips(screen, Rect.MinMaxRect(0f, 0f, 1080f, 2280f), strips);
            Assert.AreEqual(1, strips.Count);
            Assert.AreEqual(Rect.MinMaxRect(0f, 2280f, 1080f, 2400f), strips[0]);

            // Insets on every side: four strips, no overlap, nothing left uncovered.
            Rect safe = Rect.MinMaxRect(40f, 90f, 1030f, 2280f);
            CutoutTint.Strips(screen, safe, strips);
            Assert.AreEqual(4, strips.Count);
            float covered = 0f;
            foreach (Rect strip in strips)
            {
                covered += strip.width * strip.height;
                Assert.IsFalse(strip.Overlaps(safe), "a strip never darkens the menu twice");
            }
            for (int i = 0; i < strips.Count; i++)
                for (int j = i + 1; j < strips.Count; j++)
                    Assert.IsFalse(strips[i].Overlaps(strips[j]), "strips never overlap each other");
            Assert.AreEqual(screen.width * screen.height - safe.width * safe.height, covered, .5f);

            // No cutout, no strips.
            CutoutTint.Strips(screen, screen, strips);
            Assert.AreEqual(0, strips.Count);
        }

        [Test]
        public void FullScreenVeilsGetStripsButCardsPicturesAndButtonsDoNot()
        {
            var canvasObject = new GameObject("Test HUD", typeof(RectTransform), typeof(Canvas));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), Vector2.zero);
            try
            {
                RectTransform safe = Child("Safe Area", canvasObject.transform, Vector2.zero, Vector2.one);
                safe.gameObject.AddComponent<SafeAreaFitter>();

                Image home = Add<Image>(Child("Home Screen", safe, Vector2.zero, Vector2.one));
                home.color = new Color(.06f, .14f, .10f, .38f);
                Image button = Add<Image>(Child("Play", home.transform, new Vector2(.18f, .47f), new Vector2(.82f, .55f)));
                RoundedPanel card = Add<RoundedPanel>(Child("Card", safe, Vector2.zero, Vector2.one));
                card.CornerRadius = 64f;
                Image picture = Add<Image>(Child("Picture", safe, Vector2.zero, Vector2.one));
                picture.sprite = sprite;
                RectTransform garden = Child("Garden Screen", safe, Vector2.zero, Vector2.one);
                RoundedPanel seeds = Add<RoundedPanel>(Child("Seed Picker", garden, Vector2.zero, Vector2.one));
                seeds.CornerRadius = 0f;
                seeds.color = new Color(.05f, .12f, .09f, 1f);

                Assert.AreEqual(2, SafeAreaFitter.ExtendVeils(safe), "the home veil and the seed picker veil");
                Assert.AreEqual(0, SafeAreaFitter.ExtendVeils(safe), "a second pass adds nothing");

                CutoutTint homeTint = CutoutTint.Of(home);
                Assert.IsNotNull(homeTint);
                Assert.AreSame(home, homeTint.Source);
                Assert.AreEqual(home.color, homeTint.color, "the strips wear the veil's colour");
                Assert.AreEqual(0, homeTint.transform.GetSiblingIndex(), "drawn straight after the veil");
                Assert.IsFalse(homeTint.raycastTarget);
                Assert.IsNotNull(CutoutTint.Of(seeds), "a veil nested in a full-screen screen counts too");

                Assert.IsNull(CutoutTint.Of(button), "buttons stay inside the safe area");
                Assert.IsNull(CutoutTint.Of(card), "a rounded card is not a veil");
                Assert.IsNull(CutoutTint.Of(picture), "a picture is not a veil");
                Assert.IsFalse(SafeAreaFitter.IsVeil(homeTint, safe), "strips are never given strips");
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
                Object.DestroyImmediate(sprite);
            }
        }

        private static RectTransform Child(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static T Add<T>(RectTransform rect) where T : Graphic => rect.gameObject.AddComponent<T>();
    }
}
