using UnityEngine;
using UnityEngine.UI;

namespace FruitTree
{
    /// <summary>
    /// Calm panel sleep timer: the orchard keeps the phone awake for 15, 30 or
    /// 60 minutes, then sound and light fade out over the last minute and the
    /// phone may lock as usual. Any touch, Back or returning to the app wakes
    /// everything at once. Never saved: a new session starts without a timer.
    /// </summary>
    public sealed class SleepTimer : MonoBehaviour
    {
        public static readonly int[] Choices = { 0, 15, 30, 60 };
        public const float FadeSeconds = 60f, AsleepDarkness = .9f, WakeSeconds = .6f;
        private const int AsleepFrameRate = 10;

        private static SleepTimer instance;
        private Image veil;
        private float darkness, wakeFade;
        private int savedFrameRate, savedSleepTimeout;
        private bool holdingAwake, frameRateLowered, touchHeld;

        /// <summary>Seconds left; zero when the timer is off.</summary>
        public static float Remaining { get; private set; }
        public static int ChosenMinutes { get; private set; }
        public static bool Running => Remaining > 0f;
        public static bool Asleep { get; private set; }

        /// <summary>0 while the timer runs, rising to 1 across the final minute.</summary>
        public static float FadeAt(float remainingSeconds)
        {
            if (remainingSeconds >= FadeSeconds) return 0f;
            return Mathf.SmoothStep(0f, 1f, 1f - Mathf.Max(0f, remainingSeconds) / FadeSeconds);
        }

        /// <summary>"25:04" style countdown for the panel.</summary>
        public static string Format(float seconds)
        {
            int total = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return (total / 60) + ":" + (total % 60).ToString("00");
        }

        public static void Set(int minutes)
        {
            Ensure();
            instance.Wake();
            ChosenMinutes = minutes > 0 ? minutes : 0;
            Remaining = ChosenMinutes * 60f;
            instance.HoldAwake(Running);
        }

        /// <summary>Back while the screen is dim only wakes it.</summary>
        public static bool ConsumeBack()
        {
            if (instance == null || (!Asleep && instance.darkness <= 0f)) return false;
            instance.Wake();
            return true;
        }

        private static void Ensure()
        {
            if (instance != null) return;
            var go = new GameObject("Sleep Timer");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SleepTimer>();
        }

        private void Update()
        {
            float delta = Time.unscaledDeltaTime;
            bool touching = Input.touchCount > 0 || Input.anyKey;
            if (Running)
            {
                // While the fade has begun, a touch means the player is still here.
                if (touching && darkness > 0f) { Wake(); touchHeld = true; }
                else
                {
                    Remaining = Mathf.Max(0f, Remaining - delta);
                    darkness = FadeAt(Remaining) * AsleepDarkness;
                    if (Remaining <= 0f) FallAsleep();
                }
            }
            else if (Asleep && touching)
            {
                Wake();
                touchHeld = true;
            }
            else if (!Asleep && darkness > 0f)
            {
                // Waking: the veil keeps catching the waking touch until it lifts,
                // so that touch cannot press a button or pick a fruit.
                if (touching) touchHeld = true;
                else if (touchHeld) touchHeld = false;
                else darkness = Mathf.Max(0f, darkness - delta / WakeSeconds * AsleepDarkness);
            }
            if (Running || Asleep) AudioListener.volume = 1f - darkness / AsleepDarkness;
            ShowVeil();
        }

        private void FallAsleep()
        {
            Remaining = 0f;
            ChosenMinutes = 0;
            Asleep = true;
            darkness = AsleepDarkness;
            AudioListener.volume = 0f;
            // Let the phone lock by its own setting, and spend little until then.
            HoldAwake(false);
            savedFrameRate = Application.targetFrameRate;
            Application.targetFrameRate = AsleepFrameRate;
            frameRateLowered = true;
        }

        private void Wake()
        {
            if (Running && darkness > 0f)
            {
                Remaining = 0f;
                ChosenMinutes = 0;
                HoldAwake(false);
            }
            Asleep = false;
            AudioListener.volume = 1f;
            if (frameRateLowered)
            {
                Application.targetFrameRate = savedFrameRate;
                frameRateLowered = false;
            }
        }

        private void HoldAwake(bool on)
        {
            if (on == holdingAwake) return;
            holdingAwake = on;
            if (on)
            {
                savedSleepTimeout = Screen.sleepTimeout;
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
            }
            else Screen.sleepTimeout = savedSleepTimeout;
        }

        private void OnApplicationPause(bool paused)
        {
            // Coming back to a dark, silent orchard would look broken.
            if (!paused && Asleep)
            {
                Wake();
                darkness = 0f;
            }
        }

        private void ShowVeil()
        {
            if (darkness <= 0f)
            {
                if (veil != null && veil.enabled) veil.enabled = false;
                return;
            }
            if (veil == null) veil = BuildVeil();
            veil.enabled = true;
            veil.color = new Color(0f, 0f, 0f, darkness);
        }

        private Image BuildVeil()
        {
            var canvasObject = new GameObject("Sleep Veil", typeof(Canvas), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var go = new GameObject("Veil", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(canvasObject.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = go.GetComponent<Image>();
            // Catches taps while dim, so waking never picks fruit or presses a button.
            image.raycastTarget = true;
            return image;
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            if (Asleep || Running) AudioListener.volume = 1f;
            HoldAwake(false);
            if (frameRateLowered) Application.targetFrameRate = savedFrameRate;
            Remaining = 0f;
            ChosenMinutes = 0;
            Asleep = false;
            instance = null;
        }
    }
}
