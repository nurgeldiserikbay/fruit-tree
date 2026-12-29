using System;
using UnityEngine;

namespace FruitTree
{
    public enum AudioChannel { Music, Nature, Effects }

    /// <summary>
    /// Player volume for music, nature (weather, birds, brook, ambience) and
    /// effects (picking, rustling leaves). Saved on the device.
    /// </summary>
    public static class AudioLevels
    {
        public const float Default = .8f;
        // The default level plays every sound at its designed loudness.
        private const float FullScale = 1f / Default;
        public static event Action Changed;

        // Every looping sound asks for its level each frame. Reading PlayerPrefs
        // goes through JNI on Android and building the key made garbage every
        // frame, so the levels are read once and kept here.
        private static readonly string[] Keys =
            { "FruitTree.Volume.Music", "FruitTree.Volume.Nature", "FruitTree.Volume.Effects" };
        private static readonly float[] Levels = { -1f, -1f, -1f };

        public static float Get(AudioChannel channel)
        {
            int index = (int)channel;
            if (Levels[index] < 0f) Levels[index] = Mathf.Clamp01(PlayerPrefs.GetFloat(Keys[index], Default));
            return Levels[index];
        }

        public static void Set(AudioChannel channel, float level)
        {
            level = Mathf.Clamp01(level);
            if (Mathf.Approximately(level, Get(channel))) return;
            Levels[(int)channel] = level;
            // No PlayerPrefs.Save() here: a slider drag calls this every frame.
            // The sound window saves once when it closes; Unity also saves on quit.
            PlayerPrefs.SetFloat(Keys[(int)channel], level);
            Changed?.Invoke();
        }

        /// <summary>Multiplier for a source's designed volume; 1 at the default level.</summary>
        public static float Gain(AudioChannel channel) => GainFor(Get(channel));

        public static float GainFor(float level)
        {
            // Squared, so the slider feels even to the ear, from silence to 1.56x.
            float scaled = Mathf.Clamp01(level) * FullScale;
            return scaled * scaled;
        }
    }
}
