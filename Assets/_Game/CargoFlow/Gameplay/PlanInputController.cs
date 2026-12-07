using System;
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
    /// The screen point is cast from the camera onto the horizontal board surface and the hit is turned into a cell by
    /// GridMapper; it works for any camera projection and no physics is involved. Two optional refinements: a tap on a
    /// machine with a CellHitTarget selects that machine's cell, and a buildable cell drawn shallower than the minimum
    /// touch depth also takes taps just beyond its edge, only from cells that cannot be built on. A second action on
    /// &lt;Pointer&gt;/position reports the cell under the pointer, for hover and touch feedback only.
    /// </summary>
    public sealed class PlanInputController : MonoBehaviour
    {
        private PlanSession _session;
        private Camera _camera;
        private int _width;
        private int _height;
        private InputAction _press;
        private InputAction _move;
        private float _surfaceHeight;
        private Action<GridPos?> _pointed;
        private readonly List<RaycastResult> _uiHits = new List<RaycastResult>();
        private IReadOnlyList<CellHitTarget> _targets;
        private float _minimumDepth;

        /// <summary>Recommended smallest touch target, in density-independent pixels.</summary>
        public const float MinimumTouchDp = 48f;

        /// <summary>The recommended touch depth in screen pixels. Screens that report no DPI count as 400 dp wide.</summary>
        public static float TouchPixels(float dpi, int width, int height)
        {
            float perDp = dpi > 0f ? dpi / 160f : Mathf.Min(width, height) / 400f;
            return MinimumTouchDp * perDp;
        }

        /// <param name="targets">Machines that are tapped where they are drawn.</param>
        /// <param name="minimumDepth">Smallest on-screen depth of a buildable cell's touch target, in pixels; 0 is off.</param>
        public void SetTouchAids(IReadOnlyList<CellHitTarget> targets, float minimumDepth)
        {
            _targets = targets;
            _minimumDepth = minimumDepth;
        }

        /// <param name="surfaceHeight">World height of the surface the cells lie on.</param>
        /// <param name="pointed">Optional: told which cell is under the pointer (null off the board or over UI).</param>
        public void Init(PlanSession session, Camera camera, float surfaceHeight = 0f, Action<GridPos?> pointed = null)
        {
            _surfaceHeight = surfaceHeight;
            _pointed = pointed;
            _session = session;
            _camera = camera;
            _width = session.Plan.Setup.Width;
            _height = session.Plan.Setup.Height;

            _press = new InputAction("Press", InputActionType.Button, "<Pointer>/press");
            _press.performed += OnPress;
            _press.Enable();

            if (_pointed == null) return;
            _move = new InputAction("Point", InputActionType.PassThrough, "<Pointer>/position");
            _move.performed += OnMove;
            _move.Enable();
        }

        /// <summary>Board taps edit the plan, so they are switched off while a run is active.</summary>
        public void SetActive(bool active)
        {
            if (_press == null) return;
            if (active) _press.Enable(); else _press.Disable();
            if (_move == null) return;
            if (active) _move.Enable(); else _move.Disable();
        }

        private void OnDestroy()
        {
            if (_press == null) return;
            _press.performed -= OnPress;
            _press.Disable();
            _press.Dispose();
            if (_move == null) return;
            _move.performed -= OnMove;
            _move.Disable();
            _move.Dispose();
        }

        private void OnMove(InputAction.CallbackContext context)
        {
            Report(context.ReadValue<Vector2>());
        }

        private void Report(Vector2 screen)
        {
            if (_pointed == null) return;
            GridPos cell = default(GridPos);
            bool onBoard = !IsOverUi(screen) && TryScreenToCell(screen, out cell);
            _pointed(onBoard ? (GridPos?)cell : null);
        }

        private void OnPress(InputAction.CallbackContext context)
        {
            var pointer = context.control.device as Pointer;
            if (pointer == null) return;

            Vector2 screen = pointer.position.ReadValue();
            if (IsOverUi(screen)) return;

            Report(screen);
            GridPos cell;
            bool onBoard = TryScreenToCell(screen, out cell);
            _session.Tap(onBoard ? (GridPos?)cell : null);
        }

        /// <summary>The board cell a tap at this screen point (pixels) selects, if any.</summary>
        public bool TryScreenToCell(Vector2 screen, out GridPos cell)
        {
            if (TryMachineCell(screen, out cell)) return true;
            bool onBoard = TryFloorCell(screen, out cell);
            if (_minimumDepth <= 0f || (onBoard && _session.Plan.Setup.IsBuildable(cell))) return onBoard;

            GridPos near;
            if (!TryShallowNeighbour(screen, out near)) return onBoard;
            cell = near;
            return true;
        }

        private bool TryMachineCell(Vector2 screen, out GridPos cell)
        {
            cell = default(GridPos);
            if (_targets == null || _targets.Count == 0) return false;

            Ray ray = _camera.ScreenPointToRay(screen);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < _targets.Count; i++)
            {
                float distance;
                GridPos own;
                if (_targets[i] == null || !_targets[i].Raycast(ray, out distance) || distance >= nearest) continue;
                if (!_targets[i].TryGetCell(_width, _height, out own)) continue;
                nearest = distance;
                cell = own;
            }
            return !float.IsPositiveInfinity(nearest);
        }

        // A buildable cell whose drawn depth is under the minimum reaches (minimum - depth) / 2 further up and down.
        private bool TryShallowNeighbour(Vector2 screen, out GridPos cell)
        {
            cell = default(GridPos);
            float best = float.PositiveInfinity;
            for (int x = 0; x < _width; x++)
            {
                for (int y = 0; y < _height; y++)
                {
                    var candidate = new GridPos(x, y);
                    if (!_session.Plan.Setup.IsBuildable(candidate)) continue;

                    float wx, wz;
                    GridMapper.CellCenter(candidate, out wx, out wz);
                    Vector2 front = _camera.WorldToScreenPoint(new Vector3(wx, _surfaceHeight, wz - 0.5f));
                    Vector2 back = _camera.WorldToScreenPoint(new Vector3(wx, _surfaceHeight, wz + 0.5f));
                    float reach = (_minimumDepth - Mathf.Abs(back.y - front.y)) * 0.5f;
                    if (reach <= 0f) continue;

                    GridPos above, below;
                    bool touches = (TryFloorCell(screen + new Vector2(0f, reach), out above) && above == candidate) ||
                                   (TryFloorCell(screen - new Vector2(0f, reach), out below) && below == candidate);
                    float away = (screen - (front + back) * 0.5f).sqrMagnitude;
                    if (!touches || away >= best) continue;
                    best = away;
                    cell = candidate;
                }
            }
            return !float.IsPositiveInfinity(best);
        }

        private bool TryFloorCell(Vector2 screen, out GridPos cell)
        {
            cell = default(GridPos);
            var ground = new Plane(Vector3.up, new Vector3(0f, _surfaceHeight, 0f));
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
