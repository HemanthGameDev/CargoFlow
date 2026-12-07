using System.Linq;
using CargoFlow.Gameplay;
using CargoFlow.Gameplay.Economy;
using CargoFlow.Gameplay.UI;
using NUnit.Framework;
using UnityEngine;

namespace CargoFlow.Tests
{
    /// <summary>Coins, cargo skins, the shop and the store seam. Every test runs on a store in memory, never the device's.</summary>
    public class EconomyTests
    {
        private ISaveStore _before;

        [SetUp]
        public void UseMemory()
        {
            _before = Wallet.Store;
            Wallet.Store = new MemoryStore();
        }

        [TearDown]
        public void Restore()
        {
            if (ShopPanel.Current != null) Object.DestroyImmediate(ShopPanel.Current.gameObject);
            Wallet.Store = _before;
            StoreServices.Purchases = null;
            StoreServices.Ads = null;
            StoreServices.Pacing = new AdPacing();
        }

        // ---------- coins ----------

        [Test]
        public void Wallet_AddsAndSpends_NeverBelowZero()
        {
            Assert.AreEqual(0, Wallet.Balance);
            int seen = -1;
            System.Action<int> watch = b => seen = b;
            Wallet.Changed += watch;
            try
            {
                Wallet.Add(50);
                Assert.AreEqual(50, Wallet.Balance);
                Assert.AreEqual(50, seen);
                Assert.IsFalse(Wallet.TrySpend(60), "not enough");
                Assert.AreEqual(50, Wallet.Balance);
                Assert.IsTrue(Wallet.TrySpend(30));
                Assert.AreEqual(20, Wallet.Balance);
                Wallet.Add(-10);
                Assert.IsFalse(Wallet.TrySpend(-5));
                Assert.AreEqual(20, Wallet.Balance);
            }
            finally { Wallet.Changed -= watch; }
        }

        [Test]
        public void Wallet_StopsAtItsMaximum()
        {
            Wallet.Add(Wallet.Max);
            Wallet.Add(Wallet.Max);
            Assert.AreEqual(Wallet.Max, Wallet.Balance);
        }

        [Test]
        public void Rewards_PayTheFirstClearAndEachNewStar_Once()
        {
            Assert.AreEqual(CoinRewards.FirstClear + 3 * CoinRewards.PerStar, CoinRewards.ForStars(0, 3));
            Assert.AreEqual(CoinRewards.FirstClear + CoinRewards.PerStar, CoinRewards.ForStars(0, 1));
            Assert.AreEqual(2 * CoinRewards.PerStar, CoinRewards.ForStars(1, 3), "only the stars that are new");
            Assert.AreEqual(0, CoinRewards.ForStars(3, 3), "replaying for the same stars pays nothing");
            Assert.AreEqual(0, CoinRewards.ForStars(3, 1), "a worse run takes nothing away and pays nothing");
            Assert.AreEqual(0, CoinRewards.ForStars(0, 0), "no delivery, no coins");
        }

        [Test]
        public void EarlierStars_ArePaidForOnce()
        {
            var best = new System.Collections.Generic.Dictionary<string, int> { { "A", 3 }, { "B", 1 }, { "C", 0 } };
            int paid = CoinRewards.SettleEarlierStars(best.Keys, id => best[id]);
            Assert.AreEqual(CoinRewards.ForStars(0, 3) + CoinRewards.ForStars(0, 1), paid);
            Assert.AreEqual(paid, Wallet.Balance);
            Assert.AreEqual(0, CoinRewards.SettleEarlierStars(best.Keys, id => best[id]), "only once");
            Assert.AreEqual(paid, Wallet.Balance);
        }

        [Test]
        public void Rewards_ForAllOfTheGame_BuyAFewSkins_ButNotTheWholeShop()
        {
            int all = LevelCatalogue.Count * CoinRewards.ForStars(0, 3);
            int shop = CargoSkins.All.Sum(s => s.Price);
            Assert.Greater(all, CargoSkins.All.Where(s => !s.Free).Min(s => s.Price) * 3, "a few skins are within reach");
            Assert.Less(all, shop * 2, "the shop stays something to work towards");
        }

        // ---------- skins ----------

