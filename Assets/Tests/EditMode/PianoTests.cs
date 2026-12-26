using System;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;

namespace FruitTree.Tests
{
    public sealed class PianoTests
    {
        private static List<PianoNote> Compose(PianoComposer composer, int bars, List<int> notesPerBar = null)
        {
            var all = new List<PianoNote>();
            var bar = new List<PianoNote>();
            for (int i = 0; i < bars; i++)
            {
                composer.NextBar(bar);
                all.AddRange(bar);
                if (notesPerBar != null)
                {
                    int melody = 0;
                    foreach (PianoNote note in bar) if (!note.Left) melody++;
                    notesPerBar.Add(melody);
                }
            }
            return all;
        }

        [Test]
        public void EveryComposedNoteHasAPreparedKey()
        {
            var keys = new HashSet<int>(PianoComposer.AllNotes);
            for (int mood = 0; mood < PianoComposer.MoodCount; mood++)
                foreach (float night in new[] { 0f, .4f, 1f })
                    foreach (bool rain in new[] { false, true })
                    {
                        var composer = new PianoComposer(mood * 13 + 7, mood) { Night = night, Rain = rain };
                        var bar = new List<PianoNote>();
                        for (int i = 0; i < 300; i++)
                        {
                            double secondsPerBeat = composer.NextBar(bar);
                            Assert.That(secondsPerBeat, Is.InRange(.75, 1.2));
                            double previous = -1;
                            foreach (PianoNote note in bar)
                            {
                                Assert.IsTrue(keys.Contains(note.Midi), "key " + note.Midi + " was never rendered");
                                Assert.That(note.Beat, Is.InRange(0.0, PianoComposer.BeatsPerBar - .001));
                                Assert.GreaterOrEqual(note.Beat, previous, "notes come in time order");
                                Assert.That(note.Velocity, Is.InRange(.1f, .6f));
                                previous = note.Beat;
                            }
                        }
                    }
            Assert.That(PianoComposer.AllNotes.Length, Is.InRange(16, 30), "keys kept in memory");
        }

        [Test]
        public void MelodyKeepsToTheGentleScale()
        {
            var composer = new PianoComposer(3);
            foreach (PianoNote note in Compose(composer, 600))
                if (!note.Left)
                    Assert.IsTrue(PianoComposer.IsPentatonic(note.Midi), "melody note " + note.Midi);
        }

        [Test]
        public void MusicLeavesRoomToBreathe()
        {
            var perBar = new List<int>();
            List<PianoNote> notes = Compose(new PianoComposer(11), 400, perBar);
            int silentBars = perBar.FindAll(count => count == 0).Count;
            Assert.Greater(silentBars, 400 / 10, "the melody rests between phrases");
            Assert.Less(silentBars, 400 * 7 / 10, "but it does not fall silent");
            double perBarAverage = notes.Count / 400.0;
            Assert.That(perBarAverage, Is.InRange(2.0, 7.0), "a few unhurried notes per bar");
        }

        [Test]
        public void NightIsLowerSlowerAndSparser()
        {
            var day = new PianoComposer(5) { Night = 0f };
            var night = new PianoComposer(5) { Night = 1f };
            var dayCounts = new List<int>();
            var nightCounts = new List<int>();
            List<PianoNote> dayNotes = Compose(day, 500, dayCounts);
            List<PianoNote> nightNotes = Compose(night, 500, nightCounts);

            double Average(List<PianoNote> notes)
            {
                double sum = 0;
                int count = 0;
                foreach (PianoNote note in notes) if (!note.Left) { sum += note.Midi; count++; }
                return sum / Math.Max(1, count);
            }
            int Total(List<int> counts) { int sum = 0; foreach (int c in counts) sum += c; return sum; }

            Assert.Less(Average(nightNotes), Average(dayNotes) - 3, "night melody sits lower");
            Assert.Less(Total(nightCounts), Total(dayCounts) * .85, "night has fewer melody notes");
            var bar = new List<PianoNote>();
            Assert.Greater(new PianoComposer(1) { Night = 1f }.NextBar(bar),
                new PianoComposer(1) { Night = 0f }.NextBar(bar), "night is slower");
        }

