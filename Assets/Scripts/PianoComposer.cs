using System;
using System.Collections.Generic;

namespace FruitTree
{
    /// <summary>One note of the background piano, placed within a bar.</summary>
    public struct PianoNote
    {
        /// <summary>Start, in beats from the start of the bar (0 to 4).</summary>
        public double Beat;
        public int Midi;
        /// <summary>0 to 1.</summary>
        public float Velocity;
        /// <summary>Left hand (bass and chords) or right hand (melody).</summary>
        public bool Left;
    }

    /// <summary>
    /// Writes the game's own quiet piano, one bar at a time, never quite the
    /// same twice: slow chords in G major for the left hand and short, unhurried
    /// phrases for the right, with long rests between them. The melody keeps to
    /// the G major pentatonic (G A B D E), which sits well over every chord used
    /// and over the notes the player's picks make (D E G A). Night makes it
    /// lower, slower and sparser; rain a little sparser. Pure logic, no Unity.
    /// </summary>
    public sealed class PianoComposer
    {
        public const int BeatsPerBar = 4;
        /// <summary>Each chord lasts this many bars.</summary>
        public const int BarsPerChord = 2;

        private static readonly int[] Pentatonic = { 7, 9, 11, 2, 4 };

        private struct Chord
        {
            public readonly int Root;
            public readonly int[] Tones;
            public Chord(int root, params int[] tones) { Root = root; Tones = tones; }
        }

        private static readonly Chord G = new Chord(7, 7, 11, 2);
        private static readonly Chord Em = new Chord(4, 4, 7, 11);
        private static readonly Chord C = new Chord(0, 0, 4, 7);
        private static readonly Chord D = new Chord(2, 2, 6, 9);
        private static readonly Chord Am = new Chord(9, 9, 0, 4);
        private static readonly Chord Bm = new Chord(11, 11, 2, 6);

        /// <summary>A mood per tree: its own chords and pace.</summary>
        private static readonly Chord[][] Progressions =
        {
            new[] { G, Em, C, D },
            new[] { C, G, Am, Em },
            new[] { Em, C, G, D },
            new[] { G, D, Em, C },
            new[] { Am, Em, C, G },
            new[] { C, Am, Em, D },
            new[] { G, C, Bm, Em },
            new[] { Em, Am, C, D },
        };
        private static readonly float[] Tempos = { 64f, 60f, 62f, 66f, 58f, 63f, 61f, 59f };

        public static int MoodCount => Progressions.Length;

        // Note ranges (MIDI). Every note this composer writes is in AllNotes.
        private const int BassLow = 40, BassHigh = 52;               // E2..E3
        private const int MiddleLow = 50, MiddleHigh = 64;           // D3..E4
        private const int DayMelodyLow = 67, DayMelodyHigh = 83;     // G4..B5
        private const int NightMelodyLow = 62, NightMelodyHigh = 76; // D4..E5

        /// <summary>Every note the piano may play, low to high: the voices to prepare.</summary>
        public static readonly int[] AllNotes = BuildAllNotes();

        private static readonly double[] Durations = { 1, 1, 1.5, 2, 2, 3 };
        private static readonly int[] Steps = { -2, -1, -1, 1, 1, 2 };

        private readonly Random random;
        private int mood, pendingMood = -1;
        private int bar;
        private int chordIndex = -1;
        private Chord chord;
        private int leftPattern;
        private double melodyCursor; // beats from the start of the bar being written
        private int phraseLeft, phraseLength;
        private int melodyNote = -1;

        /// <summary>0 by day, 1 at night: lower, slower, sparser.</summary>
        public float Night { get; set; }
        /// <summary>Rain or storm: a little sparser.</summary>
        public bool Rain { get; set; }

        public PianoComposer(int seed, int mood = 0)
        {
            random = new Random(seed);
            this.mood = Wrap(mood);
        }

        public int Mood => mood;
        public int BarsWritten => bar;

        /// <summary>Takes effect at the next chord change.</summary>
        public void SetMood(int value)
        {
            int wanted = Wrap(value);
            pendingMood = wanted == mood ? -1 : wanted;
        }

