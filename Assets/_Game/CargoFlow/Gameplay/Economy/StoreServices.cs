using System;

namespace CargoFlow.Gameplay.Economy
{
    public enum PurchaseOutcome
    {
        Purchased,
        Cancelled,
        /// <summary>The store cannot sell anything on this build (no store connected).</summary>
        Unavailable,
        Failed,
        /// <summary>The store took the order but the payment has not cleared yet (e.g. cash at a shop); the product
        /// arrives by itself once the store confirms it.</summary>
        Pending
    }

    /// <summary>Real-money products. Each ID must match a product created in the Play Console (not done yet).</summary>
    public static class Products
    {
        public const string RemoveAds = "remove_ads";
    }

    /// <summary>The app store's in-app purchases, seen from the game. The Android build plugs Unity IAP in here
    /// (CargoFlow.Monetization); every other build keeps <see cref="OfflinePurchaseService"/>.</summary>
    public interface IPurchaseService
    {
        /// <summary>True once the store has answered and can sell.</summary>
        bool Ready { get; }
        /// <summary>The store's own localised price text, or null when not known.</summary>
        string PriceOf(string productId);
        void Buy(string productId, Action<PurchaseOutcome> done);
    }

    /// <summary>
    /// No store: the Web build, the Editor's tests, and the Android build until the store connects. Every purchase
    /// answers Unavailable and nothing is charged.
    /// </summary>
    public sealed class OfflinePurchaseService : IPurchaseService
    {
        public bool Ready => false;
        public string PriceOf(string productId) { return null; }
        public void Buy(string productId, Action<PurchaseOutcome> done) { done?.Invoke(PurchaseOutcome.Unavailable); }
    }

    /// <summary>
    /// The optional "watch an ad for a reward" offers. Each has its own rewarded ad unit (CargoFlow.Monetization.AdUnits),
    /// so one offer never uses the other's ad.
    /// </summary>
    public enum RewardedOffer
    {
        /// <summary>One more undo for this plan (Chapter 3 rules), offered on UNDO once none are left.</summary>
        ExtraUndo = 0,
        /// <summary>Double the coins of a win, offered on the coin reward popup.</summary>
        DoubleCoins = 1
    }

    /// <summary>
    /// Ads, seen from the game. The Android build plugs Google Mobile Ads in here (CargoFlow.Monetization), only after
    /// the consent check says ads may be requested; every other build keeps <see cref="NoAdService"/>.
    /// </summary>
    public interface IAdService
    {
        bool CanShowInterstitial { get; }
        /// <summary>Shows an ad between levels and calls <paramref name="closed"/> when it is gone (at once if none).</summary>
        void ShowInterstitial(Action closed);

        /// <summary>True when the rewarded ad of this offer is loaded and may be shown.</summary>
        bool CanShowRewarded(RewardedOffer offer);
        /// <summary>
        /// Shows the rewarded ad of this offer, which the player asked for. <paramref name="done"/> is true only when the
        /// ad network confirmed the reward was earned (its reward callback), never because the ad merely opened or closed.
        /// </summary>
        void ShowRewarded(RewardedOffer offer, Action<bool> done);

        /// <summary>True when the privacy rules of the player's region ask for a way to change their ad choices.</summary>
        bool PrivacyOptionsRequired { get; }
        void ShowPrivacyOptions(Action done);
    }

    /// <summary>No ads: the Web build, the Editor's tests, and the Android build until consent and loading finish.</summary>
    public sealed class NoAdService : IAdService
    {
        public bool CanShowInterstitial => false;
        public void ShowInterstitial(Action closed) { closed?.Invoke(); }
        public bool CanShowRewarded(RewardedOffer offer) { return false; }
        public void ShowRewarded(RewardedOffer offer, Action<bool> done) { done?.Invoke(false); }
        public bool PrivacyOptionsRequired => false;
        public void ShowPrivacyOptions(Action done) { done?.Invoke(); }
    }

    /// <summary>
    /// When an ad between levels is allowed. Never in chapter 1 or on a lesson level, never before the player has played
    /// a few minutes, and at most one every few wins and few minutes. Only ever asked at a natural break (leaving the
    /// win card), never while a level is being planned or run.
    /// </summary>
    public sealed class AdPacing
    {
        public const int WinsBetween = 3;
        public const float SecondsBetween = 180f;
        public const float GraceSeconds = 240f;

