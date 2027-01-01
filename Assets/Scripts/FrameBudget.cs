using System;
using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// Keeps the game smooth on phones nobody could test. When a phone cannot
    /// hold its frame rate for ten seconds, the picture gets one notch lighter,
    /// the loss that shows least first:
    /// <list type="number">
    /// <item>the contact shade (SSAO) goes: it draws the whole scene a second time for its normals;</item>
    /// <item>the 3D view is drawn a little smaller (short side 960 to 840);</item>
    /// <item>half the grass;</item>
    /// <item>the film light drops from HDR to the colour grade;</item>
    /// <item>the 3D view is drawn at 720.</item>
    /// </list>
    /// It never goes back up in a session, so the picture never pumps. The
    /// notch is remembered, so the next launch starts smooth; a new version of
    /// the game or a change of GRAPHICS starts from the full picture again.
    /// Phones only: the editor and computers always draw the full picture.
    /// Nothing is ever shown to the player.
    /// </summary>
    public static class FrameBudget
    {
        /// <summary>How many notches the picture can lose.</summary>
        public const int Steps = 5;
        /// <summary>A phone is too slow when its frames take this much longer than the target on average (60 fps: under 48).</summary>
        public const float SlowFactor = 1.25f;
        /// <summary>Short side of the 3D view from the second notch, and from the last.</summary>
        public const int LighterShortSide = 840, LightestShortSide = 720;

        private const string LevelKey = "FruitTree.FrameBudget", VersionKey = "FruitTree.FrameBudget.Version";
        private static int? forced;
        private static int stored = -1;

        /// <summary>Raised when the picture loses a notch or starts over.</summary>
        public static event Action Changed;

        /// <summary>Tests and previews pick the notch; null follows the phone.</summary>
        public static int? Override
        {
            get => forced;
            set
            {
                forced = value;
                Changed?.Invoke();
            }
        }

        /// <summary>How many notches lighter the picture is now (0 = as chosen).</summary>
        public static int Level => forced ?? (Application.isMobilePlatform ? Stored : 0);

        private static int Stored
        {
            get
            {
                if (stored < 0)
                    stored = Remembered(PlayerPrefs.GetInt(LevelKey, 0), PlayerPrefs.GetString(VersionKey, ""),
                        Application.version);
                return stored;
            }
        }

        /// <summary>The remembered notch, if this version of the game learned it.</summary>
        public static int Remembered(int level, string learnedBy, string version) =>
            learnedBy == version ? Mathf.Clamp(level, 0, Steps) : 0;

        /// <summary>The short side to draw the 3D view at, for the one the settings ask for.</summary>
        public static int ShortSide(int wanted, int level) =>
            level >= 5 ? Mathf.Min(wanted, LightestShortSide) : level >= 2 ? Mathf.Min(wanted, LighterShortSide) : wanted;

        public static int ShortSide(int wanted) => ShortSide(wanted, Level);

        /// <summary>Whether the contact shade (SSAO) may run.</summary>
        public static bool ContactShade(int level) => level < 1;

        public static bool ContactShadeAllowed => ContactShade(Level);

        /// <summary>The share of the grass that grows.</summary>
        public static float GrassShare(int level) => level >= 3 ? .5f : 1f;

        public static float GrassAllowed => GrassShare(Level);

        /// <summary>The film light a phone may draw at a notch.</summary>
        public static FilmQuality Cap(FilmQuality wanted, int level) =>
            level >= 4 && wanted == FilmQuality.Full ? FilmQuality.Colour : wanted;

        public static FilmQuality Cap(FilmQuality wanted) => Cap(wanted, Level);

        /// <summary>Whether frames averaging this long miss a target frame rate.</summary>
        public static bool Slow(float meanFrameSeconds, int targetFps) =>
            targetFps > 0 && meanFrameSeconds > SlowFactor / targetFps;

        /// <summary>One notch lighter, remembered for the next launch.</summary>
        public static void StepDown()
        {
            if (Level >= Steps) return;
            stored = Level + 1;
            PlayerPrefs.SetInt(LevelKey, stored);
            PlayerPrefs.SetString(VersionKey, Application.version);
            PlayerPrefs.Save();
            Debug.Log("[FrameBudget] lighter picture, notch " + stored + " of " + Steps);
            Changed?.Invoke();
        }

        /// <summary>Back to the full picture (the player changed GRAPHICS).</summary>
        public static void StartOver()
        {
            bool was = Stored > 0;
            stored = 0;
            PlayerPrefs.SetInt(LevelKey, 0);
            PlayerPrefs.SetString(VersionKey, Application.version);
            PlayerPrefs.Save();
            if (was) Changed?.Invoke();
        }

        /// <summary>
        /// Watches frame times in windows of a few seconds. It waits after a
        /// start, a resume or a new notch, ignores hitches (loading, an ad
        /// closing) and the sleep timer's slow frames, and only calls a phone
        /// slow when two windows in a row miss the target.
        /// </summary>
        public sealed class Watch
        {
            public const float WindowSeconds = 5f, SettleSeconds = 6f, HitchSeconds = .25f;
            /// <summary>Below this target the game is resting (sleep timer), not playing.</summary>
            public const int RestingFps = 24;

            private float wait, seconds;
            private int frames, slowWindows;

            public Watch(float settle = 10f) => Restart(settle);

            /// <summary>Waits this long before measuring again.</summary>
            public void Restart(float settle = SettleSeconds)
            {
                wait = settle;
                seconds = 0f;
                frames = 0;
                slowWindows = 0;
            }

            /// <summary>Counts one frame; true when the phone has been too slow long enough.</summary>
            public bool Tick(float frameSeconds, int targetFps)
            {
                if (targetFps <= 0) targetFps = 60;
                if (targetFps < RestingFps) { Restart(); return false; }
                if (frameSeconds <= 0f || frameSeconds > HitchSeconds) return false;
                if (wait > 0f) { wait -= frameSeconds; return false; }
                seconds += frameSeconds;
                frames++;
                if (seconds < WindowSeconds) return false;
                bool slow = Slow(seconds / frames, targetFps);
                seconds = 0f;
                frames = 0;
                slowWindows = slow ? slowWindows + 1 : 0;
                if (slowWindows < 2) return false;
                Restart();
                return true;
            }
        }
    }
}
