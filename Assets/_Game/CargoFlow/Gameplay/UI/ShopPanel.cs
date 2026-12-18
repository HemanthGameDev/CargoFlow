using System;
using System.Collections.Generic;
using CargoFlow.Gameplay.Economy;
using CargoFlow.Gameplay.Feel;
using UnityEngine;
using UnityEngine.UI;

namespace CargoFlow.Gameplay.UI
{
    /// <summary>
    /// The shop card, opened from the map: the coins the player has, every cargo skin as a tile (buy it with coins, then
    /// wear it), and Remove Ads. Coins are only earned by playing; nothing here takes real money until a store is
    /// connected, and until then Remove Ads says so plainly. One at a time, on its own canvas above the menu.
    /// </summary>
    public sealed class ShopPanel : MonoBehaviour
    {
        public const string RootName = "ShopPanel";
        public const int SortingOrder = 41;
        private const float CardWidth = 1540f, CardHeight = 940f, TileWidth = 220f, TileHeight = 176f, Gap = 16f;
        public const string StoreSoon = "COMING SOON";

        private static ShopPanel _open;

        private Action _closed;
        private FeelAudio _audio;
        private RectTransform _card;
        private Text _coins, _note, _adsState, _previewName, _previewPrice, _previewActionText;
        private RawImage _heroPreview;
        private Text _previewUnavailable;
        private Button _previewAction;
        private Image _previewCoin;
        private string _previewId;
        private readonly Dictionary<string, Tile> _tiles = new Dictionary<string, Tile>();
        private SkinPreviewStudio _studio;

        /// <summary>The real parcel 3D preview studio while the shop is open in Play Mode.</summary>
        public SkinPreviewStudio Studio => _studio;

        private sealed class Tile
        {
            public RectTransform Root;
            public Image Face;
            public Button Preview;
            public Button Action;
            public Image ActionFace;
            public Text ActionText;
            public Image Coin;
        }

        public static bool IsOpen => _open != null;
        public static ShopPanel Current => _open;
        public string CoinsShown => _coins.text;
        public string Note => _note.text;

        public static ShopPanel Open(Action closed = null)
        {
            if (_open != null) return _open;
            if (Application.isPlaying) CargoFlowPlanBootstrap.EnsureEventSystem();
            var go = new GameObject(RootName, typeof(RectTransform));
            _open = go.AddComponent<ShopPanel>();
            _open._closed = closed;
            _open.Build();
            return _open;
        }

        public void Close()
        {
            if (_open == this) _open = null;
            Tap();
            Action closed = _closed;
            _closed = null;
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
            closed?.Invoke();
        }

        private void OnEnable()
        {
            Wallet.Changed += OnCoins;
            CargoSkins.Changed += Refresh;
        }

        private void OnDisable()
        {
            Wallet.Changed -= OnCoins;
            CargoSkins.Changed -= Refresh;
        }

        private void OnDestroy()
        {
            if (_open == this) _open = null;
            if (_studio != null) Destroy(_studio.gameObject);
        }

        private void Update()
        {
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame) Close();
        }

        private void OnCoins(int balance) { Refresh(); }

        // ---------- the player's choices ----------