        [Test]
        public void Skins_HaveUniqueIds_TheClassicIsFree_AndWornByDefault()
        {
            Assert.AreEqual(CargoSkins.All.Count, CargoSkins.All.Select(s => s.Id).Distinct().Count());
            Assert.IsTrue(CargoSkins.Find(CargoSkins.Classic).Free);
            Assert.IsTrue(CargoSkins.Owns(CargoSkins.Classic));
            Assert.AreEqual(CargoSkins.Classic, CargoSkins.Equipped.Id);
            Assert.AreEqual(1, CargoSkins.All.Count(s => s.Free), "everything else is earned");
        }

        [Test]
        public void Skins_AreBoughtWithCoins_ThenWorn()
        {
            CargoSkin mint = CargoSkins.Find("mint");
            Assert.AreEqual(SkinPurchase.NotEnoughCoins, CargoSkins.Buy("mint"));
            Assert.IsFalse(CargoSkins.Owns("mint"));
            Assert.IsFalse(CargoSkins.Equip("mint"), "not owned, not worn");

            Wallet.Add(mint.Price + 5);
            Assert.AreEqual(SkinPurchase.Bought, CargoSkins.Buy("mint"));
            Assert.AreEqual(5, Wallet.Balance);
            Assert.AreEqual(SkinPurchase.AlreadyOwned, CargoSkins.Buy("mint"));
            Assert.AreEqual(5, Wallet.Balance, "never charged twice");
            Assert.IsTrue(CargoSkins.Equip("mint"));
            Assert.AreEqual("mint", CargoSkins.Equipped.Id);
            Assert.AreEqual(SkinPurchase.Unknown, CargoSkins.Buy("no-such-skin"));
        }

        [Test]
        public void Skins_AWornSkinThatIsNoLongerOwned_FallsBackToTheClassic()
        {
            Wallet.Store.SetString(CargoSkins.EquippedKey, "gold");
            Assert.AreEqual(CargoSkins.Classic, CargoSkins.Equipped.Id);
        }

        [Test]
        public void Painter_DyesTheCardboard_AndLeavesTheTypeTagAlone()
        {
            var board = new GameObject("Board").transform;
            var materials = new System.Collections.Generic.List<Material>();
            try
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                Assume.That(shader, Is.Not.Null, "URP Lit");
                var cardboard = new Material(shader) { name = "CF_Parcel_Cardboard" };
                var label = new Material(shader) { name = "CF_Parcel_Label" };
                materials.Add(cardboard);
                materials.Add(label);
                var markers = new GameObject("Level").transform;
                markers.SetParent(board, false);
                var parcel = new GameObject("Parcel_PARCEL_001").transform;
                parcel.SetParent(markers, false);
                var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                body.transform.SetParent(parcel, false);
                body.GetComponent<Renderer>().sharedMaterials = new[] { cardboard, label };
                var tag = GameObject.CreatePrimitive(PrimitiveType.Quad);
                tag.AddComponent<PackageTag>();
                tag.transform.SetParent(parcel, false);
                tag.GetComponent<Renderer>().sharedMaterial = cardboard;

                Assert.AreEqual(0, SkinPainter.Paint(board, CargoSkins.Find(CargoSkins.Classic)), "the classic leaves the art alone");
                var untouched = new MaterialPropertyBlock();
                body.GetComponent<Renderer>().GetPropertyBlock(untouched, 0);
                Assert.IsTrue(untouched.isEmpty);

                CargoSkin sky = CargoSkins.Find("sky");
                Assert.AreEqual(1, SkinPainter.Paint(board, sky), "the cardboard slot only");
                var block = new MaterialPropertyBlock();
                body.GetComponent<Renderer>().GetPropertyBlock(block, 0);
                Color expected = cardboard.GetColor("_BaseColor") * sky.Dye;
                Assert.AreEqual(expected.b, block.GetColor("_BaseColor").b, 1e-3f);
                Assert.AreEqual(Color.white, cardboard.GetColor("_BaseColor"), "the material itself is untouched");
                tag.GetComponent<Renderer>().GetPropertyBlock(block);
                Assert.IsTrue(block.isEmpty, "the type tag is never dyed");
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
                foreach (Material m in materials) Object.DestroyImmediate(m);
            }
        }

        // ---------- the store seam ----------

