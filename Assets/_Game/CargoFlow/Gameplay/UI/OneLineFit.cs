using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CargoFlow.Gameplay.UI
{
    /// <summary>
    /// Keeps a one-word label on one line. uGUI's best fit is happy to break a long word in two ("STRAIGH / T") when that
    /// fits the box; this caps the label's size at the largest one at which the whole word fits the width, and leaves
    /// best fit to do the rest. Labels with spaces still wrap between words as before. Presentation only.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public sealed class OneLineFit : UIBehaviour
    {
        private const int Smallest = 12;

        private Text _text;
        private int _largest;
        private string _fitted;
        private float _fittedWidth;

        /// <summary>Fits <paramref name="text"/> to its width, never larger than <paramref name="largest"/>.</summary>
        public static OneLineFit On(Text text, int largest)
        {
            OneLineFit fit = text.GetComponent<OneLineFit>() ?? text.gameObject.AddComponent<OneLineFit>();
            fit._text = text;
            fit._largest = largest;
            fit._fitted = null;
            fit.Fit();
            return fit;
        }

        /// <summary>The largest size at which this word, measured at <paramref name="measuredSize"/> as
        /// <paramref name="measuredWidth"/> wide, fits <paramref name="width"/>.</summary>
        public static int SizeFor(float width, float measuredWidth, int measuredSize, int smallest)
        {
            if (measuredWidth <= 0f || width <= 0f) return measuredSize;
            int size = Mathf.FloorToInt(measuredSize * width / measuredWidth);
            return Mathf.Clamp(size, smallest, measuredSize);
        }

        protected override void OnEnable() { base.OnEnable(); Fit(); }

        protected override void OnRectTransformDimensionsChange() { Fit(); }

        private void LateUpdate()
        {
            if (_text != null && (_text.text != _fitted || !Mathf.Approximately(_text.rectTransform.rect.width, _fittedWidth))) Fit();
        }

        private void Fit()
        {
            if (_text == null) _text = GetComponent<Text>();
            if (_text == null || _largest <= 0) return;
            string word = _text.text;
            float width = _text.rectTransform.rect.width;
            _fitted = word;
            _fittedWidth = width;
            if (string.IsNullOrEmpty(word) || word.Trim().IndexOf(' ') >= 0 || width <= 0f || _text.font == null)
            {
                _text.resizeTextMaxSize = _largest;
                return;
            }
            TextGenerationSettings settings = _text.GetGenerationSettings(new Vector2(float.MaxValue, float.MaxValue));
            settings.fontSize = _largest;
            settings.resizeTextForBestFit = false;
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            settings.scaleFactor = 1f;
            float measured = _text.cachedTextGeneratorForLayout.GetPreferredWidth(word, settings);
            int size = SizeFor(width * 0.96f, measured, _largest, Smallest);
            _text.resizeTextMaxSize = size;
            if (_text.resizeTextMinSize > size) _text.resizeTextMinSize = size; // a whole word a little smaller beats half a word
        }
    }
}
