using System;
using CargoFlow.Gameplay.Economy;
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

namespace CargoFlow.Monetization
{
    /// <summary>
    /// Google Mobile Ads behind the game's <see cref="IAdService"/>.
    ///
    /// Order, as Google asks: (1) the UMP consent check (Update, then the consent form if the region needs one),
    /// (2) only once <see cref="ConsentInformation.CanRequestAds"/> says so (straight after the update when consent is
    /// already sufficient, else after the form), the request configuration and <see cref="MobileAds.Initialize"/>,
    /// (3) then loading. Nothing is requested before consent allows it.
    ///
    /// The game is for everyone, children included, so every request gets child age treatment
    /// (<see cref="AgeRestrictedTreatment.Child"/>, which replaces the child-directed and under-age-of-consent tags in
    /// plugin 11.x) and is rated G at most; the consent check is tagged under the age of consent. With these tags Google serves only non-personalised,
    /// family-safe ads. No banners. Interstitials are shown only where the game asks (between levels, paced by
    /// <see cref="AdPacing"/>); rewarded ads only when the player taps an offer, each offer from its own ad unit.
    /// Which identifiers are used (Google's test set or the production set) is <see cref="AdUnits.Active"/>.
    /// </summary>
    public sealed class AdMobAdService : IAdService
    {
        private InterstitialAd _interstitial;
        private bool _started, _consentChecked, _initialized, _loadingInterstitial;
        private int _interstitialFailures;

        /// <summary>True once the SDK is initialised (consent allowed ads).</summary>
        public bool Initialized => _initialized;

        public void Start()
        {
            if (_started) return;
            _started = true;
            MainThread.Ensure();
            // the plugin hands UMP callbacks to its own main-thread executor; it must be running before the consent
            // check, or the answer waits in its queue for ever. Ad events are brought to the main thread by MainThread.
            MobileAdsEventExecutor.Initialize();

            var parameters = new ConsentRequestParameters { TagForUnderAgeOfConsent = true };
            ConsentInformation.Update(parameters, updateError => MainThread.Post(() =>
            {
                _consentChecked = true;
                if (updateError != null) Debug.LogWarning("[Ads] Consent info update failed: " + updateError.Message);
                // consent already sufficient (not required here, or given in an earlier session): start now, as Google
                // advises, while the form below is checked; the SDK is initialised once either way
                if (ConsentInformation.CanRequestAds()) InitializeAds();
                ConsentForm.LoadAndShowConsentFormIfRequired(formError => MainThread.Post(() =>
                {
                    if (formError != null) Debug.LogWarning("[Ads] Consent form: " + formError.Message);
                    if (ConsentInformation.CanRequestAds()) InitializeAds();
                    else if (!_initialized) Debug.Log("[Ads] Consent does not allow ad requests; no ads this session.");
                }));
            }));
        }

        private void InitializeAds()
        {
            if (_initialized) return;
            // must be set before Initialize, and before any request
            MobileAds.SetRequestConfiguration(new RequestConfiguration
            {
                // child age treatment (replaces the deprecated child-directed and under-age-of-consent tags; 11.x)
                AgeRestrictedTreatment = AgeRestrictedTreatment.Child,
                MaxAdContentRating = MaxAdContentRating.G
            });
            MobileAds.Initialize(status => MainThread.Post(() =>
            {
                _initialized = true;
                Debug.Log("[Ads] Google Mobile Ads ready: " + AdUnits.Active.Name + ".");
                LoadInterstitial();
                LoadRewarded(RewardedOffer.ExtraUndo);
                LoadRewarded(RewardedOffer.DoubleCoins);
            }));
        }

        // ---------- interstitial: between levels only ----------

        public bool CanShowInterstitial => _interstitial != null && _interstitial.CanShowAd();

        public void ShowInterstitial(Action closed)
        {
            if (!CanShowInterstitial)
            {
                closed?.Invoke();
                return;
            }
            InterstitialAd ad = _interstitial;
            _interstitial = null;
            bool finished = false;
            void Finish()
            {
                if (finished) return;
                finished = true;
                ad.Destroy();
                closed?.Invoke();
                LoadInterstitial();
            }
            ad.OnAdFullScreenContentClosed += () => MainThread.Post(Finish);
            ad.OnAdFullScreenContentFailed += error => MainThread.Post(Finish);
            ad.Show();
        }

