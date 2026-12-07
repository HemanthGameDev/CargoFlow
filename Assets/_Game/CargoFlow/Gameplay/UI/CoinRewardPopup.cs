using System;
using CargoFlow.Gameplay.Feel;
using UnityEngine;
using UnityEngine.UI;

namespace CargoFlow.Gameplay.UI
{
    /// <summary>
    /// The coin reward popup after a win that paid coins: a pile of coins on turning rays, "+50", and COLLECT. When a
    /// rewarded ad is ready it also offers "x2 COINS" (marked AD, so it is never a surprise). Watching it doubles the
    /// amount only when the ad confirms the reward; then the coins are collected by themselves. The popup covers the
    /// win card until the player collects, so the coins are always seen going into the purse.
    /// The wallet is paid before the popup opens (nothing is lost if the app closes); the popup only shows it.
    /// </summary>
    public sealed class CoinRewardPopup : MonoBehaviour
    {
        public const float CardWidth = 560f, CardHeight = 500f;

        private static readonly Color Ink = CozySkin.Marker;

        private int _amount;
        private Text _amountText, _note;
        private Button _collect, _double;
        private RectTransform _pile, _rays;
        private Func<bool> _canDouble;
        private Action<Action<bool>> _watchAd;
        private Action<int, RectTransform> _collected;
        private bool _done, _doubled;

        /// <summary>The coins the popup shows now (doubled after a watched ad).</summary>
        public int Amount => _amount;

        /// <summary>True while the x2 offer is on show and can be tapped.</summary>
        public bool OffersDouble => _double != null && _double.gameObject.activeSelf && _double.interactable;

        public string AmountText => _amountText != null ? _amountText.text : null;

        /// <summary>
        /// Opens the popup on <paramref name="layer"/> (a full-screen RectTransform such as the HUD's safe area).
        /// <paramref name="canDouble"/> says whether the x2 ad is ready; <paramref name="watchAd"/> shows it and answers
        /// true only when the reward was earned (it also pays the extra coins); <paramref name="collected"/> gets the final
        /// amount and where the coins should fly from.
        /// </summary>
        public static CoinRewardPopup Open(RectTransform layer, int amount, Func<bool> canDouble,
            Action<Action<bool>> watchAd, Action<int, RectTransform> collected)
        {
            RectTransform root = CozySkin.NewRect("CoinRewardPopup", layer);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            root.SetAsLastSibling();
            var popup = root.gameObject.AddComponent<CoinRewardPopup>();
            popup._amount = Mathf.Max(0, amount);
            popup._canDouble = canDouble;
            popup._watchAd = watchAd;
            popup._collected = collected;
            popup.Build(root);
            return popup;
        }

        private void Build(RectTransform root)
        {
            // a soft dim that also catches taps meant for the card beneath
            var dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0.08f, 0.05f, 0.03f, 0.45f);

            RectTransform card = CozySkin.NewRect("Card", root);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(CardWidth, CardHeight);
            CozySkin.Card(card, CozySkin.Paper, 0f, CozySkin.Kraft);

            // ribbon title
            RectTransform ribbon = CozySkin.NewRect("Ribbon", card);
            ribbon.anchorMin = new Vector2(0.08f, 0.86f);
            ribbon.anchorMax = new Vector2(0.92f, 1.04f);
            ribbon.offsetMin = ribbon.offsetMax = Vector2.zero;
            var ribbonFace = ribbon.gameObject.AddComponent<Image>();
            ribbonFace.sprite = CozySkin.Ribbon;
            ribbonFace.type = Image.Type.Sliced;
            ribbonFace.color = CozySkin.Terracotta;
            ribbonFace.raycastTarget = false;
            Label(ribbon, "Title", "COINS EARNED!", 38, CozySkin.Paper, Vector2.zero, Vector2.one);

            // rays and a pile of coins
            _rays = CozySkin.AddImage(card, "Rays", CozySkin.Rays, new Color(CozySkin.Gold.r, CozySkin.Gold.g, CozySkin.Gold.b, 0.55f),
                new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f)).rectTransform;
            _rays.sizeDelta = new Vector2(360f, 360f);
            _rays.GetComponent<Image>().raycastTarget = false;