        [Test]
        public void NightEasesInAtDuskAndOutAtDawn()
        {
            Assert.AreEqual(0f, PianoComposer.NightFor(12f));
            Assert.AreEqual(1f, PianoComposer.NightFor(23.5f));
            Assert.AreEqual(1f, PianoComposer.NightFor(3f));
            Assert.That(PianoComposer.NightFor(20f), Is.InRange(.3f, .7f));
            Assert.That(PianoComposer.NightFor(6f), Is.InRange(.3f, .7f));
            Assert.Less(PianoComposer.NightFor(19.5f), PianoComposer.NightFor(20.5f));
            Assert.Greater(PianoComposer.NightFor(5.5f), PianoComposer.NightFor(6.5f));
        }

        [Test]
        public void NewTreeMoodWaitsForTheNextChord()
        {
            var composer = new PianoComposer(1, 0);
            var bar = new List<PianoNote>();
            composer.NextBar(bar); // bar 1: a chord starts
            composer.SetMood(3);
            composer.NextBar(bar); // bar 2: the same chord carries on
            Assert.AreEqual(0, composer.Mood, "no change in the middle of a chord");
            composer.NextBar(bar); // bar 3: next chord
            Assert.AreEqual(3, composer.Mood);
            composer.SetMood(3 + PianoComposer.MoodCount); // more trees than moods wrap around
            composer.NextBar(bar);
            composer.NextBar(bar);
            Assert.AreEqual(3, composer.Mood);
        }

        [Test]
        public void RenderedKeysAreCleanAndFade()
        {
            foreach (int midi in new[] { PianoComposer.AllNotes[0], 62, 71, PianoComposer.AllNotes[PianoComposer.AllNotes.Length - 1] })
            {
                float[] key = PianoVoice.Render(midi);
                Assert.AreEqual(PianoVoice.LengthFor(midi), key.Length);
                float peak = 0f;
                foreach (float sample in key)
                {
                    Assert.IsFalse(float.IsNaN(sample) || float.IsInfinity(sample), "key " + midi);
                    peak = Math.Max(peak, Math.Abs(sample));
                }
                Assert.AreEqual(PianoVoice.Peak, peak, .001f, "every key has the same peak");
                Assert.Less(Math.Abs(key[0]), .01f, "soft start, no click");
                for (int i = key.Length - 50; i < key.Length; i++)
                    Assert.Less(Math.Abs(key[i]), .002f, "ends in silence, no click");
                double first = Energy(key, 0, PianoVoice.SampleRate);
                double last = Energy(key, key.Length - PianoVoice.SampleRate, key.Length);
                Assert.Greater(first, last * 50, "a key fades away like a real one");
            }
        }

        [Test]
        public void RenderedKeyIsInTune()
        {
            float[] a = PianoVoice.Render(69); // A4, 440 Hz
            int from = PianoVoice.SampleRate / 5, to = from + PianoVoice.SampleRate;
            double atPitch = Goertzel(a, from, to, 440.0);
            Assert.Greater(atPitch, Goertzel(a, from, to, 440.0 * Math.Pow(2, 1 / 12.0)) * 8, "not a semitone sharp");
            Assert.Greater(atPitch, Goertzel(a, from, to, 440.0 / Math.Pow(2, 1 / 12.0)) * 8, "not a semitone flat");
            Assert.Greater(atPitch, Goertzel(a, from, to, 880.0), "the fundamental leads, as on a felt piano");
        }

        [Test]
        public void AllKeysRenderQuickly()
        {
            var watch = Stopwatch.StartNew();
            long samples = 0;
            foreach (int midi in PianoComposer.AllNotes) samples += PianoVoice.Render(midi).Length;
            watch.Stop();
            UnityEngine.Debug.Log($"piano: {PianoComposer.AllNotes.Length} keys, {samples * 4 / 1048576.0:F1} MB, rendered in {watch.ElapsedMilliseconds} ms");
            Assert.Less(samples * 4, 16L * 1024 * 1024, "keys fit in a small amount of memory");
            Assert.Less(watch.ElapsedMilliseconds, 8000, "prepared within a few seconds, off the main thread");
        }

        private static double Energy(float[] data, int from, int to)
        {
            double sum = 0;
            for (int i = from; i < to; i++) sum += data[i] * (double)data[i];
            return sum;
        }

        private static double Goertzel(float[] data, int from, int to, double frequency)
        {
            double coefficient = 2 * Math.Cos(2 * Math.PI * frequency / PianoVoice.SampleRate);
            double s1 = 0, s2 = 0;
            for (int i = from; i < to; i++)
            {
                double s = data[i] + coefficient * s1 - s2;
                s2 = s1;
                s1 = s;
            }
            return s1 * s1 + s2 * s2 - coefficient * s1 * s2;
        }
    }
}
