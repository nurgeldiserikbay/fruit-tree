using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace FruitTree.Tests
{
    public sealed class PickFeelTests
    {
        [Test]
        public void PickNotesWalkTheScaleWithoutRepeating()
        {
            var random = new System.Random(7);
            int note = OrchardAudio.NextNote(-1, 0f, random);
            Assert.That(note, Is.InRange(3, 4), "A tune starts in the middle of the scale.");
            for (int i = 0; i < 500; i++)
            {
                int next = OrchardAudio.NextNote(note, .3f, random);
                Assert.That(next, Is.InRange(0, OrchardAudio.PickNoteMidi.Length - 1));
                Assert.AreNotEqual(note, next, "The same note twice sounds like a stuck key.");
                Assert.LessOrEqual(Mathf.Abs(next - note), 2, "Small steps only: a tune, not random notes.");
                note = next;
            }
            Assert.That(OrchardAudio.NextNote(0, OrchardAudio.PhraseGap + 1f, random), Is.InRange(3, 4),
                "After a pause the next pick begins a new phrase.");
        }

        [Test]
        public void PickNotesBelongToEveryMusicKey()
        {
            // D E G A: in G major, E minor and C major, the keys of all the tracks.
            var allowed = new HashSet<int> { 2, 4, 7, 9 };
            foreach (int midi in OrchardAudio.PickNoteMidi)
                Assert.IsTrue(allowed.Contains(midi % 12), "MIDI " + midi + " is outside D E G A.");
            Assert.AreEqual(440f, OrchardAudio.MidiToHz(69), .01f);
        }

        [Test]
        public void PickNoteIsSoftAndFades()
        {
            AudioClip clip = OrchardAudio.CreateNote(OrchardAudio.PickNoteMidi[3]);
            try
            {
                var data = new float[clip.samples];
                clip.GetData(data, 0);
                float peak = 0f, tail = 0f;
                for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
                for (int i = data.Length - 200; i < data.Length; i++) tail = Mathf.Max(tail, Mathf.Abs(data[i]));
                Assert.That(peak, Is.InRange(.2f, .6f));
                Assert.Less(tail, .01f, "No click at the end.");
                Assert.Less(Mathf.Abs(data[0]), .01f, "No click at the start.");
            }
            finally { Object.DestroyImmediate(clip); }
        }

        [Test]
        public void BasketFillsFromTheFirstPickToAFullHeap()
        {
            Assert.AreEqual(0, HarvestBasket.FillFor(0, 120, 48));
            Assert.AreEqual(1, HarvestBasket.FillFor(1, 120, 48), "The first fruit is already in the basket.");
            Assert.AreEqual(24, HarvestBasket.FillFor(60, 120, 48));
            Assert.AreEqual(48, HarvestBasket.FillFor(120, 120, 48), "The last fruit completes the heap.");
            Assert.AreEqual(0, HarvestBasket.FillFor(5, 0, 48), "A young garden tree has no fruit.");
            int previous = 0;
            for (int picked = 1; picked <= 220; picked++)
            {
                int shown = HarvestBasket.FillFor(picked, 220, 60);
                Assert.GreaterOrEqual(shown, previous, "The pile never shrinks while picking.");
                previous = shown;
            }
        }

        [Test]
        public void PileFitsInsideTheBasketForEveryFruitSize()
        {
            foreach (float radius in new[] { .014f, .028f, .04f, .055f })
            {
                List<Pose> slots = HarvestBasket.PileSlots(radius, HarvestBasket.MaxPile);
                Assert.That(slots.Count, Is.InRange(12, HarvestBasket.MaxPile), "radius " + radius);
                float lowest = float.MaxValue, highest = 0f;
                foreach (Pose slot in slots)
                {
                    Vector3 p = slot.position;
                    float flat = new Vector2(p.x, p.z).magnitude;
                    float wall = HarvestBasket.WallRadiusAt(Mathf.Min(p.y, HarvestBasket.Height)) - HarvestBasket.Wall;
                    Assert.LessOrEqual(flat, wall, "A fruit pokes through the wicker at radius " + radius);
                    lowest = Mathf.Min(lowest, p.y);
                    highest = Mathf.Max(highest, p.y);
                }
                Assert.Greater(highest, HarvestBasket.Height, "A full basket heaps up above the rim.");
                Assert.Less(highest, HarvestBasket.Height + .16f, "The heap stays a heap, not a tower.");
                // Filled bottom first.
                Assert.AreEqual(lowest, slots[0].position.y, 1e-4f);
            }
        }

        [Test]
        public void CherriesGetABowlApplesABasket()
        {
            Assert.Less(HarvestBasket.BasketScaleFor(.015f), .5f);
            Assert.AreEqual(1f, HarvestBasket.BasketScaleFor(.034f), 1e-4f);
            Assert.LessOrEqual(HarvestBasket.BasketScaleFor(.2f), 1.2f, "Never a giant basket.");
            // In the scaled basket every species fills a similar heap.
            foreach (float fruit in new[] { .015f, .025f, .034f, .05f })
            {
                float unit = fruit / HarvestBasket.BasketScaleFor(fruit);
                Assert.That(HarvestBasket.PileSlots(unit, HarvestBasket.MaxPile).Count, Is.InRange(30, HarvestBasket.MaxPile),
                    "fruit radius " + fruit);
            }
        }

        [Test]
        public void BasketMeshIsSmall()
        {
            Mesh mesh = HarvestBasket.BuildWickerMesh();
            try
            {
                Assert.Less(mesh.vertexCount, 4000);
                Assert.AreEqual(mesh.vertexCount, mesh.colors.Length);
                Assert.Less(mesh.bounds.size.x, .5f);
                Assert.Greater(mesh.bounds.max.y, HarvestBasket.Height, "The handle arches over the rim.");
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void FlightIsQuickButNotAJump()
        {
            Assert.That(Apple.FlightSeconds(0f), Is.InRange(.44f, .5f));
            Assert.That(Apple.FlightSeconds(4f), Is.InRange(.8f, .86f));
            Assert.Less(Apple.FlightSeconds(1f), Apple.FlightSeconds(3f));
        }

        [Test]
        public void VibrationIsOnByDefaultAndCanBeTurnedOff()
        {
            bool had = PlayerPrefs.HasKey(Haptics.PrefKey);
            int old = PlayerPrefs.GetInt(Haptics.PrefKey, 1);
            try
            {
                PlayerPrefs.DeleteKey(Haptics.PrefKey);
                Assert.IsTrue(Haptics.Enabled);
                Haptics.SetEnabled(false);
                Assert.IsFalse(Haptics.Enabled);
                Assert.AreEqual("VIBRATION: OFF", PickFeel.VibrationText(Haptics.Enabled));
                Assert.IsTrue(Haptics.IsDue(1f, -1f));
                Assert.IsFalse(Haptics.IsDue(1.02f, 1f), "Fast picking never becomes a buzz.");
                Assert.IsTrue(Haptics.IsDue(1.05f, 1f));
            }
            finally
            {
                if (had) PlayerPrefs.SetInt(Haptics.PrefKey, old);
                else PlayerPrefs.DeleteKey(Haptics.PrefKey);
            }
        }
    }
}
