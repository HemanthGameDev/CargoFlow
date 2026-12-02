using System.Collections.Generic;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Turns a mouse click or touch into a board cell and passes it to the PlanSession. One Input System action bound
    /// to &lt;Pointer&gt;/press covers mouse, touch and pen without polling. Presses that land on UI are ignored.
    /// The screen point is intersected with the y = 0 ground plane mathematically; no physics is involved.
    /// </summary>
    public sealed class PlanInputController : MonoBehaviour
    {
        private PlanSession _session;
        private Camera _camera;
        private int _width;
        private int _height;
        private InputAction _press;
        private readonly List<RaycastResult> _uiHits = new List<RaycastResult>();

        public void Init(PlanSession session, Camera camera)
        {
            _session = session;
            _camera = camera;
            _width = session.Plan.Setup.Width;
            _height = session.Plan.Setup.Height;

            _press = new InputAction("Press", InputActionType.Button, "<Pointer>/press");
            _press.performed += OnPress;
            _press.Enable();
        }

        /// <summary>Board taps edit the plan, so they are switched off while a run is active.</summary>
        public void SetActive(bool active)
        {
            if (_press == null) return;
            if (active) _press.Enable(); else _press.Disable();
        }

        private void OnDestroy()
        {
            if (_press == null) return;
            _press.performed -= OnPress;
            _press.Disable();
            _press.Dispose();
        }

        private void OnPress(InputAction.CallbackContext context)
        {
            var pointer = context.control.device as Pointer;
            if (pointer == null) return;

            Vector2 screen = pointer.position.ReadValue();
            if (IsOverUi(screen)) return;

            GridPos cell;
            bool onBoard = TryScreenToCell(screen, out cell);
            _session.Tap(onBoard ? (GridPos?)cell : null);
        }

        private bool TryScreenToCell(Vector2 screen, out GridPos cell)
        {
            cell = default(GridPos);
            var ground = new Plane(Vector3.up, Vector3.zero);
            Ray ray = _camera.ScreenPointToRay(screen);
            float distance;
            if (!ground.Raycast(ray, out distance)) return false;

            Vector3 hit = ray.GetPoint(distance);
            return GridMapper.TryWorldToCell(hit.x, hit.z, _width, _height, out cell);
        }

        private bool IsOverUi(Vector2 screen)
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null) return false;

            var data = new PointerEventData(eventSystem) { position = screen };
            _uiHits.Clear();
            eventSystem.RaycastAll(data, _uiHits);
            return _uiHits.Count > 0;
        }
    }
}
