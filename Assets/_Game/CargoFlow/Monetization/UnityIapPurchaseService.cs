using System;
using System.Collections.Generic;
using System.Linq;
using CargoFlow.Gameplay.Economy;
using UnityEngine;
using UnityEngine.Purchasing;

namespace CargoFlow.Monetization
{
    /// <summary>
    /// Unity IAP 5 (com.unity.purchasing 5.6.2) behind the game's <see cref="Gameplay.Economy.IPurchaseService"/>, written against the
    /// package's own "Minimal Coded IAP 5.0.0" sample: <see cref="PurchasingController"/>, Connect, FetchProducts,
    /// PurchaseProduct, OnPurchasePending → ConfirmPurchase, OnPurchaseConfirmed. No IAP 4 (IStoreListener) API is used.
    ///
    /// Sells one product, <see cref="Products.RemoveAds"/> (non-consumable). It is granted only from a
    /// <see cref="ConfirmedOrder"/> the store reports, either from a purchase or from the purchases the store already
    /// holds (a reinstall or a second device restores it that way). Until the product exists in the Play Console
    /// (owner's task) the fetch finds nothing, <see cref="Ready"/> stays false and the shop keeps saying COMING SOON.
    /// </summary>
    public sealed class UnityIapPurchaseService : Gameplay.Economy.IPurchaseService
    {
        private readonly string _store;
        private PurchasingController _controller;
        private readonly Dictionary<string, Action<PurchaseOutcome>> _waiting = new Dictionary<string, Action<PurchaseOutcome>>();
        private bool _started, _connected, _ready;

        public UnityIapPurchaseService()
        {
            _store = UnityIAPServices.GetDefaultStore();
        }

        public bool Ready => _ready;

        public string StoreName => _store;

        public async void Connect()
        {
            if (_started) return;
            _started = true;
            MainThread.Ensure();
            _controller = new PurchasingController(_store);
            _controller.OnStoreConnected += store => MainThread.Post(() => _connected = true);
            _controller.OnStoreDisconnected += (store, failure) => MainThread.Post(() =>
            {
                _connected = _ready = false;
                Debug.LogWarning("[IAP] Store disconnected: " + failure?.Message);
            });
            _controller.OnProductsFetched += (store, products) => MainThread.Post(() =>
            {
                _ready = products != null && products.Any(p => p.definition.id == Products.RemoveAds && p.availableToPurchase);
                _controller.FetchPurchases(_store);
            });
            _controller.OnProductsFetchFailed += (store, failed) => MainThread.Post(() =>
                Debug.LogWarning("[IAP] Products not available: " + failed?.FailureReason));
            _controller.OnPurchasesFetched += (store, orders) => MainThread.Post(() =>
            {
                foreach (ConfirmedOrder order in orders.ConfirmedOrders) Grant(order);
            });
            _controller.OnPurchasesFetchFailed += (store, failure) => MainThread.Post(() =>
                Debug.LogWarning("[IAP] Purchases not fetched: " + failure?.Message));
            // the store took the payment: grant only after it is confirmed (acknowledged) below
            _controller.OnPurchasePending += (store, order) => MainThread.Post(() => _controller.ConfirmPurchase(order));
            _controller.OnPurchaseConfirmed += (store, order) => MainThread.Post(() =>
            {
                if (order is ConfirmedOrder confirmed)
                {
                    Grant(confirmed);
                    Answer(confirmed, PurchaseOutcome.Purchased);
                }
                else if (order is FailedOrder failed)
                {
                    Answer(failed, Outcome(failed.FailureReason));
                }
            });
            _controller.OnPurchaseFailed += (store, failed) => MainThread.Post(() =>
            {
                if (failed.FailureReason == PurchaseFailureReason.DuplicateTransaction) _controller.FetchPurchases(_store);
                Answer(failed, Outcome(failed.FailureReason));
            });
            _controller.OnPurchaseDeferred += (store, deferred) => MainThread.Post(() => Answer(deferred, PurchaseOutcome.Pending));

            try
            {
                await _controller.Connect();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[IAP] Could not connect to the store: " + e.Message);
                return;
            }
            _connected = true;
            _controller.FetchProducts(new List<ProductDefinition>
            {
                new ProductDefinition(Products.RemoveAds, ProductType.NonConsumable)
            }, _store);
        }

        public string PriceOf(string productId)
        {
            if (!_ready || _controller == null) return null;
            string price = _controller.GetProductById(productId, _store)?.metadata?.localizedPriceString;
            return string.IsNullOrEmpty(price) ? null : price;
        }

        public void Buy(string productId, Action<PurchaseOutcome> done)
        {
            Product product = _ready && _connected ? _controller.GetProductById(productId, _store) : null;
            if (product == null || !product.availableToPurchase)
            {
                done?.Invoke(PurchaseOutcome.Unavailable);
                return;
            }
            if (_waiting.ContainsKey(productId))
            {
                done?.Invoke(PurchaseOutcome.Pending);
                return;
            }
            _waiting[productId] = done;
            _controller.PurchaseProduct(product);
        }

        private static IEnumerable<string> ProductIds(Order order)
        {
            return order?.CartOrdered?.Items().Select(item => item.Product?.definition?.id).Where(id => id != null)
                   ?? Enumerable.Empty<string>();
        }

        private static void Grant(ConfirmedOrder order)
        {
            foreach (string id in ProductIds(order)) Entitlements.Grant(id);
        }

        private void Answer(Order order, PurchaseOutcome outcome)
        {
            foreach (string id in ProductIds(order).ToList())
            {
                if (!_waiting.TryGetValue(id, out Action<PurchaseOutcome> done)) continue;
                _waiting.Remove(id);
                done?.Invoke(outcome);
            }
        }

        public static PurchaseOutcome Outcome(PurchaseFailureReason reason)
        {
            switch (reason)
            {
                case PurchaseFailureReason.UserCancelled:
                case PurchaseFailureReason.OrderCancelled:
                    return PurchaseOutcome.Cancelled;
                case PurchaseFailureReason.PurchasingUnavailable:
                case PurchaseFailureReason.StoreNotConnected:
                case PurchaseFailureReason.ProductUnavailable:
                case PurchaseFailureReason.NotSupported:
                    return PurchaseOutcome.Unavailable;
                case PurchaseFailureReason.ExistingPurchasePending:
                    return PurchaseOutcome.Pending;
                default:
                    return PurchaseOutcome.Failed;
            }
        }
    }
}
