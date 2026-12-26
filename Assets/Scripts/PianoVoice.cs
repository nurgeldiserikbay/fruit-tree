using System;

namespace FruitTree
{
    /// <summary>
    /// A soft felt piano, synthesised in code: each key is a handful of slightly
    /// stretched overtones from two gently detuned strings, a quick bloom that
    /// settles into a long quiet ring, a muffled felt touch, and a small room
    /// baked in. Rendered once per key at start-up, off the main thread.
    /// Pure maths, no Unity, so it can be tested and run on any thread.
    /// </summary>
    public static class PianoVoice
    {
        public const int SampleRate = 22050;
        /// <summary>The room keeps sounding this long after the string is damped.</summary>
        public const float RoomTail = 1.6f;
        /// <summary>Loudest sample of every rendered key.</summary>
        public const float Peak = .8f;

        private const int LowKey = 40, HighKey = 83;

        /// <summary>How long the string rings before the damper falls: long low, shorter high.</summary>
        public static float RingSeconds(int midi) => 5.5f - 2.3f * Height(midi);

        public static int LengthFor(int midi) => (int)((RingSeconds(midi) + RoomTail) * SampleRate);

        public static float[] Render(int midi)
        {
            float height = Height(midi);
            int length = LengthFor(midi);
            int ring = (int)(RingSeconds(midi) * SampleRate);
            var dry = new float[length];
            var random = new Random(9173 + midi * 31);

            double fundamental = 440.0 * Math.Pow(2.0, (midi - 69) / 12.0);
            double stretch = .00025 + .00065 * height;           // string stiffness
            double detune = Math.Pow(2.0, (.35 + .3 * height) / 1200.0);
            double slow = 2.4 - 1.4 * height, fast = .3 - .12 * height;
            const double fastShare = .55;
            for (int n = 1; n <= 8; n++)
            {
                double frequency = n * fundamental * Math.Sqrt(1.0 + stretch * n * n);
                if (frequency > 7000.0) break;
                // Felt hammers: a strong fundamental and quickly fading overtones.
                double amplitude = Math.Pow(n, -1.6) * Math.Exp(-.12 * (n - 1)) /
                    (1.0 + frequency * frequency / (2600.0 * 2600.0));
                double slowDecay = Math.Exp(-1.0 / (SampleRate * slow / (1.0 + .35 * (n - 1))));
                double fastDecay = Math.Exp(-1.0 / (SampleRate * fast / (1.0 + .2 * (n - 1))));
                for (int s = 0; s < 2; s++)
                {
                    double f = frequency * (s == 0 ? detune : 1.0 / detune);
                    double step = 2.0 * Math.PI * f / SampleRate;
                    double cosStep = Math.Cos(step), sinStep = Math.Sin(step);
                    double phase = random.NextDouble() * 2.0 * Math.PI;
                    double re = Math.Cos(phase), im = Math.Sin(phase);
                    double slowLevel = amplitude * (1.0 - fastShare) * .5, fastLevel = amplitude * fastShare * .5;
                    for (int i = 0; i < ring; i++)
                    {
                        dry[i] += (float)(im * (slowLevel + fastLevel));
                        double nextRe = re * cosStep - im * sinStep;
                        im = re * sinStep + im * cosStep;
                        re = nextRe;
                        slowLevel *= slowDecay;
                        fastLevel *= fastDecay;
                    }
                }
            }

            // The felt touching the string: a short, muffled thump.
            double low1 = 0, low2 = 0, cutoff = 1.0 - Math.Exp(-2.0 * Math.PI * 700.0 / SampleRate);
            int thump = (int)(.06 * SampleRate);
            for (int i = 0; i < thump; i++)
            {
                low1 += cutoff * (random.NextDouble() * 2.0 - 1.0 - low1);
                low2 += cutoff * (low1 - low2);
                dry[i] += (float)(low2 * .5 * Math.Exp(-i / (.012 * SampleRate)));
            }

            // A soft onset, and the damper easing the string to silence.
            int attack = (int)((.006 + .004 * (1f - height)) * SampleRate);
            for (int i = 0; i < attack; i++)
                dry[i] *= (float)(.5 - .5 * Math.Cos(Math.PI * i / attack));
            int damp = (int)(.5 * SampleRate);
            for (int i = 0; i < damp; i++)
                dry[ring - damp + i] *= (float)(.5 + .5 * Math.Cos(Math.PI * i / damp));

            float[] sound = AddRoom(dry);
            int fadeOut = (int)(.35 * SampleRate);
            for (int i = 0; i < fadeOut; i++)
                sound[length - fadeOut + i] *= (float)(.5 + .5 * Math.Cos(Math.PI * i / fadeOut));

            float loudest = 0f;
            foreach (float sample in sound) loudest = Math.Max(loudest, Math.Abs(sample));
            if (loudest > 0f)
                for (int i = 0; i < sound.Length; i++) sound[i] *= Peak / loudest;
            return sound;
        }

        /// <summary>A small, warm room (six damped combs and two all-passes).</summary>
        private static float[] AddRoom(float[] dry)
        {
            int[] combLengths = { 558, 594, 639, 678, 711, 746 };
            int[] allPassLengths = { 278, 220 };
            const double roomSeconds = 2.2, damping = .3;
            var wet = new float[dry.Length];
            foreach (int delay in combLengths)
            {
                var line = new float[delay];
                double feedback = Math.Pow(10.0, -3.0 * delay / (roomSeconds * SampleRate));
                double filtered = 0;
                int index = 0;
                for (int i = 0; i < dry.Length; i++)
                {
                    float output = line[index];
                    filtered = output * (1.0 - damping) + filtered * damping;
                    line[index] = (float)(dry[i] + filtered * feedback);
                    wet[i] += output;
                    if (++index == delay) index = 0;
                }
            }
            foreach (int delay in allPassLengths)
            {
                var line = new float[delay];
                int index = 0;
                for (int i = 0; i < wet.Length; i++)
                {
                    float buffered = line[index];
                    float input = wet[i];
                    wet[i] = buffered - input;
                    line[index] = input + buffered * .5f;
                    if (++index == delay) index = 0;
                }
            }

            // Mix the room in by energy, so every key gets the same amount of it.
            double dryEnergy = 0, wetEnergy = 0;
            for (int i = 0; i < dry.Length; i++)
            {
                dryEnergy += dry[i] * (double)dry[i];
                wetEnergy += wet[i] * (double)wet[i];
            }
            float roomShare = wetEnergy > 0 ? (float)(.5 * Math.Sqrt(dryEnergy / wetEnergy)) : 0f;
            var mixed = new float[dry.Length];
            for (int i = 0; i < dry.Length; i++) mixed[i] = dry[i] + wet[i] * roomShare;
            return mixed;
        }

        private static float Height(int midi)
        {
            float t = (midi - LowKey) / (float)(HighKey - LowKey);
            return t < 0f ? 0f : t > 1f ? 1f : t;
        }
    }
}
