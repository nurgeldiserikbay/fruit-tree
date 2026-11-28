using System;
using GoogleMobileAds.Api;
using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// An optional short video the player chooses to watch for garden sunshine.
    /// Same Families settings as the interstitial: child-directed, under the age
    /// of consent, G-rated, so ads are non-personalised. Loads only while
    /// AdsAccessPolicy allows ads; players who bought "remove_ads" get sunshine
    /// without a video instead.
    /// </summary>
    public sealed class AdMobRewardedProvider : MonoBehaviour
    {
        private const float RetrySeconds = 45f;
        private static AdMobRewardedProvider instance;
        private AdsAccessPolicy policy;
        private RewardedAd ad;
        private bool initializing, initialized, loading, earned, showing;
        private Action<bool> finished;

        /// <summary>True when sunshine exists at all in this build.</summary>
        public static bool Available => FruitTreeReleaseConfig.AdvertisingEnabled &&
            !string.IsNullOrEmpty(FruitTreeReleaseConfig.RewardedAdUnitId);
        /// <summary>The player bought "remove_ads": sunshine is a gift, no video.</summary>
        public static bool IsFree => instance != null && instance.policy != null && instance.policy.OwnsRemoveAds;
        public static bool IsReady => IsFree ||
            (instance != null && instance.Allowed && instance.ad != null && instance.ad.CanShowAd());
        public static event Action ReadyChanged;

        private bool Allowed => policy != null && policy.CanRequestAds;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartInGameScene()
        {
            if (!Available) return;
            var policy = FindFirstObjectByType<AdsAccessPolicy>();
            if (policy == null) return;
            instance = policy.gameObject.AddComponent<AdMobRewardedProvider>();
            instance.policy = policy;
            policy.StateChanged += instance.Sync;
            instance.Sync();
        }

        /// <summary>
        /// Shows the video (or nothing, for remove_ads owners).
        /// <paramref name="done"/> gets true only when the reward was earned.
        /// </summary>
        public static bool TryShow(Action<bool> done)
        {
            if (IsFree)
            {
                done?.Invoke(true);
                return true;
            }
            if (!IsReady || instance.showing) return false;
            instance.showing = true;
            instance.earned = false;
            instance.finished = done;
            instance.ad.Show(reward => instance.earned = true);
            return true;
        }

        private void Sync()
        {
            if (Allowed) EnsureInitialized();
            else DestroyAd();
            ReadyChanged?.Invoke();
        }

        private void EnsureInitialized()
        {
            if (initialized) { Load(); return; }
            if (initializing) return;
            initializing = true;
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            MobileAds.SetRequestConfiguration(new RequestConfiguration
            {
                TagForChildDirectedTreatment = TagForChildDirectedTreatment.True,
                TagForUnderAgeOfConsent = TagForUnderAgeOfConsent.True,
                MaxAdContentRating = MaxAdContentRating.G
            });
            // Safe to call again after the interstitial provider did.
            MobileAds.Initialize(status =>
            {
                initializing = false;
                initialized = true;
                if (Allowed) Load();
            });
        }

        private void Load()
        {
            if (!Allowed || loading || showing || (ad != null && ad.CanShowAd())) return;
            loading = true;
            RewardedAd.Load(FruitTreeReleaseConfig.RewardedAdUnitId, new AdRequest(), (loaded, error) =>
            {
                loading = false;
                if (error != null || loaded == null)
                {
                    Invoke(nameof(Load), RetrySeconds);
                    return;
                }
                if (!Allowed)
                {
                    loaded.Destroy();
                    return;
                }
                DestroyAd();
                ad = loaded;
                ad.OnAdFullScreenContentClosed += Finished;
                ad.OnAdFullScreenContentFailed += failure => Finished();
                ReadyChanged?.Invoke();
            });
        }

        private void Finished()
        {
            Action<bool> callback = finished;
            bool reward = earned;
            finished = null;
            earned = false;
            showing = false;
            DestroyAd();
            callback?.Invoke(reward);
            ReadyChanged?.Invoke();
            Load();
        }

        private void DestroyAd()
        {
            CancelInvoke(nameof(Load));
            if (ad == null) return;
            ad.Destroy();
            ad = null;
        }

        private void OnDestroy()
        {
            if (policy != null) policy.StateChanged -= Sync;
            DestroyAd();
            if (instance == this) instance = null;
        }
    }
}
