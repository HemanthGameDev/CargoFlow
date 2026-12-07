using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CargoFlow.Gameplay.UI
{
    /// <summary>
    /// Makes a cozy button feel pushed: while a finger is on it the face drops onto its lip (a sprite with a thinner lip)
    /// and the label goes down with it. Purely visual; the button's own click still decides what happens.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PressDepth : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private Image _image;
        private RectTransform _content;
        private Sprite _up, _down;
        private float _lip, _pressedLip;
        private Selectable _selectable;

        public bool Pressed { get; private set; }

        public void Init(Image image, RectTransform content, Sprite up, Sprite down, float lip, float pressedLip)
        {
            _image = image;
            _content = content;
            _up = up;
            _down = down;
            _lip = lip;
            _pressedLip = pressedLip;
            _selectable = GetComponent<Selectable>();
            SetPressed(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
            if (_selectable != null && !_selectable.IsInteractable()) return;
            SetPressed(true);
        }

        public void OnPointerUp(PointerEventData eventData) { SetPressed(false); }

        public void OnPointerExit(PointerEventData eventData) { SetPressed(false); }

        private void OnDisable() { SetPressed(false); }

        /// <summary>Shows the button up or pushed down.</summary>
        public void SetPressed(bool pressed)
        {
            Pressed = pressed;
            if (_image != null && _up != null) _image.sprite = pressed && _down != null ? _down : _up;
            if (_content == null) return;
            // the label sits on the face, above the lip; pushed, the face is lower by what the lip lost
            float drop = pressed ? _lip - _pressedLip : 0f;
            float bottom = pressed ? _pressedLip : _lip;
            _content.offsetMin = new Vector2(_content.offsetMin.x, bottom);
            _content.offsetMax = new Vector2(_content.offsetMax.x, -drop);
        }
    }
}
