using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// A light tick under the finger as a fruit comes off. Uses the view's own
    /// haptic feedback, so it needs no VIBRATE permission and follows the
    /// phone's "touch feedback" setting; the player can also turn it off here.
    /// </summary>
    public static class Haptics
    {
        public const string PrefKey = "FruitTree.Haptics";
        // HapticFeedbackConstants.CONTEXT_CLICK: the light "tick" effect, not a buzz.
        private const int ContextClick = 6;
        // Fast picking never turns into a continuous rattle.
        public const float MinimumGap = .045f;
        private static float lastTick = -1f;

        public static bool Enabled => PlayerPrefs.GetInt(PrefKey, 1) == 1;

        public static void SetEnabled(bool on)
        {
            PlayerPrefs.SetInt(PrefKey, on ? 1 : 0);
            PlayerPrefs.Save();
            if (on) Tick();
        }

        /// <summary>True when a tick at this moment would be felt as a separate one.</summary>
        public static bool IsDue(float now, float last) => last < 0f || now - last >= MinimumGap;

        public static void Tick()
        {
            if (!Enabled) return;
            float now = Time.unscaledTime;
            if (!IsDue(now, lastTick)) return;
            lastTick = now;
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidTick();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject activity, view;
        private static AndroidJavaRunnable pulse;
        private static bool broken;

        private static void AndroidTick()
        {
            if (broken) return;
            try
            {
                if (activity == null)
                {
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                        activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    pulse = Pulse;
                }
                activity.Call("runOnUiThread", pulse);
            }
            catch (System.Exception error)
            {
                broken = true; // never retry a failing bridge on every pick
                Debug.LogWarning("Fruit Tree: haptics unavailable. " + error.Message);
            }
        }

        private static void Pulse()
        {
            try
            {
                if (view == null)
                    using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                        view = window.Call<AndroidJavaObject>("getDecorView");
                view.Call<bool>("performHapticFeedback", ContextClick);
            }
            catch (System.Exception) { broken = true; }
        }
#endif
    }
}
