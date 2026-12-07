using CargoFlow.Gameplay.Economy;
using UnityEngine;

namespace CargoFlow.Monetization
{
    /// <summary>
    /// Plugs the real store and ads into <see cref="StoreServices"/> when the game starts. This assembly is built only for
    /// Android (and the Editor), so the Web build never contains it and keeps the offline seam. In the Editor the store
    /// is Unity IAP's fake store and the ads are the Google plugin's placeholders; the EditMode tests never start it.
    /// </summary>
    public static class MonetizationStartup
    {
        public static UnityIapPurchaseService Purchases { get; private set; }
        public static AdMobAdService Ads { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Start()
        {
            if (Purchases != null) return;
            Purchases = new UnityIapPurchaseService();
            Ads = new AdMobAdService();
            StoreServices.Purchases = Purchases;
            StoreServices.Ads = Ads;
            Purchases.Connect();
            // the consent check comes first inside Start; nothing is requested before it allows ads
            Ads.Start();
        }
    }
}
