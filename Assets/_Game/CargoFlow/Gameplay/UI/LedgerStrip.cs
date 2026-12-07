using CargoFlow.Gameplay.Feel;
using CargoFlow.Simulation.Run;
using UnityEngine;
using UnityEngine.UI;

namespace CargoFlow.Gameplay.UI
{
    /// <summary>
    /// A row of parcel chips that reads a run's <see cref="DeliveryLedger"/> at a glance: one chip per parcel in manifest
    /// order, showing its package letter on its type colour, with a badge whose shape says what happened (tick =
    /// delivered, cross = the parcel that ended the run, dot = not delivered). Shape carries the meaning; colour only
    /// supports it. Built once per result, so it allocates nothing while a run plays.
    /// </summary>
    public sealed class LedgerStrip : MonoBehaviour
    {
        /// <summary>More parcels than this collapse into a "delivered / total" line.</summary>
        public const int MaxChips = 10;

        private const float ChipSize = 60f, Gap = 12f;

        private RectTransform _row;
        private Text _summary;

        /// <summary>The chips shown by the last Show call, in order; for tests.</summary>
        public int ChipCount => _row != null ? _row.childCount : 0;

        public static LedgerStrip Create(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
        {
            RectTransform rect = CozySkin.NewRect(name, parent);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var strip = rect.gameObject.AddComponent<LedgerStrip>();
            strip._row = CozySkin.NewRect("Chips", rect);
            strip._row.anchorMin = strip._row.anchorMax = new Vector2(0.5f, 0.5f);
            strip._row.pivot = new Vector2(0.5f, 0.5f);
            strip._summary = NewText(rect, "Summary", 30, CozySkin.Ink);
            strip._summary.gameObject.SetActive(false);
            return strip;
        }

        public void Show(DeliveryLedger ledger)
        {
            for (int i = _row.childCount - 1; i >= 0; i--)
            {
                Transform child = _row.GetChild(i);
                child.SetParent(null, false);
                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
            }
            if (ledger == null || ledger.Total == 0)
            {
                _summary.gameObject.SetActive(false);
                return;
            }
            if (ledger.Total > MaxChips)
            {
                _summary.gameObject.SetActive(true);
                _summary.text = "DELIVERED " + ledger.DeliveredCount + " / " + ledger.Total;
                return;
            }
            _summary.gameObject.SetActive(false);

            float width = ledger.Total * ChipSize + (ledger.Total - 1) * Gap;
            _row.sizeDelta = new Vector2(width, ChipSize);
            // a narrow panel shrinks the whole row rather than clipping chips
            float room = ((RectTransform)transform).rect.width;
            float scale = room > 0f && width + ChipSize * 0.3f > room ? room / (width + ChipSize * 0.3f) : 1f;
            _row.localScale = new Vector3(scale, scale, 1f);
            for (int i = 0; i < ledger.Total; i++)
                AddChip(ledger.Entries[i], i, -width * 0.5f + ChipSize * 0.5f + i * (ChipSize + Gap));
        }

        private void AddChip(LedgerEntry entry, int index, float x)
        {
            PackageType type = entry.PackageTypeId != null ? PackageCatalogue.Standard.Find(entry.PackageTypeId) : null;
            Color face = type != null ? type.Colour : CozySkin.Kraft;
            bool reached = entry.Succeeded || entry.CausedFailure;

            RectTransform chip = CozySkin.NewRect("Chip" + index, _row);
            chip.anchorMin = chip.anchorMax = new Vector2(0.5f, 0.5f);
            chip.sizeDelta = new Vector2(ChipSize, ChipSize);
            chip.anchoredPosition = new Vector2(x, 0f);
            var body = chip.gameObject.AddComponent<Image>();
            body.sprite = CozySkin.Panel;
            body.type = Image.Type.Sliced;
            body.color = reached ? face : new Color(face.r, face.g, face.b, 0.45f);
            body.raycastTarget = false;

            if (type != null)
            {
                Text letter = NewText(chip, "Letter", 34, CozySkin.Paper);
                letter.text = type.Letter.ToString();
            }
            else
            {
                CozySkin.AddImage(chip, "Box", CozySkin.Box, Color.white, new Vector2(0.14f, 0.14f), new Vector2(0.86f, 0.86f));
            }

            Sprite mark = entry.Succeeded ? CozySkin.Check : entry.CausedFailure ? CozySkin.Cross : CozySkin.Dot;
            Color badgeColour = entry.Succeeded ? CozySkin.Go : entry.CausedFailure ? CozySkin.Terracotta : CozySkin.Steel;
            Image badge = CozySkin.AddImage(chip, "Badge", FeelSprites.Circle, badgeColour, new Vector2(0.58f, -0.12f), new Vector2(1.12f, 0.42f));
            badge.preserveAspect = true;
            Image icon = CozySkin.AddImage((RectTransform)badge.transform, "Mark", mark, CozySkin.Paper, new Vector2(0.18f, 0.18f), new Vector2(0.82f, 0.82f));
            icon.name = entry.Succeeded ? "Delivered" : entry.CausedFailure ? "Failed" : "Pending";
        }

        private static Text NewText(RectTransform parent, string name, int size, Color colour)
        {
            RectTransform rect = CozySkin.NewRect(name, parent);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = rect.gameObject.AddComponent<Text>();
            CozySkin.StyleText(text, true);
            text.fontSize = size;
            text.color = colour;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            return text;
        }
    }
}