        /// <summary>The tile's button: buy a skin not yet owned, or wear one that is. Returns what happened.</summary>
        public SkinPurchase? Choose(string skinId)
        {
            if (CargoSkins.Owns(skinId))
            {
                CargoSkins.Equip(skinId);
                Say(CargoSkins.Find(skinId).Name + " on every parcel!");
                if (_audio != null) _audio.Play(Sfx.Select, 0.8f);
                Punch(skinId);
                Refresh();
                return null;
            }
            SkinPurchase result = CargoSkins.Buy(skinId);
            CargoSkin skin = CargoSkins.Find(skinId);
            switch (result)
            {
                case SkinPurchase.Bought:
                    CargoSkins.Equip(skinId);
                    Say("New look: " + skin.Name + "!");
                    if (_audio != null) _audio.Play(Sfx.Star, 0.85f, 1.2f);
                    Punch(skinId);
                    break;
                case SkinPurchase.NotEnoughCoins:
                    Say("Need " + (skin.Price - Wallet.Balance) + " more coins. Deliver more levels!");
                    if (_audio != null) _audio.Play(Sfx.Refused, 0.7f);
                    if (Application.isPlaying && _tiles.TryGetValue(skinId, out Tile tile))
                    {
                        RectTransform r = tile.Root;
                        Vector2 at = r.anchoredPosition;
                        FeelTweens.Run(r, 0.35f, t => r.anchoredPosition = at + new Vector2(Ease.Punch(t, 3f) * 12f, 0f), 0f, () => r.anchoredPosition = at);
                    }
                    break;
            }
            Refresh();
            return result;
        }

        public void RemoveAds()
        {
            Tap();
            StoreServices.BuyRemoveAds(outcome =>
            {
                switch (outcome)
                {
                    case PurchaseOutcome.Purchased: Say("Ads removed. Thank you!"); break;
                    case PurchaseOutcome.Unavailable: Say("The store is not open on this device yet. Nothing was charged."); break;
                    case PurchaseOutcome.Cancelled: Say("No purchase made."); break;
                    case PurchaseOutcome.Pending: Say("Payment pending. Ads go once the store confirms it."); break;
                    default: Say("The purchase did not go through. Nothing was charged."); break;
                }
                Refresh();
            });
        }

        private void Say(string text)
        {
            _note.text = text;
            if (Application.isPlaying) FeelTweens.PunchScale(_note.transform, 0.06f, 0.25f);
        }

        private void Punch(string skinId)
        {
            if (Application.isPlaying && _tiles.TryGetValue(skinId, out Tile tile)) FeelTweens.PunchScale(tile.Root, 0.1f, 0.3f);
        }

        private void Tap() { if (_audio != null) _audio.Play(Sfx.UiTap, 0.7f); }

        // ---------- building ----------

        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = Screen.width / (float)Screen.height < CardWidth / CardHeight ? 0f : 1f;
            gameObject.AddComponent<GraphicRaycaster>();
            if (Application.isPlaying) _audio = FeelAudio.Create(transform, false);

            _studio = SkinPreviewStudio.Create(); // clones the real PF_CF_Parcel or Home's inactive ParcelTemplate
            Image dim = CozySkin.AddImage((RectTransform)transform, "Dim", null, new Color(CozySkin.Ink.r, CozySkin.Ink.g, CozySkin.Ink.b, 0.6f), Vector2.zero, Vector2.one);
            dim.raycastTarget = true;

            _card = CozySkin.NewRect("Card", transform);
            _card.anchorMin = _card.anchorMax = new Vector2(0.5f, 0.5f);
            _card.sizeDelta = new Vector2(CardWidth, CardHeight);
            _card.gameObject.AddComponent<Image>().raycastTarget = true;
            CozySkin.Card(_card, CozySkin.Paper, 0f, CozySkin.Kraft, 14f);

            Image ribbon = CozySkin.AddImage(_card, "Title", CozySkin.Ribbon, CozySkin.Terracotta, new Vector2(0.3f, 1f), new Vector2(0.7f, 1f));
            ribbon.type = Image.Type.Sliced;
            ribbon.rectTransform.sizeDelta = new Vector2(0f, 96f);
            ribbon.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            Label(ribbon.rectTransform, "Text", "CARGO SHOP", 50, CozySkin.Paper);

