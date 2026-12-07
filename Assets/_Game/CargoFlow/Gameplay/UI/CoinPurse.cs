using System;
using CargoFlow.Gameplay.Feel;
using UnityEngine;
using UnityEngine.UI;

namespace CargoFlow.Gameplay.UI
{
    /// <summary>
    /// The coin purse in a level's corner: a pill with a coin and the balance. Coins won on the win card fly into it
    /// one by one and the count ticks up as each lands, so the player sees where their coins go.
    /// </summary>
    public sealed class CoinPurse : MonoBehaviour
    {
        public const float Width = 210f, Height = 72f;

        private Text _count;
        private RectTransform _coin;
        private int _shown;

        /// <summary>The number the purse shows right now (it lags the wallet while coins are in the air).</summary>
        public int Shown => _shown;

        public string CountText => _count != null ? _count.text : null;

        /// <summary>Where flying coins land.</summary>
        public RectTransform Target => _coin;

        public static CoinPurse Create(RectTransform parent, int balance)
        {
            RectTransform rect = CozySkin.NewRect("CoinPurse", parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(Width, Height);
            var face = rect.gameObject.AddComponent<Image>();
            face.sprite = CozySkin.Panel;
            face.type = Image.Type.Sliced;
            face.color = CozySkin.KraftLight;
            face.raycastTarget = false;
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.2f);
            shadow.effectDistance = new Vector2(0f, -4f);

            var purse = rect.gameObject.AddComponent<CoinPurse>();
            Image coin = CozySkin.AddImage(rect, "Coin", CozySkin.Coin, CozySkin.Gold, new Vector2(0.04f, 0.1f), new Vector2(0.34f, 0.9f));
            coin.preserveAspect = true;
            coin.raycastTarget = false;
            purse._coin = coin.rectTransform;

            RectTransform label = CozySkin.NewRect("Count", rect);
            label.anchorMin = new Vector2(0.34f, 0f);
            label.anchorMax = new Vector2(0.96f, 1f);
            label.offsetMin = label.offsetMax = Vector2.zero;
            purse._count = label.gameObject.AddComponent<Text>();
            purse._count.fontSize = 36;
            CozySkin.StyleText(purse._count, true);
            purse._count.color = CozySkin.Marker;
            purse._count.alignment = TextAnchor.MiddleCenter;
            purse._count.horizontalOverflow = HorizontalWrapMode.Overflow;
            purse._count.raycastTarget = false;
            purse.Show(balance);
            return purse;
        }

        public void Show(int value)
        {
            _shown = Mathf.Max(0, value);
            _count.text = Format(_shown);
        }

        /// <summary>One coin landed: the count goes up by its worth and the coin icon bumps.</summary>
        public void Land(int worth)
        {
            Show(_shown + worth);
            if (Application.isPlaying)
            {
                FeelTweens.PunchScale(_coin, 0.25f, 0.2f);
                FeelTweens.PunchScale(transform, 0.05f, 0.2f);
            }
        }

        public static string Format(int value)
        {
            return value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Coins flying from one place on screen into the purse, along gentle arcs, a few at a time.</summary>
    public static class CoinFlight
    {
        public const int MaxCoins = 12;

        /// <summary>
        /// How many coins fly for an amount and what each is worth: never more than <see cref="MaxCoins"/>, never a coin
        /// worth nothing, and together exactly the amount.
        /// </summary>
        public static int[] Split(int amount, int maxCoins = MaxCoins)
        {
            if (amount <= 0) return new int[0];
            int count = Mathf.Clamp(amount / 5, 1, Mathf.Max(1, maxCoins));
            count = Mathf.Min(count, amount);
            var worth = new int[count];
            int each = amount / count, extra = amount % count;
            for (int i = 0; i < count; i++) worth[i] = each + (i < extra ? 1 : 0);
            return worth;
        }

        /// <summary>
        /// Flies the amount from <paramref name="from"/> into the purse. <paramref name="landed"/> is called per coin with
        /// its sequence number; <paramref name="done"/> after the last one. With calm motion the coins take a straight,
        /// quicker path.
        /// </summary>
        public static void Fly(RectTransform layer, RectTransform from, CoinPurse purse, int amount, float delay,
            Action<int> landed = null, Action done = null)
        {
            int[] worth = Split(amount);
            if (worth.Length == 0 || layer == null || purse == null)
            {
                done?.Invoke();
                return;
            }
            bool calm = FeelSettings.ReducedMotion;
            Vector2 start = LocalPoint(layer, from), end = LocalPoint(layer, purse.Target);
            const float gap = 0.07f;
            float flight = calm ? 0.35f : 0.6f;
            for (int i = 0; i < worth.Length; i++)
            {
                int index = i, value = worth[i];
                Image coin = CozySkin.AddImage(layer, "FlyingCoin", CozySkin.Coin, CozySkin.Gold, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                RectTransform rect = coin.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(54f, 54f);
                coin.preserveAspect = true;
                coin.raycastTarget = false;
                rect.SetAsLastSibling();
                // each coin bursts out a little from the sticker, then arcs to the purse
                float angle = (index * 137.5f) * Mathf.Deg2Rad;
                Vector2 burst = start + (calm ? Vector2.zero : new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 70f);
                Vector2 control = Vector2.Lerp(burst, end, 0.5f) + (calm ? Vector2.zero : new Vector2(0f, 220f + 20f * (index % 3)));
                rect.anchoredPosition = start;
                rect.localScale = Vector3.zero;
                float wait = delay + index * gap;
                FeelTweens.Run(rect, flight, t =>
                {
                    float e = Ease.InOutSine(t);
                    Vector2 a = Vector2.Lerp(start, burst, Mathf.Clamp01(t * 4f));
                    Vector2 p = Vector2.Lerp(Vector2.Lerp(a, control, e), Vector2.Lerp(control, end, e), e);
                    rect.anchoredPosition = p;
                    float s = t < 0.15f ? t / 0.15f : Mathf.Lerp(1f, 0.6f, (t - 0.15f) / 0.85f);
                    rect.localScale = Vector3.one * s;
                    rect.localRotation = Quaternion.Euler(0f, 0f, (calm ? 0f : 360f) * t);
                }, wait, () =>
                {
                    if (rect != null) UnityEngine.Object.Destroy(rect.gameObject);
                    if (purse != null) purse.Land(value);
                    landed?.Invoke(index);
                    if (index == worth.Length - 1) done?.Invoke();
                });
            }
        }

        private static Vector2 LocalPoint(RectTransform layer, RectTransform target)
        {
            Vector3 world = target.TransformPoint(target.rect.center);
            return (Vector2)layer.InverseTransformPoint(world) - layer.rect.center;
        }
    }
}
