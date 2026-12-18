using System.IO;
using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Gameplay.Economy;
using CargoFlow.Gameplay.UI;
using CargoFlow.Monetization;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Purchasing;

namespace CargoFlow.Tests
{
    /// <summary>
    /// The ads and store rules: when an ad may come, that rewards are only given when earned, the coin purse, and that
    /// the Android-only store/ads code stays out of other builds and uses Google's test IDs. No SDK is started here.
    /// </summary>
    public class MonetizationTests
    {
        private ISaveStore _before;

        [SetUp]
        public void UseMemory()
        {
            _before = Wallet.Store;
            Wallet.Store = new MemoryStore();
            StoreServices.Pacing = new AdPacing();
        }

        [TearDown]
        public void Restore()
        {
            Wallet.Store = _before;
            StoreServices.Purchases = null;
            StoreServices.Ads = null;
            StoreServices.Pacing = new AdPacing();
        }

        private sealed class FakeAds : IAdService
        {
            public bool Interstitial = true, Rewarded = true, Earn = true;
            /// <summary>Only this offer's ad is ready, when set.</summary>
            public RewardedOffer? OnlyOffer;
            public int Interstitials, RewardedShown;
            public RewardedOffer? LastOffer;
            public bool ShowingSeen;
            public bool CanShowInterstitial => Interstitial;
            public void ShowInterstitial(System.Action closed) { Interstitials++; ShowingSeen = StoreServices.AdShowing; closed(); }
            public bool CanShowRewarded(RewardedOffer offer) { return Rewarded && (!OnlyOffer.HasValue || OnlyOffer.Value == offer); }
            public void ShowRewarded(RewardedOffer offer, System.Action<bool> done)
            {
                RewardedShown++;
                LastOffer = offer;
                ShowingSeen = StoreServices.AdShowing;
                done(Earn);
            }
            public bool PrivacyOptionsRequired => false;
            public void ShowPrivacyOptions(System.Action done) { done(); }
        }

        // ---------- pacing ----------

        private static AdPacing Won(int wins)
        {
            var pacing = new AdPacing();
            for (int i = 0; i < wins; i++) pacing.NoteWin();
            return pacing;
        }

        [Test]
        public void Pacing_NeverInChapterOne_OrOnALesson()
        {
            AdPacing pacing = Won(10);
            Assert.IsFalse(pacing.InterstitialDue(1, false, 10000f));
            Assert.IsFalse(pacing.InterstitialDue(2, true, 10000f));
            Assert.IsTrue(pacing.InterstitialDue(2, false, 10000f));
        }

        [Test]
        public void Pacing_WaitsForSeveralWins_AndAFewMinutesOfPlay()
        {
            Assert.IsFalse(Won(AdPacing.WinsBetween - 1).InterstitialDue(3, false, 10000f));
            Assert.IsFalse(Won(AdPacing.WinsBetween).InterstitialDue(3, false, AdPacing.GraceSeconds - 1f), "not in the first minutes");
            Assert.IsTrue(Won(AdPacing.WinsBetween).InterstitialDue(3, false, AdPacing.GraceSeconds));
        }

        [Test]
        public void Pacing_AfterAnAd_StartsCountingAgain_InWinsAndTime()
        {
            AdPacing pacing = Won(AdPacing.WinsBetween);
            pacing.NoteShown(1000f);
            Assert.AreEqual(0, pacing.WinsSince);
            for (int i = 0; i < AdPacing.WinsBetween; i++) pacing.NoteWin();
            Assert.IsFalse(pacing.InterstitialDue(2, false, 1000f + AdPacing.SecondsBetween - 1f));
            Assert.IsTrue(pacing.InterstitialDue(2, false, 1000f + AdPacing.SecondsBetween));
        }