        /// <summary>How busy the music is: fewer phrases at night and in rain.</summary>
        public float Density => (1f - .35f * Clamp01(Night)) * (Rain ? .85f : 1f);

        /// <summary>
        /// Writes the next bar into <paramref name="notes"/> (cleared first), in
        /// time order, and returns the seconds per beat it is played at.
        /// </summary>
        public double NextBar(List<PianoNote> notes)
        {
            notes.Clear();
            bool newChord = bar % BarsPerChord == 0;
            if (newChord)
            {
                if (pendingMood >= 0)
                {
                    mood = pendingMood;
                    pendingMood = -1;
                    chordIndex = -1;
                }
                chordIndex = (chordIndex + 1) % Progressions[mood].Length;
                chord = Progressions[mood][chordIndex];
                leftPattern = random.Next(3);
            }
            WriteLeftHand(notes, newChord);
            WriteMelody(notes);
            notes.Sort((a, b) => a.Beat.CompareTo(b.Beat));
            bar++;
            return 60.0 / (Tempos[mood] * (1f - .12f * Clamp01(Night)));
        }

        /// <summary>0 by day, 1 at night, easing over two hours at dusk and dawn.</summary>
        public static float NightFor(float hour)
        {
            hour = ((hour % 24f) + 24f) % 24f;
            if (hour >= 7f && hour <= 19f) return 0f;
            if (hour >= 21f || hour <= 5f) return 1f;
            float t = hour < 7f ? 1f - (hour - 5f) / 2f : (hour - 19f) / 2f;
            return t * t * (3f - 2f * t);
        }

        public static bool IsPentatonic(int midi) => Array.IndexOf(Pentatonic, Mod(midi)) >= 0;

        private void WriteLeftHand(List<PianoNote> notes, bool newChord)
        {
            float density = Density;
            if (newChord)
            {
                int bass = Nearest(chord.Root, (BassLow + BassHigh) / 2, BassLow, BassHigh);
                Add(notes, 0, bass, Vary(.42f, .05f), true);
                switch (leftPattern)
                {
                    case 0: // a slow open arpeggio
                        Add(notes, 1, Middle(chord.Tones[2], 55), Vary(.3f, .05f), true);
                        if (random.NextDouble() < .8 * density)
                            Add(notes, 2, Middle(chord.Tones[1], 60), Vary(.28f, .05f), true);
                        break;
                    case 1: // a soft chord, gently rolled
                        Add(notes, .08, Middle(chord.Tones[1], 55), Vary(.26f, .04f), true);
                        Add(notes, .16, Middle(chord.Tones[2], 59), Vary(.24f, .04f), true);
                        break;
                    default: // the bass, and one more tone later
                        if (random.NextDouble() < .7 * density)
                            Add(notes, 2, Middle(chord.Tones[random.Next(chord.Tones.Length)], 57),
                                Vary(.26f, .05f), true);
                        break;
                }
            }
            else if (random.NextDouble() < .75 * density)
            {
                // The chord's second bar: one or two quiet tones keep it alive.
                Add(notes, 0, Middle(chord.Tones[random.Next(chord.Tones.Length)], 58),
                    Vary(.25f, .05f), true);
                if (leftPattern == 0 && random.NextDouble() < .5 * density)
                    Add(notes, 2, Middle(chord.Tones[random.Next(chord.Tones.Length)], 54),
                        Vary(.22f, .04f), true);
            }
        }