            // the purse, top right of the card
            RectTransform purse = CozySkin.NewRect("Coins", _card);
            purse.anchorMin = purse.anchorMax = purse.pivot = new Vector2(1f, 1f);
            purse.sizeDelta = new Vector2(250f, 84f);
            purse.anchoredPosition = new Vector2(-40f, -22f);
            Image purseFace = purse.gameObject.AddComponent<Image>();
            purseFace.sprite = CozySkin.Panel;
            purseFace.type = Image.Type.Sliced;
            purseFace.color = CozySkin.KraftLight;
            purseFace.raycastTarget = false;
            CozySkin.AddImage(purse, "Coin", CozySkin.Coin, CozySkin.Gold, new Vector2(0.05f, 0.12f), new Vector2(0.33f, 0.88f)).preserveAspect = true;
            _coins = Label(purse, "Count", string.Empty, 40, CozySkin.Marker);
            _coins.rectTransform.anchorMin = new Vector2(0.33f, 0f);

            Text heading = Label(_card, "Heading", "CHOOSE YOUR PARCEL SKIN", 28, CozySkin.Teal);
            heading.rectTransform.anchorMin = new Vector2(0f, 1f);
            heading.rectTransform.anchorMax = new Vector2(0.72f, 1f);
            heading.rectTransform.pivot = new Vector2(0f, 1f);
            heading.rectTransform.offsetMin = heading.rectTransform.offsetMax = Vector2.zero;
            heading.rectTransform.sizeDelta = new Vector2(0f, 50f);
            heading.rectTransform.anchoredPosition = new Vector2(54f, -110f);
            heading.alignment = TextAnchor.MiddleLeft;

            BuildFeaturedPreview();

            // Three compact columns leave room for a prominent, live 3D parcel preview.
            const int perRow = 3;
            float rowWidth = perRow * TileWidth + (perRow - 1) * Gap;
            for (int i = 0; i < CargoSkins.All.Count; i++)
            {
                int row = i / perRow, column = i % perRow;
                var at = new Vector2(350f - rowWidth * 0.5f + TileWidth * 0.5f + column * (TileWidth + Gap), -170f - row * (TileHeight + Gap));
                BuildTile(CargoSkins.All[i], at);
            }

            // the note line, Remove Ads and DONE along the bottom
            _note = Label(_card, "Note", "Coins come from delivering levels. Every new star pays!", 28, CozySkin.Teal);
            _note.rectTransform.anchorMin = new Vector2(0.05f, 0f);
            _note.rectTransform.anchorMax = new Vector2(0.95f, 0f);
            _note.rectTransform.pivot = new Vector2(0.5f, 0f);
            _note.rectTransform.offsetMin = _note.rectTransform.offsetMax = Vector2.zero;
            _note.rectTransform.sizeDelta = new Vector2(0f, 44f);
            _note.rectTransform.anchoredPosition = new Vector2(0f, 148f);

            Button ads = WideButton("RemoveAdsButton", CozySkin.Cross, "REMOVE ADS", CozySkin.Wood, new Vector2(-250f, 26f), 460f, out _adsState);
            ads.onClick.AddListener(RemoveAds);
            Button done = WideButton("DoneButton", CozySkin.Check, "DONE", CozySkin.Go, new Vector2(250f, 26f), 360f, out _);
            done.onClick.AddListener(Close);

            // where the player's region asks for it, a way back to their ad privacy choices
            if (StoreServices.Ads.PrivacyOptionsRequired)
            {
                RectTransform link = CozySkin.NewRect("PrivacyLink", _card);
                link.anchorMin = link.anchorMax = link.pivot = new Vector2(1f, 1f);
                link.sizeDelta = new Vector2(250f, 40f);
                link.anchoredPosition = new Vector2(-40f, -116f);
                Image linkFace = link.gameObject.AddComponent<Image>();
                linkFace.color = new Color(1f, 1f, 1f, 0f);
                Button privacy = link.gameObject.AddComponent<Button>();
                privacy.targetGraphic = linkFace;
                Label(link, "Text", "AD PRIVACY", 26, CozySkin.Teal);
                privacy.onClick.AddListener(() =>
                {
                    Tap();
                    StoreServices.Ads.ShowPrivacyOptions(Refresh);
                });
            }