        [Test]
        public void BetweenLevels_ShowsAnAdOnlyWhenDue_AndAlwaysGoesOn()
        {
            var ads = new FakeAds();
            StoreServices.Ads = ads;
            int went = 0;
            StoreServices.BetweenLevels(2, false, 10000f, () => went++);
            Assert.AreEqual(1, went);
            Assert.AreEqual(0, ads.Interstitials, "no wins yet: no ad");

            for (int i = 0; i < AdPacing.WinsBetween; i++) StoreServices.Pacing.NoteWin();
            StoreServices.BetweenLevels(2, false, 10000f, () => went++);
            Assert.AreEqual(2, went);
            Assert.AreEqual(1, ads.Interstitials);
            Assert.IsTrue(ads.ShowingSeen, "the clock is told an ad is up");
            Assert.IsFalse(StoreServices.AdShowing, "and that it is gone");

            for (int i = 0; i < AdPacing.WinsBetween; i++) StoreServices.Pacing.NoteWin();
            StoreServices.BetweenLevels(2, false, 10001f, () => went++);
            Assert.AreEqual(1, ads.Interstitials, "too soon after the last one");
        }

        [Test]
        public void BetweenLevels_ShowsNothing_OnceAdsAreRemoved()
        {
            var ads = new FakeAds();
            StoreServices.Ads = ads;
            Entitlements.Grant(Products.RemoveAds);
            for (int i = 0; i < 10; i++) StoreServices.Pacing.NoteWin();
            int went = 0;
            StoreServices.BetweenLevels(3, false, 10000f, () => went++);
            Assert.AreEqual(1, went);
            Assert.AreEqual(0, ads.Interstitials);
        }

        // ---------- rewarded ----------

        [Test]
        public void Rewarded_IsOfferedOnlyWhenReady_AndPaysOnlyWhenEarned()
        {
            Assert.IsFalse(StoreServices.CanOfferRewarded(RewardedOffer.ExtraUndo), "no ad service: no offer");
            bool? earned = null;
            StoreServices.ShowRewarded(RewardedOffer.ExtraUndo, e => earned = e);
            Assert.AreEqual(false, earned);

            var ads = new FakeAds { Earn = false };
            StoreServices.Ads = ads;
            Assert.IsTrue(StoreServices.CanOfferRewarded(RewardedOffer.ExtraUndo));
            StoreServices.ShowRewarded(RewardedOffer.ExtraUndo, e => earned = e);
            Assert.AreEqual(false, earned, "closed early: no reward");
            ads.Earn = true;
            StoreServices.ShowRewarded(RewardedOffer.ExtraUndo, e => earned = e);
            Assert.AreEqual(true, earned);
            Assert.IsFalse(StoreServices.AdShowing);
        }

        [Test]
        public void Rewarded_StaysAChoice_AfterRemoveAds()
        {
            StoreServices.Ads = new FakeAds();
            Entitlements.Grant(Products.RemoveAds);
            Assert.IsFalse(StoreServices.MayShowAd, "no ads the game shows by itself");
            Assert.IsTrue(StoreServices.CanOfferRewarded(RewardedOffer.DoubleCoins), "ads the player asks for stay available");
        }

        [Test]
        public void GrantUndo_AddsOneForThisPlan_AndTheRunTakesItAway()
        {
            var cells = new List<GridPos>();
            for (int x = 0; x < 5; x++)
                for (int y = 0; y < 5; y++) cells.Add(new GridPos(x, y));
            var session = new PlanSession(new BuildPlan(new PlanSetup(5, 5, null, null, null, null, cells, 25, 25))) { UndoLimit = 1 };
            session.SelectTool(PlanTool.Straight);
            session.Tap(new GridPos(0, 0));
            session.Tap(new GridPos(1, 0));
            Assert.AreEqual(PlanResult.Ok, session.Undo());
            Assert.AreEqual(0, session.UndosLeft);

            session.GrantUndo();
            Assert.AreEqual(1, session.UndosLeft);
            StringAssert.Contains("One more undo", session.Message);
            Assert.AreEqual(PlanResult.Ok, session.Undo());
            Assert.AreEqual(0, session.UndosLeft);

            session.GrantUndo();
            session.RefillUndos();
            Assert.AreEqual(1, session.UndosLeft, "back to the level's own limit");
            Assert.AreEqual(0, session.BonusUndos);
        }

        [Test]
        public void GrantUndo_DoesNothing_WithoutALimit()
        {
            var session = new PlanSession(new BuildPlan(new PlanSetup(5, 5, null, null, null, null, new List<GridPos> { new GridPos(0, 0) }, 25, 25)));
            session.GrantUndo();
            Assert.IsNull(session.UndosLeft);
            Assert.AreEqual(0, session.BonusUndos);
        }

        // ---------- the coin purse ----------

