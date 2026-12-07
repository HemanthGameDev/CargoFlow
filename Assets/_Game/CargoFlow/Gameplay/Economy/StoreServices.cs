using System;

namespace CargoFlow.Gameplay.Economy
{
    public enum PurchaseOutcome
    {
        Purchased,
        Cancelled,
        /// <summary>The store cannot sell anything on this build (no store connected).</summary>
        Unavailable,
        Failed
    }

    /// <summary>Real-money products. The IDs must match the Play Console once the app's ID is approved (A3).</summary>
    public static class Products
    {
        public const string RemoveAds = "remove_ads";
    }

    /// <summary>The app store's in-app purchases, seen from the game. A real store plugs in here later.</summary>
    public interface IPurchaseService
    {
        /// <summary>True once the store has answered and can sell.</summary>
        bool Ready { get; }
        /// <summary>The store's own localised price text, or null when not known.</summary>
        string PriceOf(string productId);
        void Buy(string productId, Action<PurchaseOutcome> done);
    }

    /// <summary>
    /// The store of this build: none. No billing library is in the project yet (it needs the owner's approval, the
    /// production application ID and a Play Console app), so every purchase answers Unavailable and nothing is charged.
    /// </summary>
    public sealed class OfflinePurchaseService : IPurchaseService
    {
        public bool Ready => false;
        public string PriceOf(string productId) { return null; }
        public void Buy(string productId, Action<PurchaseOutcome> done) { done?.Invoke(PurchaseOutcome.Unavailable); }
    }

    /// <summary>Ads, seen from the game. A real ad network plugs in here later.</summary>
    public interface IAdService
    {
        bool CanShowInterstitial { get; }
        /// <summary>Shows an ad between levels and calls <paramref name="closed"/> when it is gone (at once if none).</summary>
        void ShowInterstitial(Action closed);
    }

    /// <summary>The ads of this build: none. No ad SDK is in the project.</summary>
    public sealed class NoAdService : IAdService
    {
        public bool CanShowInterstitial => false;
        public void ShowInterstitial(Action closed) { closed?.Invoke(); }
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

    /// <summary>The game's way to the store and the ads; swapped for the real ones when they are approved.</summary>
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

        /// <summary>True when an ad may be shown: the player has not removed them and an ad is ready.</summary>
        public static bool MayShowAd => !Entitlements.AdsRemoved && Ads.CanShowInterstitial;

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