        private void WriteMelody(List<PianoNote> notes)
        {
            bool night = Night > .5f;
            int low = night ? NightMelodyLow : DayMelodyLow;
            int high = night ? NightMelodyHigh : DayMelodyHigh;
            float density = Density;
            while (melodyCursor < BeatsPerBar)
            {
                if (phraseLeft <= 0)
                {
                    if (random.NextDouble() >= .55 * density)
                    {
                        melodyCursor += 2 + random.Next(3); // keep listening a while
                        continue;
                    }
                    phraseLength = phraseLeft = 3 + random.Next(4);
                    int near = melodyNote >= low && melodyNote <= high ? melodyNote : (low + high) / 2;
                    melodyNote = ChordToneIn(low, high, near);
                }
                else
                {
                    melodyNote = Step(melodyNote, low, high);
                }

                bool last = phraseLeft == 1;
                // Phrases come to rest on a tone of the chord under them.
                if (last) melodyNote = ChordToneIn(low, high, melodyNote);
                int position = phraseLength - phraseLeft;
                // A phrase swells a little towards its middle and ends softly.
                double arch = Math.Sin(Math.PI * (position + .5) / phraseLength);
                float velocity = Vary((float)(.34 + .1 * arch) * (last ? .85f : 1f), .04f);
                Add(notes, melodyCursor, melodyNote, velocity, false);

                melodyCursor += last ? 3 + random.Next(2) : Durations[random.Next(Durations.Length)];
                phraseLeft--;
                if (phraseLeft == 0) // a rest after each phrase, longer when it is quiet
                    melodyCursor += Math.Round((2 + random.Next(5)) / Math.Max(.4, density) * 2) / 2;
            }
            melodyCursor -= BeatsPerBar;
        }

        private int Step(int from, int low, int high)
        {
            int step = Steps[random.Next(Steps.Length)];
            int next = MovePentatonic(from, step);
            if (next < low || next > high) next = MovePentatonic(from, -step);
            if (next < low || next > high) next = ChordToneIn(low, high, from);
            return next;
        }

        private static int MovePentatonic(int midi, int steps)
        {
            int direction = Math.Sign(steps);
            for (int i = 0; i != steps; i += direction)
            {
                midi += direction;
                while (!IsPentatonic(midi)) midi += direction;
            }
            return midi;
        }

        private int ChordToneIn(int low, int high, int near)
        {
            int best = -1;
            for (int midi = low; midi <= high; midi++)
            {
                if (!IsPentatonic(midi) || !InChord(midi)) continue;
                int distance = Math.Abs(midi - near), bestDistance = Math.Abs(best - near);
                if (best < 0 || distance < bestDistance || distance == bestDistance && random.NextDouble() < .5)
                    best = midi;
            }
            return best >= 0 ? best : Nearest(Pentatonic[0], near, low, high);
        }

        private bool InChord(int midi)
        {
            foreach (int tone in chord.Tones) if (Mod(midi) == tone) return true;
            return false;
        }

        private static int Middle(int pitchClass, int near) => Nearest(pitchClass, near, MiddleLow, MiddleHigh);

        private static void Add(List<PianoNote> notes, double beat, int midi, float velocity, bool left)
        {
            foreach (PianoNote other in notes)
                if (other.Midi == midi && Math.Abs(other.Beat - beat) < .5) return; // no doubled key
            notes.Add(new PianoNote { Beat = beat, Midi = midi, Velocity = velocity, Left = left });
        }

        private float Vary(float value, float spread) =>
            Clamp01(value + (float)(random.NextDouble() * 2 - 1) * spread);

        private static int Nearest(int pitchClass, int near, int low, int high)
        {
            int best = -1;
            for (int midi = low; midi <= high; midi++)
                if (Mod(midi) == Mod(pitchClass) && (best < 0 || Math.Abs(midi - near) < Math.Abs(best - near)))
                    best = midi;
            return best;
        }

        private static int[] BuildAllNotes()
        {
            var set = new SortedSet<int>();
            foreach (Chord[] progression in Progressions)
                foreach (Chord c in progression)
                {
                    for (int midi = BassLow; midi <= BassHigh; midi++)
                        if (Mod(midi) == c.Root) set.Add(midi);
                    for (int midi = MiddleLow; midi <= MiddleHigh; midi++)
                        foreach (int tone in c.Tones)
                            if (Mod(midi) == tone) set.Add(midi);
                }
            for (int midi = NightMelodyLow; midi <= DayMelodyHigh; midi++)
                if (IsPentatonic(midi)) set.Add(midi);
            var all = new int[set.Count];
            set.CopyTo(all);
            return all;
        }

        private static int Mod(int midi) => ((midi % 12) + 12) % 12;
        private static int Wrap(int value) => ((value % Progressions.Length) + Progressions.Length) % Progressions.Length;
        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }
}