        [TestCase(1)]
        [TestCase(7)]
        [TestCase(20)]
        [TestCase(50)]
        [TestCase(999)]
        public void CoinFlight_SplitsTheAmount_IntoAFewCoins_WorthItAllTogether(int amount)
        {
            int[] coins = CoinFlight.Split(amount);
            Assert.AreEqual(amount, coins.Sum());
            Assert.LessOrEqual(coins.Length, CoinFlight.MaxCoins);
            Assert.IsTrue(coins.All(c => c > 0));
        }

        [Test]
        public void CoinFlight_NothingToFly_ForNothing()
        {
            Assert.AreEqual(0, CoinFlight.Split(0).Length);
            Assert.AreEqual(0, CoinFlight.Split(-5).Length);
        }

        [Test]
        public void Purse_ShowsTheBalance_AndCountsUpAsCoinsLand()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                CoinPurse purse = CoinPurse.Create((RectTransform)canvas.transform, 1250);
                Assert.AreEqual("1,250", purse.CountText);
                purse.Land(20);
                purse.Land(30);
                Assert.AreEqual(1300, purse.Shown);
                Assert.AreEqual("1,300", purse.CountText);
                Assert.IsNotNull(purse.Target);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        // ---------- the Android-only store and ads ----------

        [Test]
        public void StoreFailures_MapToWhatThePlayerIsTold()
        {
            Assert.AreEqual(PurchaseOutcome.Cancelled, UnityIapPurchaseService.Outcome(PurchaseFailureReason.UserCancelled));
            Assert.AreEqual(PurchaseOutcome.Unavailable, UnityIapPurchaseService.Outcome(PurchaseFailureReason.ProductUnavailable));
            Assert.AreEqual(PurchaseOutcome.Unavailable, UnityIapPurchaseService.Outcome(PurchaseFailureReason.StoreNotConnected));
            Assert.AreEqual(PurchaseOutcome.Pending, UnityIapPurchaseService.Outcome(PurchaseFailureReason.ExistingPurchasePending));
            Assert.AreEqual(PurchaseOutcome.Failed, UnityIapPurchaseService.Outcome(PurchaseFailureReason.PaymentDeclined));
        }

        [Test]
        public void AdUnits_DevelopmentSet_IsGooglesTestIds()
        {
            AdConfig dev = AdUnits.Development;
            Assert.IsTrue(dev.IsTest);
            Assert.AreEqual("ca-app-pub-3940256099942544~3347511713", dev.AndroidAppId);
            Assert.AreEqual("ca-app-pub-3940256099942544/1033173712", dev.Interstitial);
            Assert.AreEqual("ca-app-pub-3940256099942544/5224354917", dev.RewardedUndo);
            Assert.AreEqual("ca-app-pub-3940256099942544/5224354917", dev.RewardedDoubleCoins);
        }

        [Test]
        public void AdUnits_ProductionSet_IsTheOwnersCargoFlowIds_AndSeparate()
        {
            AdConfig prod = AdUnits.Production;
            Assert.IsFalse(prod.IsTest);
            Assert.AreEqual("ca-app-pub-9179665325040324~3151563789", prod.AndroidAppId);
            Assert.AreEqual("ca-app-pub-9179665325040324/4351422828", prod.Interstitial);
            Assert.AreEqual("ca-app-pub-9179665325040324/6834115937", prod.RewardedUndo);
            Assert.AreEqual("ca-app-pub-9179665325040324/4016380905", prod.RewardedDoubleCoins);
            Assert.AreNotEqual(prod.RewardedUndo, prod.RewardedDoubleCoins, "two rewarded units, one per offer");
            Assert.AreEqual(prod.RewardedUndo, prod.RewardedUnit(RewardedOffer.ExtraUndo));
            Assert.AreEqual(prod.RewardedDoubleCoins, prod.RewardedUnit(RewardedOffer.DoubleCoins));
            foreach (string id in new[] { prod.AndroidAppId, prod.Interstitial, prod.RewardedUndo, prod.RewardedDoubleCoins })
                StringAssert.DoesNotStartWith(AdUnits.TestPublisher, id);
        }