        [Test]
        public void Store_OfThisBuild_SellsNothing_AndRemovesNoAds()
        {
            Assert.IsFalse(StoreServices.Purchases.Ready);
            PurchaseOutcome? outcome = null;
            StoreServices.BuyRemoveAds(o => outcome = o);
            Assert.AreEqual(PurchaseOutcome.Unavailable, outcome);
            Assert.IsFalse(Entitlements.AdsRemoved, "nothing is granted that was not paid for");
            Assert.IsFalse(StoreServices.MayShowAd, "and this build has no ads to show");
        }

        private sealed class FakeStore : IPurchaseService
        {
            public PurchaseOutcome Answer;
            public bool Ready => true;
            public string PriceOf(string productId) { return "$1.99"; }
            public void Buy(string productId, System.Action<PurchaseOutcome> done) { done(Answer); }
        }

        private sealed class FakeAds : IAdService
        {
            public bool CanShowInterstitial => true;
            public void ShowInterstitial(System.Action closed) { closed(); }
            public bool CanShowRewarded(RewardedOffer offer) { return false; }
            public void ShowRewarded(RewardedOffer offer, System.Action<bool> done) { done(false); }
            public bool PrivacyOptionsRequired => false;
            public void ShowPrivacyOptions(System.Action done) { done(); }
        }

        [Test]
        public void RemoveAds_IsGrantedOnlyWhenTheStoreConfirms()
        {
            StoreServices.Ads = new FakeAds();
            var store = new FakeStore { Answer = PurchaseOutcome.Cancelled };
            StoreServices.Purchases = store;
            StoreServices.BuyRemoveAds(null);
            Assert.IsFalse(Entitlements.AdsRemoved);
            Assert.IsTrue(StoreServices.MayShowAd);

            store.Answer = PurchaseOutcome.Purchased;
            StoreServices.BuyRemoveAds(null);
            Assert.IsTrue(Entitlements.AdsRemoved);
            Assert.IsFalse(StoreServices.MayShowAd, "no ads once removed");
        }

        // ---------- the shop card ----------

        [Test]
        public void Shop_ShowsCoins_BuysAndWears_AndSaysTheStoreIsNotOpenYet()
        {
            Wallet.Add(150);
            ShopPanel shop = ShopPanel.Open();
            Assert.AreEqual("150", shop.CoinsShown);
            Assert.AreEqual("WORN", shop.ActionTextOf(CargoSkins.Classic));
            Assert.AreEqual("120", shop.ActionTextOf("mint"));
            StringAssert.Contains(ShopPanel.StoreSoon, shop.AdsText);

            Assert.AreEqual(SkinPurchase.NotEnoughCoins, shop.Choose("gold"));
            StringAssert.Contains("more coins", shop.Note);
            Assert.AreEqual(SkinPurchase.Bought, shop.Choose("mint"));
            Assert.AreEqual("30", shop.CoinsShown);
            Assert.AreEqual("WORN", shop.ActionTextOf("mint"));
            Assert.AreEqual("USE", shop.ActionTextOf(CargoSkins.Classic));
            Assert.IsFalse(shop.ActionOf("mint").interactable);

            shop.ActionOf(CargoSkins.Classic).onClick.Invoke();
            Assert.AreEqual(CargoSkins.Classic, CargoSkins.Equipped.Id);
            shop.transform.Find("Card/DoneButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Assert.IsFalse(ShopPanel.IsOpen);
        }

        [Test]
        public void Shop_TilesAndButtons_StayInsideTheCard_WithoutOverlap()
        {
            ShopPanel shop = ShopPanel.Open();
            var card = (RectTransform)shop.transform.Find("Card");
            Rect inside = Bounds(card);
            var parts = card.Cast<Transform>().Where(t => t.name.StartsWith("Skin_") || t.name.EndsWith("Button") || t.name == "Note" || t.name == "Coins" || t.name == "Heading")
                .Select(t => (t.name, rect: Bounds((RectTransform)t))).ToList();
            Assert.AreEqual(CargoSkins.All.Count + 5, parts.Count);
            foreach (var p in parts)
            {
                Assert.IsTrue(inside.Contains(p.rect.min) && inside.Contains(p.rect.max), p.name + " inside the card");
                foreach (var q in parts)
                    if (q.name != p.name) Assert.IsFalse(p.rect.Overlaps(q.rect), p.name + " overlaps " + q.name);
            }
            Assert.LessOrEqual(card.sizeDelta.y, 1000f, "fits a 1080-high screen with room around it");
        }

        private static Rect Bounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