        private int _winsSince;
        private float? _lastShown;

        public int WinsSince => _winsSince;

        public void NoteWin() { _winsSince++; }

        public bool InterstitialDue(int chapter, bool lessonLevel, float now)
        {
            if (chapter < 2 || lessonLevel) return false;
            if (_winsSince < WinsBetween || now < GraceSeconds) return false;
            return !_lastShown.HasValue || now - _lastShown.Value >= SecondsBetween;
        }

        public void NoteShown(float now)
        {
            _winsSince = 0;
            _lastShown = now;
        }
    }

    /// <summary>What the player has bought with real money, kept with the wallet.</summary>
    public static class Entitlements
    {
        public const string AdsRemovedKey = "cf.ent.noads";

        public static bool AdsRemoved => Wallet.Store.GetInt(AdsRemovedKey, 0) == 1;

        /// <summary>Records a completed purchase. Only a purchase the store confirmed may call this.</summary>
        public static void Grant(string productId)
        {
            if (productId != Products.RemoveAds) return;
            Wallet.Store.SetInt(AdsRemovedKey, 1);
            Wallet.Store.Save();
        }
    }

    /// <summary>The game's way to the store and the ads. CargoFlow.Monetization swaps in the real ones on Android.</summary>
    public static class StoreServices
    {
        private static IPurchaseService _purchases;
        private static IAdService _ads;

        public static IPurchaseService Purchases
        {
            get => _purchases ?? (_purchases = new OfflinePurchaseService());
            set => _purchases = value;
        }

        public static IAdService Ads
        {
            get => _ads ?? (_ads = new NoAdService());
            set => _ads = value;
        }

        public static AdPacing Pacing { get; set; } = new AdPacing();

        /// <summary>True while an ad covers the game (the planning clock waits).</summary>
        public static bool AdShowing { get; private set; }

        /// <summary>True when an ad may be shown: the player has not removed them and an ad is ready.</summary>
        public static bool MayShowAd => !Entitlements.AdsRemoved && Ads.CanShowInterstitial;

        /// <summary>
        /// True when an optional "watch an ad for a reward" offer may be made. Remove Ads takes away the ads the game
        /// shows by itself; ads the player chooses to watch for a reward stay available to everyone.
        /// </summary>
        public static bool CanOfferRewarded(RewardedOffer offer) { return Ads.CanShowRewarded(offer); }

        /// <summary>Shows the offer's ad the player asked for; <paramref name="done"/> is true only when the reward was earned.</summary>
        public static void ShowRewarded(RewardedOffer offer, Action<bool> done)
        {
            if (!Ads.CanShowRewarded(offer))
            {
                done?.Invoke(false);
                return;
            }
            AdShowing = true;
            Ads.ShowRewarded(offer, earned =>
            {
                AdShowing = false;
                done?.Invoke(earned);
            });
        }

        /// <summary>
        /// Leaving a won level: shows an ad first if one is due (<see cref="AdPacing"/>), then calls <paramref name="go"/>.
        /// </summary>
        public static void BetweenLevels(int chapter, bool lessonLevel, float now, Action go)
        {
            if (!MayShowAd || !Pacing.InterstitialDue(chapter, lessonLevel, now))
            {
                go?.Invoke();
                return;
            }
            Pacing.NoteShown(now);
            AdShowing = true;
            Ads.ShowInterstitial(() =>
            {
                AdShowing = false;
                go?.Invoke();
            });
        }

        /// <summary>Buys Remove Ads; grants it only when the store confirms the purchase.</summary>
        public static void BuyRemoveAds(Action<PurchaseOutcome> done)
        {
            if (Entitlements.AdsRemoved)
            {
                done?.Invoke(PurchaseOutcome.Purchased);
                return;
            }
            Purchases.Buy(Products.RemoveAds, outcome =>
            {
                if (outcome == PurchaseOutcome.Purchased) Entitlements.Grant(Products.RemoveAds);
                done?.Invoke(outcome);
            });
        }
    }
}