        private void LoadInterstitial()
        {
            if (!_initialized || _loadingInterstitial || _interstitial != null) return;
            _loadingInterstitial = true;
            InterstitialAd.Load(AdUnits.Active.Interstitial, new AdRequest(), (ad, error) => MainThread.Post(() =>
            {
                _loadingInterstitial = false;
                if (error != null || ad == null)
                {
                    MainThread.After(RetryDelay(++_interstitialFailures), LoadInterstitial);
                    return;
                }
                _interstitialFailures = 0;
                _interstitial = ad;
            }));
        }

        // ---------- rewarded: only when the player asks; one ad unit per offer ----------

        // One loaded ad per offer, each from its own unit (AdUnits): the +1 UNDO ad never serves the x2 COINS offer.
        private sealed class RewardedSlot
        {
            public RewardedAd Ad;
            public bool Loading;
            public int Failures;
        }

        private readonly RewardedSlot[] _rewarded = { new RewardedSlot(), new RewardedSlot() };

        private RewardedSlot Slot(RewardedOffer offer) { return _rewarded[(int)offer]; }

        public bool CanShowRewarded(RewardedOffer offer)
        {
            RewardedSlot slot = Slot(offer);
            return slot.Ad != null && slot.Ad.CanShowAd();
        }

        /// <summary>
        /// Shows the offer's ad. The reward is earned only in Google's reward callback (OnUserEarnedReward, the action
        /// passed to <see cref="RewardedAd.Show"/>); closing the ad, or the ad failing to show, never earns it. Google sends
        /// the reward before the ad is dismissed, and both are queued to the main thread in that order, so the answer is
        /// given once, when the ad is gone.
        /// </summary>
        public void ShowRewarded(RewardedOffer offer, Action<bool> done)
        {
            if (!CanShowRewarded(offer))
            {
                done?.Invoke(false);
                return;
            }
            RewardedSlot slot = Slot(offer);
            RewardedAd ad = slot.Ad;
            slot.Ad = null;
            bool earned = false, finished = false;
            void Finish()
            {
                if (finished) return;
                finished = true;
                ad.Destroy();
                done?.Invoke(earned);
                LoadRewarded(offer);
            }
            ad.OnAdFullScreenContentClosed += () => MainThread.Post(Finish);
            ad.OnAdFullScreenContentFailed += error => MainThread.Post(Finish);
            ad.Show(reward => MainThread.Post(() =>
            {
                if (!finished) earned = true; // only Google's reward callback grants anything
            }));
        }

        private void LoadRewarded(RewardedOffer offer)
        {
            RewardedSlot slot = Slot(offer);
            if (!_initialized || slot.Loading || slot.Ad != null) return;
            slot.Loading = true;
            RewardedAd.Load(AdUnits.Active.RewardedUnit(offer), new AdRequest(), (ad, error) => MainThread.Post(() =>
            {
                slot.Loading = false;
                if (error != null || ad == null)
                {
                    MainThread.After(RetryDelay(++slot.Failures), () => LoadRewarded(offer));
                    return;
                }
                slot.Failures = 0;
                slot.Ad = ad;
            }));
        }

        // ---------- privacy ----------

        public bool PrivacyOptionsRequired =>
            _consentChecked && ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;

        public void ShowPrivacyOptions(Action done)
        {
            ConsentForm.ShowPrivacyOptionsForm(error => MainThread.Post(() =>
            {
                if (error != null) Debug.LogWarning("[Ads] Privacy options: " + error.Message);
                done?.Invoke();
            }));
        }

        /// <summary>Waits longer after each failed load: 10 s, 20 s, 40 s … up to 5 minutes.</summary>
        public static float RetryDelay(int failures)
        {
            return Mathf.Min(300f, 10f * Mathf.Pow(2f, Mathf.Clamp(failures - 1, 0, 8)));
        }
    }
}
