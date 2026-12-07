using CargoFlow.Gameplay.Economy;

namespace CargoFlow.Monetization
{
    /// <summary>One set of AdMob identifiers: the Android App ID and the ad unit of every placement.</summary>
    public sealed class AdConfig
    {
        public AdConfig(string name, string androidAppId, string interstitial, string rewardedUndo, string rewardedDoubleCoins)
        {
            Name = name;
            AndroidAppId = androidAppId;
            Interstitial = interstitial;
            RewardedUndo = rewardedUndo;
            RewardedDoubleCoins = rewardedDoubleCoins;
        }

        public string Name { get; }
        public string AndroidAppId { get; }
        /// <summary>Between levels, after an eligible completed level (paced by <see cref="AdPacing"/>).</summary>
        public string Interstitial { get; }
        /// <summary>Only for the +1 UNDO offer.</summary>
        public string RewardedUndo { get; }
        /// <summary>Only for the x2 COINS offer.</summary>
        public string RewardedDoubleCoins { get; }

        /// <summary>The rewarded unit of one offer. Each offer has its own unit and never borrows the other's.</summary>
        public string RewardedUnit(RewardedOffer offer)
        {
            return offer == RewardedOffer.ExtraUndo ? RewardedUndo : RewardedDoubleCoins;
        }

        /// <summary>True when every identifier is one of Google's published test identifiers.</summary>
        public bool IsTest =>
            AndroidAppId.StartsWith(AdUnits.TestPublisher) && Interstitial.StartsWith(AdUnits.TestPublisher) &&
            RewardedUndo.StartsWith(AdUnits.TestPublisher) && RewardedDoubleCoins.StartsWith(AdUnits.TestPublisher);
    }

    /// <summary>
    /// The AdMob identifiers, kept as two separate sets.
    ///
    /// <see cref="Development"/>: Google's published TEST identifiers. They always serve test ads and can never earn money
    /// or get the account in trouble. Used in the Editor, in every Development Build, and in any build with the scripting
    /// define <see cref="ForceTestDefine"/> (for testing a release build on the owner's own phone).
    ///
    /// <see cref="Production"/>: the owner's CargoFlow app and ad units in their AdMob account (created 2026-12-07). Used
    /// only by release (non-development) builds. Never tap live ads on your own phone; use a test build or register the
    /// phone as a test device in AdMob.
    ///
    /// The App ID goes into the Android manifest at build time: <c>CF_AdMobBuildConfig</c> (Editor) writes the matching
    /// set's App ID into the plugin settings before the plugin builds the manifest. Ad unit and App IDs are public
    /// identifiers that ship inside the app, not secrets.
    /// Test IDs: https://developers.google.com/admob/android/test-ads and /unity/test-ads (read 2026-12-07).
    /// </summary>
    public static class AdUnits
    {
        public const string TestPublisher = "ca-app-pub-3940256099942544";
        public const string ProductionPublisher = "ca-app-pub-9179665325040324";

        /// <summary>Scripting define that makes even a release build use the test set.</summary>
        public const string ForceTestDefine = "CARGOFLOW_TEST_ADS";

        public static readonly AdConfig Development = new AdConfig("Development (Google test IDs)",
            TestPublisher + "~3347511713",   // Google's sample Android App ID
            TestPublisher + "/1033173712",   // test interstitial
            TestPublisher + "/5224354917",   // test rewarded (+1 UNDO)
            TestPublisher + "/5224354917");  // test rewarded (x2 COINS): Google publishes one rewarded test unit

        public static readonly AdConfig Production = new AdConfig("Production (CargoFlow AdMob)",
            ProductionPublisher + "~3151563789",   // CargoFlow Android app
            ProductionPublisher + "/4351422828",   // interstitial: between levels
            ProductionPublisher + "/6834115937",   // CargoFlow_Rewarded: +1 UNDO
            ProductionPublisher + "/4016380905");  // rewarded: x2 COINS

        /// <summary>The set a build of this kind uses.</summary>
        public static AdConfig For(bool developmentBuild, bool forceTest)
        {
            return developmentBuild || forceTest ? Development : Production;
        }

        /// <summary>The set this running build uses (the Editor counts as development).</summary>
        public static AdConfig Active => For(UnityEngine.Debug.isDebugBuild, ForcedTest);

        public static bool ForcedTest
        {
            get
            {
#if CARGOFLOW_TEST_ADS
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>True while the running build serves Google's test ads.</summary>
        public static bool UsingTestUnits => Active.IsTest;
    }
}