        [Test]
        public void AdUnits_ReleaseBuildsUseProduction_DevelopmentAndForcedBuildsUseTest()
        {
            Assert.AreSame(AdUnits.Production, AdUnits.For(false, false));
            Assert.AreSame(AdUnits.Development, AdUnits.For(true, false));
            Assert.AreSame(AdUnits.Development, AdUnits.For(false, true));
            Assert.IsTrue(AdUnits.UsingTestUnits, "the Editor counts as a development build");
        }

        [Test]
        public void PluginSettings_AtRest_HoldTheTestAppId()
        {
            // the build step swaps in the production App ID only for a release build, and puts this back after it
            string settings = File.ReadAllText("Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset");
            StringAssert.Contains(AdUnits.Development.AndroidAppId, settings);
            Assert.AreEqual(AdUnits.Development.AndroidAppId, CargoFlow.Monetization.EditorTools.CF_AdMobBuildConfig.CurrentAppId());
        }

        [Test]
        public void Rewarded_EachOfferUsesOnlyItsOwnAd()
        {
            var ads = new FakeAds { OnlyOffer = RewardedOffer.DoubleCoins };
            StoreServices.Ads = ads;
            Assert.IsFalse(StoreServices.CanOfferRewarded(RewardedOffer.ExtraUndo), "the undo ad is not loaded");
            Assert.IsTrue(StoreServices.CanOfferRewarded(RewardedOffer.DoubleCoins));
            bool? earned = null;
            StoreServices.ShowRewarded(RewardedOffer.ExtraUndo, e => earned = e);
            Assert.AreEqual(false, earned);
            Assert.AreEqual(0, ads.RewardedShown, "never falls back to the other offer's ad");
            StoreServices.ShowRewarded(RewardedOffer.DoubleCoins, e => earned = e);
            Assert.AreEqual(true, earned);
            Assert.AreEqual(RewardedOffer.DoubleCoins, ads.LastOffer);
        }

        [Test]
        public void CoinPopup_DoublesOnlyWhenTheAdPays_ThenCollects()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var layer = (RectTransform)canvas.transform;
                int? collected = null;
                bool pays = false;
                CoinRewardPopup popup = CoinRewardPopup.Open(layer, 50, () => true, answer => answer(pays), (total, from) => collected = total);
                Assert.IsTrue(popup.OffersDouble);
                Assert.AreEqual("+50", popup.AmountText);
                popup.WatchForDouble();
                Assert.AreEqual(50, popup.Amount, "closed early: no double");
                Assert.IsNull(collected);
                pays = true;
                popup.WatchForDouble();
                Assert.AreEqual(100, popup.Amount);
                Assert.AreEqual(100, collected, "collected by itself after the double (no animation outside Play Mode)");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void CoinPopup_WithoutAnAd_OffersOnlyCollect()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                int? collected = null;
                CoinRewardPopup popup = CoinRewardPopup.Open((RectTransform)canvas.transform, 30, () => false, null, (total, from) => collected = total);
                Assert.IsFalse(popup.OffersDouble);
                popup.Collect();
                Assert.AreEqual(30, collected);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void AdRetries_BackOff_ToFiveMinutes()
        {
            Assert.AreEqual(10f, AdMobAdService.RetryDelay(1));
            Assert.AreEqual(20f, AdMobAdService.RetryDelay(2));
            Assert.AreEqual(300f, AdMobAdService.RetryDelay(20));
        }

        [Test]
        public void MonetizationAssembly_IsBuiltForAndroidAndTheEditorOnly()
        {
            string json = File.ReadAllText("Assets/_Game/CargoFlow/Monetization/CargoFlow.Monetization.asmdef");
            var asmdef = JsonUtility.FromJson<AsmdefPlatforms>(json);
            CollectionAssert.AreEquivalent(new[] { "Android", "Editor" }, asmdef.includePlatforms);
            string gameplay = File.ReadAllText("Assets/_Game/CargoFlow/Gameplay/CargoFlow.Gameplay.asmdef");
            StringAssert.DoesNotContain("Purchasing", gameplay, "the game itself never needs the store SDK");
            StringAssert.DoesNotContain("GoogleMobileAds", gameplay);
        }

        [System.Serializable]
        private class AsmdefPlatforms
        {
            public string[] includePlatforms;
        }

        [Test]
        public void AndroidApplicationId_RemainsTemplateUntilOwnerApproval()
        {
            Assert.AreEqual("com.UnityTechnologies.com.unity.template.urpblank",
                UnityEditor.PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android));
        }
    }
}
