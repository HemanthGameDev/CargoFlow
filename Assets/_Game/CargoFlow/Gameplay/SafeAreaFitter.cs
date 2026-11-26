using UnityEngine;
using UnityEngine.EventSystems;

namespace CargoFlow.Gameplay
{
    /// <summary>Fits this RectTransform to Screen.safeArea. Re-applies when the canvas size changes (rotation, resize); no polling.</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : UIBehaviour
    {
        private RectTransform _rect;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreen;

        protected override void OnEnable()
        {
            base.OnEnable();
            Apply();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            Apply();
        }

        private void Apply()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            if (_rect == null) _rect = (RectTransform)transform;

            Rect safe = Screen.safeArea;
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (safe == _lastSafeArea && screen == _lastScreen) return;
            _lastSafeArea = safe;
            _lastScreen = screen;

            _rect.anchorMin = new Vector2(safe.xMin / screen.x, safe.yMin / screen.y);
            _rect.anchorMax = new Vector2(safe.xMax / screen.x, safe.yMax / screen.y);
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
        }
    }
}