            Refresh();
            if (Application.isPlaying && !FeelSettings.ReducedMotion) FeelTweens.PopIn(_card, 0.85f, 0.25f);
        }

        private void BuildTile(CargoSkin skin, Vector2 at)
        {
            var tile = new Tile();
            RectTransform root = tile.Root = CozySkin.NewRect("Skin_" + skin.Id, _card);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
            root.pivot = new Vector2(0.5f, 1f);
            root.sizeDelta = new Vector2(TileWidth, TileHeight);
            root.anchoredPosition = at;
            tile.Face = root.gameObject.AddComponent<Image>();
            tile.Face.sprite = CozySkin.Panel;
            tile.Face.type = Image.Type.Sliced;
            tile.Face.raycastTarget = true;
            tile.Preview = root.gameObject.AddComponent<Button>();
            tile.Preview.targetGraphic = tile.Face;
            tile.Preview.onClick.AddListener(() => Preview(skin.Id));

            // Each tile shows a render of the real parcel model; no substitute box is shown if the model is unavailable.
            Texture picture = _studio != null ? _studio.TextureOf(skin) : null;
            if (picture != null)
            {
                RectTransform view = CozySkin.NewRect("Parcel3D", root);
                view.anchorMin = new Vector2(0.12f, 0.47f);
                view.anchorMax = new Vector2(0.88f, 0.99f);
                view.offsetMin = view.offsetMax = Vector2.zero;
                var raw = view.gameObject.AddComponent<RawImage>();
                raw.texture = picture;
                raw.raycastTarget = false;
                view.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            }
            Text name = Label(root, "Name", skin.Name.ToUpperInvariant(), 24, CozySkin.Marker);
            name.rectTransform.anchorMin = new Vector2(0.04f, 0.36f);
            name.rectTransform.anchorMax = new Vector2(0.96f, 0.5f);
            name.rectTransform.offsetMin = name.rectTransform.offsetMax = Vector2.zero;

            // the button: a price with a coin, USE, or WORN
            RectTransform button = CozySkin.NewRect("Action", root);
            button.anchorMin = new Vector2(0.08f, 0.05f);
            button.anchorMax = new Vector2(0.92f, 0.34f);
            button.offsetMin = button.offsetMax = Vector2.zero;
            tile.ActionFace = button.gameObject.AddComponent<Image>();
            tile.Action = button.gameObject.AddComponent<Button>();
            tile.Action.targetGraphic = tile.ActionFace;
            tile.ActionText = Label(button, "Label", string.Empty, 30, CozySkin.Paper);
            CozySkin.StyleButton(tile.ActionFace, tile.ActionText);
            tile.Coin = CozySkin.AddImage(tile.ActionText.rectTransform, "Coin", CozySkin.Coin, CozySkin.Gold, new Vector2(0.06f, 0.14f), new Vector2(0.3f, 0.86f));
            tile.Coin.preserveAspect = true;
            tile.Coin.raycastTarget = false;
            string id = skin.Id;
            tile.Action.onClick.AddListener(() => Choose(id));
            _tiles[skin.Id] = tile;
        }

        private void BuildFeaturedPreview()
        {
            RectTransform feature = CozySkin.NewRect("Featured3DPreview", _card);
            feature.anchorMin = feature.anchorMax = new Vector2(0.5f, 1f);
            feature.pivot = new Vector2(0.5f, 1f);
            feature.sizeDelta = new Vector2(500f, 560f);
            feature.anchoredPosition = new Vector2(-450f, -165f);
            Image face = feature.gameObject.AddComponent<Image>();
            face.sprite = CozySkin.Panel;
            face.type = Image.Type.Sliced;
            face.color = CozySkin.KraftLight;
            face.raycastTarget = false;

            RectTransform view = CozySkin.NewRect("LargeLiveParcel", feature);
            view.anchorMin = new Vector2(0.06f, 0.27f);
            view.anchorMax = new Vector2(0.94f, 0.98f);
            view.offsetMin = view.offsetMax = Vector2.zero;
            _heroPreview = view.gameObject.AddComponent<RawImage>();
            _heroPreview.raycastTarget = false;
            _previewUnavailable = Label(view, "PreviewUnavailable", "REAL BOX NOT FOUND", 22, CozySkin.Teal);
            _previewUnavailable.gameObject.SetActive(_studio == null);

            _previewName = Label(feature, "SkinName", string.Empty, 30, CozySkin.Marker);
            _previewName.rectTransform.anchorMin = new Vector2(0.04f, 0.17f);
            _previewName.rectTransform.anchorMax = new Vector2(0.96f, 0.27f);
            _previewName.rectTransform.offsetMin = _previewName.rectTransform.offsetMax = Vector2.zero;
            _previewPrice = Label(feature, "SkinPrice", "Select a parcel to preview", 22, CozySkin.Teal);
            _previewPrice.rectTransform.anchorMin = new Vector2(0.04f, 0.105f);
            _previewPrice.rectTransform.anchorMax = new Vector2(0.96f, 0.17f);
            _previewPrice.rectTransform.offsetMin = _previewPrice.rectTransform.offsetMax = Vector2.zero;

            RectTransform action = CozySkin.NewRect("FeaturedAction", feature);
            action.anchorMin = new Vector2(0.12f, 0.02f);
            action.anchorMax = new Vector2(0.88f, 0.1f);
            action.offsetMin = action.offsetMax = Vector2.zero;
            Image actionFace = action.gameObject.AddComponent<Image>();
            _previewAction = action.gameObject.AddComponent<Button>();
            _previewAction.targetGraphic = actionFace;
            _previewActionText = Label(action, "Label", string.Empty, 26, CozySkin.Paper);
            CozySkin.StyleButton(actionFace, _previewActionText);
            _previewCoin = CozySkin.AddImage(_previewActionText.rectTransform, "Coin", CozySkin.Coin, CozySkin.Gold, new Vector2(0.06f, 0.14f), new Vector2(0.3f, 0.86f));
            _previewCoin.preserveAspect = true;
            _previewCoin.raycastTarget = false;
            _previewAction.onClick.AddListener(() => Choose(_previewId));
        }

        /// <summary>Selects the featured model without buying or equipping it.</summary>
        public void Preview(string skinId)
        {
            CargoSkin skin = CargoSkins.Find(skinId);
            if (skin == null) return;
            _previewId = skin.Id;
            if (_studio != null)
            {
                _studio.SetLive(skin.Id);
                _heroPreview.texture = _studio.LiveTexture;
            }
            _previewUnavailable.gameObject.SetActive(_studio == null);
            Refresh();
        }

        /// <summary>Brings the purse, every tile and Remove Ads up to date.</summary>
        public void Refresh()
        {
            if (_coins == null) return;
            _coins.text = Wallet.Balance.ToString("N0");
            string worn = CargoSkins.Equipped.Id;
            if (_previewId == null) _previewId = worn;
            CargoSkin selected = CargoSkins.Find(_previewId);
            if (selected == null) { _previewId = worn; selected = CargoSkins.Find(worn); }
            if (_studio != null)
            {
                _studio.SetLive(_previewId);
                _heroPreview.texture = _studio.LiveTexture;
            }
            else
            {
                _heroPreview.texture = null;
            }
            _previewUnavailable.gameObject.SetActive(_studio == null);
            _previewName.text = selected.Name.ToUpperInvariant();
            _previewPrice.text = CargoSkins.Owns(selected.Id) ? (selected.Id == worn ? "ON EVERY PARCEL" : "READY TO USE") : "PRICE  " + selected.Price.ToString("N0") + " COINS";
            bool selectedOwned = CargoSkins.Owns(selected.Id), selectedWorn = selected.Id == worn;
            _previewActionText.text = selectedWorn ? "WORN" : selectedOwned ? "USE THIS SKIN" : selected.Price.ToString("N0");
            _previewActionText.alignment = TextAnchor.MiddleCenter;
            _previewActionText.rectTransform.offsetMin = new Vector2(selectedOwned ? CozySkin.LabelPadding : 54f, _previewActionText.rectTransform.offsetMin.y);
            _previewCoin.gameObject.SetActive(!selectedOwned);
            _previewAction.GetComponent<Image>().color = selectedWorn ? CozySkin.Teal : selectedOwned ? CozySkin.Go : Wallet.Balance >= selected.Price ? CozySkin.Wood : CozySkin.Steel;
            _previewAction.interactable = !selectedWorn;
            foreach (CargoSkin skin in CargoSkins.All)
            {
                Tile tile = _tiles[skin.Id];
                bool owned = CargoSkins.Owns(skin.Id), wearing = skin.Id == worn;
                tile.Face.color = skin.Id == _previewId ? CozySkin.Safety : CozySkin.KraftLight;
                tile.Coin.gameObject.SetActive(!owned);
                tile.ActionText.text = wearing ? "WORN" : owned ? "USE" : skin.Price.ToString("N0");
                tile.ActionText.alignment = TextAnchor.MiddleCenter;
                tile.ActionText.rectTransform.offsetMin = new Vector2(owned ? CozySkin.LabelPadding : 50f, tile.ActionText.rectTransform.offsetMin.y);
                tile.ActionFace.color = wearing ? CozySkin.Teal : owned ? CozySkin.Go : Wallet.Balance >= skin.Price ? CozySkin.Wood : CozySkin.Steel;
                tile.Action.interactable = !wearing;
            }
            bool removed = Entitlements.AdsRemoved;
            string price = StoreServices.Purchases.PriceOf(Products.RemoveAds);
            _adsState.text = removed ? "ADS REMOVED" : StoreServices.Purchases.Ready && price != null ? "REMOVE ADS  " + price : "REMOVE ADS" + '\n' + StoreSoon;
        }

        /// <summary>A tile, for tests: its button and the words on it.</summary>
        public Button ActionOf(string skinId) { return _tiles[skinId].Action; }
        public string ActionTextOf(string skinId) { return _tiles[skinId].ActionText.text; }
        public string AdsText => _adsState.text;

        // ---------- parts ----------

        private Button WideButton(string name, Sprite icon, string word, Color colour, Vector2 at, float width, out Text label)
        {
            RectTransform rect = CozySkin.NewRect(name, _card);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(width, 110f);
            rect.anchoredPosition = at;
            var face = rect.gameObject.AddComponent<Image>();
            face.color = colour;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            label = Label(rect, "Label", word, 30, CozySkin.Paper);
            CozySkin.StyleButton(face, label);
            label.rectTransform.offsetMin = new Vector2(label.rectTransform.offsetMin.x + 70f, label.rectTransform.offsetMin.y);
            Image glyph = CozySkin.AddImage(rect, "Icon", icon, CozySkin.Paper, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            glyph.preserveAspect = true;
            glyph.raycastTarget = false;
            glyph.rectTransform.sizeDelta = new Vector2(54f, 54f);
            glyph.rectTransform.anchoredPosition = new Vector2(52f, 4f);
            button.onClick.AddListener(() =>
            {
                if (Application.isPlaying) FeelTweens.PunchScale(button.transform, 0.07f, 0.22f);
            });
            return button;
        }

        private static Text Label(RectTransform parent, string name, string text, int size, Color colour)
        {
            RectTransform rect = CozySkin.NewRect(name, parent);
            CozySkin.Inset(rect, 0f);
            var label = rect.gameObject.AddComponent<Text>();
            label.text = text;
            label.fontSize = size;
            label.color = colour;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            CozySkin.StyleText(label, true);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Min(size, 16);
            label.resizeTextMaxSize = size;
            return label;
        }
    }
}