            _pile = CozySkin.NewRect("Pile", card);
            _pile.anchorMin = _pile.anchorMax = new Vector2(0.5f, 0.6f);
            _pile.sizeDelta = new Vector2(240f, 170f);
            // three, two, one: a little pyramid of the game's own coin icon
            Vector2[] at = { new Vector2(-70f, -48f), new Vector2(0f, -52f), new Vector2(70f, -48f), new Vector2(-36f, 4f), new Vector2(36f, 2f), new Vector2(0f, 54f) };
            for (int i = 0; i < at.Length; i++)
            {
                Image coin = CozySkin.AddImage(_pile, "Coin" + i, CozySkin.Coin, CozySkin.Gold, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                coin.rectTransform.sizeDelta = new Vector2(96f, 96f);
                coin.rectTransform.anchoredPosition = at[i];
                coin.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? -1f : 1f) * (6f + 4f * i));
                coin.preserveAspect = true;
                coin.raycastTarget = false;
                var shadow = coin.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.35f, 0.22f, 0.05f, 0.45f);
                shadow.effectDistance = new Vector2(0f, -5f);
            }

            _amountText = Label(card, "Amount", "+" + _amount, 64, Ink, new Vector2(0.1f, 0.25f), new Vector2(0.9f, 0.40f));
            _note = Label(card, "Note", string.Empty, 22, CozySkin.Terracotta, new Vector2(0.1f, 0.205f), new Vector2(0.9f, 0.255f));

            bool offer = _canDouble != null && _canDouble();
            _collect = AddButton(card, "CollectButton", "COLLECT", CozySkin.Go, CozySkin.Paper,
                offer ? new Vector2(0.52f, 0.05f) : new Vector2(0.22f, 0.05f), offer ? new Vector2(0.94f, 0.2f) : new Vector2(0.78f, 0.2f));
            _collect.onClick.AddListener(Collect);
            _double = AddButton(card, "DoubleButton", "x2 COINS", CozySkin.Gold, Ink, new Vector2(0.06f, 0.05f), new Vector2(0.48f, 0.2f));
            _double.onClick.AddListener(WatchForDouble);
            // a small AD tag on its corner so it is clear what the button does
            RectTransform tag = CozySkin.NewRect("AdTag", _double.transform);
            tag.anchorMin = tag.anchorMax = new Vector2(1f, 1f);
            tag.sizeDelta = new Vector2(62f, 34f);
            tag.anchoredPosition = new Vector2(-14f, -4f);
            var tagFace = tag.gameObject.AddComponent<Image>();
            tagFace.sprite = CozySkin.Panel;
            tagFace.type = Image.Type.Sliced;
            tagFace.color = CozySkin.Teal;
            tagFace.raycastTarget = false;
            Image play = CozySkin.AddImage(tag, "Play", CozySkin.Play, CozySkin.Paper, new Vector2(0.08f, 0.15f), new Vector2(0.42f, 0.85f));
            play.preserveAspect = true;
            play.raycastTarget = false;
            Label(tag, "Text", "AD", 20, CozySkin.Paper, new Vector2(0.4f, 0f), new Vector2(0.98f, 1f));
            _double.gameObject.SetActive(offer);

            if (Application.isPlaying && !FeelSettings.ReducedMotion)
            {
                FeelTweens.PopIn(card, 0.6f, 0.3f);
                FeelTweens.PopIn(_pile, 0.3f, 0.35f, 0.15f);
            }
        }

        private void Update()
        {
            if (_rays != null && !FeelSettings.ReducedMotion) _rays.Rotate(0f, 0f, -18f * Time.unscaledDeltaTime);
        }

        /// <summary>The x2 button: shows the ad; doubles only when the reward was earned.</summary>
        public void WatchForDouble()
        {
            if (_done || _doubled || !OffersDouble || _watchAd == null) return;
            _double.interactable = false;
            _collect.interactable = false;
            _note.text = string.Empty;
            _watchAd(earned =>
            {
                if (this == null) return;
                _collect.interactable = true;
                if (!earned)
                {
                    _double.interactable = _canDouble != null && _canDouble();
                    _note.text = "No reward this time. Your coins are safe.";
                    return;
                }
                _doubled = true;
                int before = _amount;
                _amount *= 2;
                _double.gameObject.SetActive(false);
                CenterCollect();
                if (Application.isPlaying && !FeelSettings.ReducedMotion)
                {
                    int target = _amount;
                    FeelTweens.Run(_amountText, 0.5f, t => _amountText.text = "+" + Mathf.RoundToInt(Mathf.Lerp(before, target, t)), 0f,
                        () => _amountText.text = "+" + target);
                    FeelTweens.PunchScale(_pile, 0.2f, 0.35f);
                    FeelTweens.Run(_amountText, 0.01f, t => { }, 0.9f, Collect); // collected by itself after the count
                }
                else
                {
                    _amountText.text = "+" + _amount;
                    Collect();
                }
            });
        }

        /// <summary>COLLECT: hands the amount over (the coins fly from the pile) and closes.</summary>
        public void Collect()
        {
            if (_done) return;
            _done = true;
            _collected?.Invoke(_amount, _pile);
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        private void CenterCollect()
        {
            var rect = (RectTransform)_collect.transform;
            rect.anchorMin = new Vector2(0.22f, 0.05f);
            rect.anchorMax = new Vector2(0.78f, 0.2f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Text Label(RectTransform parent, string name, string content, int size, Color colour, Vector2 min, Vector2 max)
        {
            RectTransform rect = CozySkin.NewRect(name, parent);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = rect.gameObject.AddComponent<Text>();
            text.fontSize = size;
            CozySkin.StyleText(text, true);
            text.color = colour;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Min(16, size);
            text.resizeTextMaxSize = size;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        private static Button AddButton(RectTransform parent, string name, string word, Color face, Color ink, Vector2 min, Vector2 max)
        {
            RectTransform rect = CozySkin.NewRect(name, parent);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = rect.gameObject.AddComponent<Image>();
            image.color = face;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Text label = Label(rect, "Label", word, 34, ink, Vector2.zero, Vector2.one);
            CozySkin.StyleButton(image, label); // lip face and press depth
            return button;
        }
    }
}
