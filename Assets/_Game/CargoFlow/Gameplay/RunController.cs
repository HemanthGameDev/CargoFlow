using System;
using System.Collections.Generic;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using CargoFlow.Simulation.Run;
using CargoFlow.Visuals;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    public enum PlayMode
    {
        Plan = 0,
        Run = 1
    }

    /// <summary>
    /// Drives a RunSession in real time and animates the parcels. The simulation is the only authority: one logical tick
    /// is requested every TickSeconds, and over that tick each parcel travels the ParcelPath of the move the simulation
    /// has ALREADY accepted. Only that one tick is ever in flight: nothing is queued or predicted. The animation only
    /// moves Transforms; it never touches simulation state. While paused the clock stops, which freezes both the tick
    /// schedule and the travel. No physics, no Rigidbody.
    ///
    /// On a level that drops lost parcels, a RouteError is not shown at once: the parcel the simulation stopped is drawn
    /// carrying on to the edge of its cell and falling there (ParcelDrop). The session has already Failed; the fall is
    /// only its presentation, with a pause of its own, and the result is shown when the parcel lies still.
    ///
    /// Update runs only while a run is animating (the component is disabled otherwise).
    /// Limitation: once the winning tick has been accepted the session is terminal, so Pause is no longer offered; the
    /// last move simply finishes.
    /// </summary>
    public sealed class RunController : MonoBehaviour
    {
        public const float TickSeconds = 0.65f;
        private const float ClosedRailFace = 0.401f; // from a junction's centre to the near face of its closed side's rail
        private GridPos? _held;                      // a junction the parcel waited on and is about to leave
        private const float BladeFace = 0.02f;       // from a diverter's centre to just short of the resting blade's tip

        // A diverter's blade is moved with the parcel standing short of it: a tick that takes a parcel onto or off one is
        // drawn as the way up to its entry edge (if the parcel is not already there), the swing, and the way on.
        private struct Switch
        {
            public GridPos Cell;
            public DiverterVisual Diverter;
            public DiverterPosition Position;
            public Travel After;   // the rest of the parcel's tick
        }

        private Switch? _pendingSwitch;   // to be made when the part now being drawn ends
        private bool _switching;          // the blade is travelling and the parcel stands

        private PlanSession _plan;
        private LevelDefinition _level;
        private PlanBoardView _view;
        private PlanInputController _input;
        private Transform _markerParent;
        private Material _markerMaterial;
        private CF_BeltScrollDriver _belt; // optional, visual only: told about run transitions, never read

        private readonly Dictionary<string, Transform> _parcels = new Dictionary<string, Transform>();
        private readonly Dictionary<string, float> _parcelHeight = new Dictionary<string, float>();
        private readonly Dictionary<string, Quaternion> _parcelRotation = new Dictionary<string, Quaternion>(); // as authored
        private readonly Dictionary<string, float> _startYaw = new Dictionary<string, float>(); // heading the authored rotation stands for
        private readonly Dictionary<string, float> _speed = new Dictionary<string, float>(); // cells per tick, carried between moves
        private readonly List<Travel> _travels = new List<Travel>(); // the accepted tick being drawn
        private readonly Dictionary<string, Renderer[]> _renderers = new Dictionary<string, Renderer[]>(); // parcel art
        private BoardState _planState; // where the parcels stand in Plan Mode
        private readonly Dictionary<string, List<Transform>> _deliveryPoints = new Dictionary<string, List<Transform>>(); // by parcel ID
        private readonly List<GameObject> _markers = new List<GameObject>();

        private struct Travel
        {
            public string ParcelId;
            public GridPos From;
            public ParcelPath Path;
            public MotionProfile Profile;
            public float Delay; // ticks it stands before setting off: only behind a merger gate that is still lifting
        }

        private readonly HashSet<string> _collected = new HashSet<string>(); // delivered parcels a receiver has taken in

        private RunSession _run;
        private bool _animating;
        private float _segmentTime;
        private float _segmentTicks = 1f; // length of the tick being drawn; more than 1 only while the winning delivery settles

        private ParcelDrop _drop;         // the fall being drawn, or drawn and lying there
        private string _dropId;
        private GridPos _dropCell, _dropTarget; // where the simulation stopped the parcel, and what it could not enter
        private float _dropTime;
        private bool _dropPaused;
        private readonly Dictionary<string, Vector2> _size = new Dictionary<string, Vector2>(); // parcel art: half length, height

        public event Action Changed;
        /// <summary>Raised after parcels have been drawn somewhere new or their shown state may have changed.</summary>
        public event Action Presented;

        public PlayMode Mode { get; private set; }
        public RunSession Session => _run;
        /// <summary>True once the run has ended (won or failed) and its animation has finished.</summary>
        public bool ResultVisible { get; private set; }
        public LevelDefinition Level => _level;
        /// <summary>A parcel has left its route: it is falling or lies where it fell, until the run is left.</summary>
        public bool ParcelLost => _drop != null;
        /// <summary>The fall now being drawn, or null.</summary>
        public ParcelDrop Drop => _drop;
        public bool IsFalling => _drop != null && !ResultVisible;
        /// <summary>Seconds into the fall being drawn (0 when nothing falls).</summary>
        public float DropTime => _drop != null ? _dropTime : 0f;
        /// <summary>The parcel that is falling or lies where it fell, or null.</summary>
        public Transform DroppedParcel => _drop != null && _dropId != null && _parcels.TryGetValue(_dropId, out Transform t) ? t : null;
        /// <summary>Its package type, or null.</summary>
        public string DroppedParcelId => _drop != null ? _dropId : null;
        public bool IsPaused => IsFalling ? _dropPaused : _run != null && _run.State == RunState.Paused;
        public bool CanPause => Mode == PlayMode.Run && (IsFalling || _run.State == RunState.Running ||
            _run.State == RunState.AwaitingChoice || _run.State == RunState.Paused);
        /// <summary>A diverter's blade is travelling and the parcel and belts stand until it has arrived.</summary>
        public bool IsSwitching => Mode == PlayMode.Run && _switching;
        /// <summary>The position the diverter now switching is being sent to.</summary>
        public DiverterPosition SwitchingTo => IsSwitching ? _pendingSwitch.Value.Position : DiverterPosition.Neutral;
        /// <summary>The junction the parcel is waiting on for the player, also while paused there; otherwise null.
        /// It is offered once the parcel has been drawn arriving.</summary>
        public BranchChoice Choice => Mode == PlayMode.Run && !_animating ? _run.PendingChoice : null;

        public void Init(PlanSession plan, PlanBoardView view, PlanInputController input,
            Transform sceneRoot, Material markerMaterial, IEnumerable<string> parcelIds,
            CF_BeltScrollDriver belt = null, LevelDefinition level = null)
        {
            _plan = plan;
            _level = level ?? Level01PlanFactory.Definition();
            _view = view;
            _input = input;
            _markerParent = sceneRoot;
            _markerMaterial = markerMaterial;

            BoardState staged = _level.CreateStartState(plan.Plan.ToLayout()); // says what each parcel is
            foreach (string id in parcelIds)
            {
                Transform t = sceneRoot.Find("Level/Parcel_" + id);
                if (t == null)
                {
                    if (IsOnBoard(staged, id)) continue; // a manifest parcel: given an object of its own below
                    Debug.LogWarning("[Cargo Flow] No scene object 'Level/Parcel_" + id + "'; that parcel will not be animated.");
                    continue;
                }
                BindParcel(id, t, staged);
            }
            // A manifest parcel with no scene object is shown by a copy of a parcel the scene does have, so that the art, the
            // label and the tag are the ones already approved. The copy is hidden until its parcel is released.
            Transform template = null;
            foreach (string id in parcelIds)
                if (template == null && _parcels.TryGetValue(id, out Transform bound)) template = bound;
            string templateId = null;
            foreach (var pair in _parcels) if (pair.Value == template) templateId = pair.Key;
            foreach (ParcelState p in staged.Parcels)
            {
                if (_parcels.ContainsKey(p.Id) || sceneRoot.Find("Level/Parcel_" + p.Id) != null) continue;
                if (template == null)
                {
                    Debug.LogWarning("[Cargo Flow] Parcel '" + p.Id + "' has no scene object and there is none to copy; it will not be shown.");
                    continue;
                }
                GameObject copy = Instantiate(template.gameObject, template.parent);
                copy.name = "Parcel_" + p.Id;
                BindParcel(p.Id, copy.transform, staged, templateId);
            }
            ApplyVisibility(staged);
            _belt = belt;
            _planState = staged;
            if (_belt != null) _belt.Stop(); // Plan Mode starts at rest
            if (_level.DropsLostParcels)
            {
                _plan.Changed -= StageOnPlan;
                _plan.Changed += StageOnPlan;
                StageOnPlan();
            }
            enabled = false;
        }

        // Gives one scene object the role of one parcel. A copy takes the authored height and rotation of the parcel it was copied from.
        private void BindParcel(string id, Transform t, BoardState staged, string copiedFrom = null)
        {
            _parcels[id] = t;
            _parcelHeight[id] = copiedFrom != null ? _parcelHeight[copiedFrom] : t.position.y;
            _parcelRotation[id] = copiedFrom != null ? _parcelRotation[copiedFrom] : t.rotation;
            PackageTag.Bind(t, TypeOf(staged, id), PackageCatalogue.Standard); // before the renderers are gathered
            _renderers[id] = t.GetComponentsInChildren<Renderer>(); // active art only: the greybox is disabled
            Bounds art = ArtBounds(id);
            _size[id] = new Vector2(Mathf.Max(art.extents.x, art.extents.z), Mathf.Max(0f, art.max.y - _parcelHeight[id]));
        }

        private static bool IsOnBoard(BoardState state, string id)
        {
            foreach (ParcelState p in state.Parcels)
                if (p.Id == id) return true;
            return false;
        }

        // A parcel is drawn unless it is waiting in a queue or a receiver has taken it in.
        private void ApplyVisibility(BoardState state)
        {
            foreach (ParcelState p in state.Parcels)
                ShowParcel(p.Id, !p.Queued && !_collected.Contains(p.Id));
        }

        private void OnDestroy()
        {
            if (_plan != null) _plan.Changed -= StageOnPlan;
        }

        // A belt laid against the source's output without taking from it lies under the waiting parcel, which then
        // stands on it. Only the drawn height changes.
        private void StageOnPlan()
        {
            if (Mode != PlayMode.Plan) return;
            SnapParcelsTo(_level.CreateStartState(_plan.Plan.ToLayout()));
            RaisePresented();
        }

        // ---------- Commands (called by the HUD) ----------

        /// <summary>Shown instead of running a level whose start state has no parcel waiting at a source.</summary>
        public const string NoParcelAtSource = "No parcel is waiting at a source, so this level cannot run.";

        /// <summary>
        /// Converts the current plan to a layout, builds the level's start state, and begins the first tick. Any plan can
        /// be run; what is wrong with it is for the simulation to find. Only a broken level setup, with a parcel that does
        /// not start on a source, is refused.
        /// </summary>
        public void StartRun()
        {
            if (Mode == PlayMode.Run) return;

            _plan.ClearSelection(); // editing a piece ends where running begins
            // The plan is only read here (ToLayout is an independent snapshot) and is never modified by the run.
            BoardLayout layout = _plan.Plan.ToLayout();
            BoardState start = _level.CreateStartState(layout);
            if (!ParcelsWaitAtSources(start))
            {
                Debug.LogWarning("[Cargo Flow] " + _level.Id + ": " + NoParcelAtSource);
                _plan.Report(NoParcelAtSource);
                return;
            }
            _run = new RunSession(start);
            ShowCollected();
            FindDeliveryPoints(start);
            RememberStartHeadings(start);
            ClearTravel();

            Mode = PlayMode.Run;
            ResultVisible = false;
            ClearMarkers();
            _view.SetRunMode(true);
            _input.SetActive(false);
            SnapParcelsTo(start);
            if (_belt != null) _belt.Run(); // before the first tick, so a first-tick failure can freeze it

            enabled = true;
            BeginTick();
            RaiseChanged();
            RaisePresented();
        }

        private static bool ParcelsWaitAtSources(BoardState start)
        {
            foreach (ParcelState parcel in start.Parcels)
                if (!parcel.Delivered && start.Layout.GetSource(parcel.Position) == null) return false;
            return true;
        }

        public void TogglePause()
        {
            if (_run == null) return;
            if (IsFalling)
            {
                _dropPaused = !_dropPaused;
                if (_belt != null)
                {
                    if (_dropPaused) _belt.Pause(); else _belt.Resume();
                }
                RaiseChanged();
                return;
            }
            if (_run.Pause())
            {
                if (_belt != null) _belt.Pause();
            }
            else if (_run.Resume())
            {
                // a waiting parcel's belt stays still, and so does the belt while a blade travels
                if (_belt != null && _run.State == RunState.Running && !_switching) _belt.Resume();
            }
            RaiseChanged();
        }

        /// <summary>The player's answer at a junction: the parcel leaves by that side. Ignored unless one is being asked.</summary>
        public bool ChooseBranch(Side side)
        {
            BranchChoice choice = Choice;
            if (choice == null || !_run.ChooseBranch(side)) return false;
            _held = choice.Junction;
            if (_belt != null) _belt.Resume();
            enabled = true;
            BeginTick();
            RaisePresented();
            return true;
        }

        /// <summary>Ends the run, puts every parcel back on its start cell and returns to Plan Mode. The plan is untouched.</summary>
        public void StopToPlan()
        {
            if (Mode != PlayMode.Run) return;

            _run.Stop(); // restores the initial simulation state
            _drop = null;
            _dropPaused = false;
            ClearTravel();
            ShowCollected();
            SnapParcelsTo(_run.CurrentState);
            if (_belt != null) _belt.Stop();

            ClearMarkers();
            _animating = false;
            enabled = false;
            ResultVisible = false;
            Mode = PlayMode.Plan;
            _view.SetRunMode(false);
            _input.SetActive(true);
            _plan.RefillUndos(); // a new attempt, a full set of undos
            RaiseChanged();
            RaisePresented();
        }

        public void RunAgain()
        {
            StopToPlan();
            StartRun();
        }

        // ---------- Timing ----------

        private void Update()
        {
            Advance(Time.deltaTime);
        }

        /// <summary>Moves the presentation clock on. Update calls this once per frame; tests call it with exact times.</summary>
        public void Advance(float deltaSeconds)
        {
            if (IsFalling)
            {
                if (!_dropPaused) AdvanceGates(Mathf.Min(deltaSeconds, TickSeconds));
                AdvanceDrop(deltaSeconds);
                return;
            }
            if (_run == null) return;
            if (!_animating)
            {
                // nothing travels, but a gate may still be on its way
                if (Mode == PlayMode.Run && _run.State != RunState.Paused && GatesMoving)
                {
                    AdvanceGates(Mathf.Min(deltaSeconds, TickSeconds));
                    if (!GatesMoving) enabled = false;
                }
                return;
            }
            if (_run.State == RunState.Paused) return; // frozen: no clock, no travel, no blade
            if (_switching)
            {
                AdvanceGates(Mathf.Min(deltaSeconds, TickSeconds));
                AdvanceSwitch(Mathf.Min(deltaSeconds, TickSeconds));
                return;
            }

            // At most one new tick per call, so a long frame slows the run instead of skipping moves.
            float step = Mathf.Min(deltaSeconds, TickSeconds);
            _segmentTime += step;
            if (_segmentTime >= _segmentTicks * TickSeconds)
            {
                float over = _segmentTime - _segmentTicks * TickSeconds;
                AdvanceGates(step - over); // up to the boundary, where the gates are told anew
                step = over;
                FinishSegment();
                AdvanceGates(step);
                if (_switching)
                {
                    AdvanceSwitch(over);
                    return;
                }
                if (!_animating)
                {
                    if (IsFalling) AdvanceDrop(over); // time past the last move belongs to the fall
                    else
                    {
                        if (Choice != null) RaiseChanged();
                        RaisePresented();
                    }
                    return;
                }
                _segmentTime = Mathf.Min(over, TickSeconds); // time past the boundary belongs to the next move: no stall
            }
            else AdvanceGates(step);
            ApplyTravel(_segmentTime / TickSeconds);
            RaisePresented();
        }

        /// <summary>Fills the list with every parcel that has a scene object, as it is being shown right now.</summary>
        public void CollectShownParcels(List<ShownParcel> into)
        {
            into.Clear();
            BoardState state = Mode == PlayMode.Run ? _run.CurrentState : _planState;
            if (state == null) return;
            foreach (ParcelState p in state.Parcels)
            {
                if (!_parcels.ContainsKey(p.Id)) continue;
                var shown = new ShownParcel { Id = p.Id, Cell = p.Position, Delivered = p.Delivered, Queued = p.Queued,
                    Bounds = p.Queued ? default(Bounds) : ArtBounds(p.Id) }; // a queued parcel is not drawn
                if (_drop != null && p.Id == _dropId)
                {
                    shown.Cell = _dropTarget;      // for what is drawn it is on its way out of the cell it was stopped on
                    shown.LeavingCell = _dropCell;
                }
                if (_animating)
                    foreach (Travel travel in _travels)
                        if (travel.ParcelId == p.Id) shown.LeavingCell = travel.From;
                into.Add(shown);
            }
        }

        private Bounds ArtBounds(string id)
        {
            var bounds = new Bounds(_parcels[id].position, Vector3.zero);
            bool first = true;
            foreach (Renderer renderer in _renderers[id])
            {
                if (renderer == null) continue;
                if (first) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                first = false;
            }
            return bounds;
        }

        private void BeginTick()
        {
            StepReport report = _run.Step();
            _view.ShowFlow(_run.CurrentState.Layout, _run.PendingChoice); // a junction is decided as a parcel comes up
            if (report.Rejection == StepRejection.AwaitingChoice)
            {
                // the parcel stands on the junction and the belt with it, until ChooseBranch
                _animating = false;
                enabled = GatesMoving;
                if (_belt != null) _belt.Pause();
                RaiseChanged();
                return;
            }
            if (!report.Accepted) return;

            _segmentTime = 0f;
            float speed = 1f; // cells per tick the parcel being stopped arrived with; planning the new tick forgets it
            if (_run.State == RunState.Failed && _run.LastResult.ParcelId != null &&
                _speed.TryGetValue(_run.LastResult.ParcelId, out float carried) && carried > 0f) speed = carried;
            CollectDelivered(report);
            ShowReleased(report);
            SetGates(report);
            PlanTravel(report);

            if (_run.State == RunState.Failed && TryStartDrop(_run.LastResult, speed))
            {
                _animating = false; // the belts run on while the parcel falls
            }
            else if (_run.State == RunState.Failed)
            {
                // A failed tick moves nothing: stop at once and explain.
                _animating = false;
                if (_belt != null) _belt.Pause(); // freeze at the current phase
                ShowFailureMarkers(_run.LastResult);
                ResultVisible = true;
                enabled = GatesMoving;
            }
            else
            {
                _animating = true; // Running or Won: draw this tick's accepted moves (an all-waiting tick just takes its time)
                if (_pendingSwitch.HasValue && _travels.Count == 0) StartSwitch(); // the parcel already stands short of it
            }
            RaiseChanged();
        }

        private void FinishSegment()
        {
            if (_pendingSwitch.HasValue)
            {
                ApplyTravel(_segmentTicks); // the parcel has come up to the diverter's edge
                StartSwitch();
                RaiseChanged();
                return;
            }
            SnapParcelsTo(_run.CurrentState);
            _animating = false;

            if (_run.State == RunState.Won)
            {
                ClearTravel();
                if (_belt != null) _belt.Pause(); // the last move has finished: freeze at the current phase
                ResultVisible = true;
                CloseGates();
                enabled = GatesMoving;
                RaiseChanged();
            }
            else if (_run.State == RunState.Running)
            {
                BeginTick();
            }
        }

        // ---------- A diverter's blade ----------

        private void StartSwitch()
        {
            Switch change = _pendingSwitch.Value;
            _switching = true;
            _travels.Clear(); // the parcel stands where it was last drawn
            change.Diverter.SetTarget(change.Position);
            if (_belt != null) _belt.Pause();
        }

        private void AdvanceSwitch(float seconds)
        {
            Switch change = _pendingSwitch.Value;
            float over = change.Diverter.Advance(seconds);
            if (change.Diverter.IsMoving)
            {
                RaisePresented();
                return;
            }
            _switching = false;
            _pendingSwitch = null;
            _travels.Clear();
            _travels.Add(change.After);
            _speed[change.After.ParcelId] = change.After.Profile.EndSpeed;
            _segmentTicks = change.After.Profile.Duration;
            _segmentTime = Mathf.Min(over, TickSeconds);
            if (_belt != null) _belt.Resume();
            ApplyTravel(_segmentTime / TickSeconds);
            RaiseChanged();
            RaisePresented();
        }

        // Plans a move onto or off a diverter whose blade still has to travel. False for every other move.
        private bool PlanSwitch(StepReport report, ParcelMove move, float? startSpeed, bool settles)
        {
            BoardLayout layout = report.Previous.Layout;
            bool leavingHeld = System.Nullable.Equals(_held, move.From);
            GridPos cell = leavingHeld ? move.From : move.To;
            BeltCell belt = layout.GetBelt(cell);
            if (belt == null || belt.Kind != PieceKind.Diverter || !belt.HasExit) return false;
            DiverterVisual diverter = _view.DiverterOn(cell);
            if (diverter == null) return false; // no art: nothing to move
            DiverterPosition position = belt.Exit == BranchResolver.LeftOf(belt.Entry)
                ? DiverterPosition.Left : DiverterPosition.Right;
            if (diverter.Target == position && !diverter.IsMoving) return false; // it already stands there

            ParcelPath after = leavingHeld
                ? ParcelPath.FromHeld(layout, move.From, move.To, move.Delivered, DeliveryPoint(move.ParcelId, move.To))
                : ParcelPath.IntoDiverter(layout, move.To);
            MotionProfile onwards = settles ? MotionProfile.Settle(after.Length, 0f)
                : MotionProfile.Create(after.Length, 0f, move.Delivered); // it sets off from rest
            _pendingSwitch = new Switch
            {
                Cell = cell,
                Diverter = diverter,
                Position = position,
                After = new Travel { ParcelId = move.ParcelId, From = move.From, Path = after, Profile = onwards }
            };
            if (leavingHeld) return true;

            ParcelPath approach = ParcelPath.ToDiverter(layout, move.From, move.To);
            MotionProfile stopping = MotionProfile.Settle(approach.Length, startSpeed);
            _segmentTicks = stopping.Duration;
            _speed[move.ParcelId] = 0f;
            _travels.Add(new Travel { ParcelId = move.ParcelId, From = move.From, Path = approach, Profile = stopping });
            return true;
        }

        // Nothing is connected to either way out, so the blade is never sent anywhere: the parcel runs in against it,
        // nods and stays there.
        private bool TryStopAtBlade(TickResult result, float speed)
        {
            BoardLayout layout = result.State.Layout;
            GridPos cell = result.Cell.Value;
            BeltCell diverter = layout.GetBelt(cell);
            if (diverter.HasExit) return false;
            Vector2 way = -ParcelPath.Direction(diverter.Entry);
            string id = result.ParcelId;
            float deck = _parcelHeight[id];
            _drop = ParcelDrop.AgainstRail(ParcelPath.TowardsBlade(layout, cell),
                new Vector2(cell.X, cell.Y) - way * BladeFace, way, _size[id].x, speed / TickSeconds, deck,
                deck + _view.BeltTop(cell));
            BeginDrop(id, cell, cell);
            return true;
        }

        // ---------- A lost parcel ----------

        // Draws the fall for a parcel the simulation could not move on. False where there is nothing to draw: the level
        // does not drop parcels, the failure is not a missing continuation, or a machine stands in the way.
        private bool TryStartDrop(TickResult result, float speed)
        {
            if (!_level.DropsLostParcels || result.Outcome != OutcomeKind.RouteError) return false;
            if (!result.Cell.HasValue || !_parcels.ContainsKey(result.ParcelId)) return false;
            BoardLayout layout = result.State.Layout;
            GridPos cell = result.Cell.Value;
            BeltCell standing = layout.GetBelt(cell);
            if (!result.Target.HasValue && standing != null && standing.Kind == PieceKind.Diverter)
                return TryStopAtBlade(result, speed);
            GridPos target;
            if (result.Target.HasValue) target = result.Target.Value;
            // a cross-junction with nothing connected has no rail to stop at: the parcel runs on, straight ahead
            else if (standing != null && standing.Kind == PieceKind.CrossJunction) target = cell.Step(standing.Exit);
            else return TryLeaveJunction(result, speed);
            ParcelPath path = ParcelPath.ToEdge(layout, cell, EnteredBy(result.State, result.ParcelId));
            if (path == null) return false;
            bool inside = layout.InBounds(target);
            if (inside && (layout.GetSource(target) != null || layout.GetDock(target) != null)) return false;

            var exit = new Vector2(target.X - cell.X, target.Y - cell.Y);
            Vector2 edge = new Vector2(cell.X, cell.Y) + exit * ParcelPath.HalfCell;
            Side facing = SideTowards(target, cell);
            string id = result.ParcelId;
            float half = _size[id].x, deck = _parcelHeight[id];
            float worldSpeed = speed / TickSeconds;

            // On the source the waiting parcel is drawn ahead of its cell, in the machine's mouth: the fall starts there.
            bool fromSource = layout.GetSource(cell) != null;
            Vector3 root = _parcels[id].position;
            float from = 0f;
            if (fromSource)
            {
                Vector3 art = ArtBounds(id).center;
                from = Mathf.Max(0f, Vector2.Dot(new Vector2(art.x - cell.X, art.z - cell.Y), exit));
            }
            float bottom = root.y - deck;

            BeltCell other = inside ? layout.GetBelt(target) : null;
            float rim;
            if (other != null)
            {
                // a straight that runs straight at the parcel leaves the way open at deck height; anything else has a
                // rail or housing in the way
                // as is any open side of a junction; a T-junction's closed side has a rail
                bool headOn = other.Kind == PieceKind.CrossJunction ||
                    other.Kind == PieceKind.Straight && other.Exit == facing ||
                    other.Kind == PieceKind.TJunction && facing != other.Entry.Opposite() ||
                    other.Kind == PieceKind.Merger && facing == other.Exit;
                float top = headOn ? deck : deck + _view.BeltTop(target);
                _drop = ParcelDrop.IntoObstacle(path, edge, exit, half, worldSpeed, deck, top, bottom, from,
                    fromSource ? ParcelPath.HalfCell + half : 0f); // clear of the machine before it tips
            }
            else if (!inside && TryRimTop(SideTowards(cell, target), out rim))
            {
                _drop = ParcelDrop.IntoObstacle(path, edge, exit, half, worldSpeed, deck, rim, bottom, from);
            }
            else if (inside && _plan.Plan.Setup.IsObstacle(target))
            {
                // a stack of crates in the way: the parcel runs into it and tips back
                _drop = ParcelDrop.IntoObstacle(path, edge, exit, half, worldSpeed, deck,
                    _view.FloorHeight + ObstacleDresser.StackHeight, bottom, from);
            }
            else
            {
                _drop = ParcelDrop.OntoFloor(path, edge, exit, half, worldSpeed, deck, _view.FloorHeight, from);
            }

            BeginDrop(id, cell, target);
            return true;
        }

        // A junction with neither branch connected: the belt carries the parcel straight on, up over the rail of the
        // closed side, and it falls off beyond it, onto the floor or the board's rim. Where a belt or a machine stands
        // in the next cell there is nowhere to fall without going through it, so the parcel stops against the rail.
        private bool TryLeaveJunction(TickResult result, float speed)
        {
            if (!_level.DropsLostParcels) return false;
            BoardLayout layout = result.State.Layout;
            GridPos cell = result.Cell.Value;
            BeltCell junction = layout.GetBelt(cell);
            if (junction == null || junction.HasExit) return false;

            Side ahead = junction.Exit; // the closed side, opposite the way in
            GridPos target = cell.Step(ahead);
            Vector2 way = ParcelPath.Direction(ahead);
            var centre = new Vector2(cell.X, cell.Y);
            Vector2 edge = centre + way * ParcelPath.HalfCell;
            ParcelPath path = ParcelPath.ToEdge(layout, cell);
            string id = result.ParcelId;
            float deck = _parcelHeight[id], half = _size[id].x, worldSpeed = speed / TickSeconds;
            float lip = _view.BeltTop(cell);
            bool inside = layout.InBounds(target);
            bool occupied = inside &&
                (layout.GetBelt(target) != null || layout.GetSource(target) != null || layout.GetDock(target) != null);

            float rim;
            if (occupied)
                _drop = ParcelDrop.AgainstRail(path, centre + way * ClosedRailFace, way, half, worldSpeed, deck, deck + lip);
            else if (!inside && TryRimTop(ahead, out rim))
                _drop = ParcelDrop.OverRail(path, edge, way, half, worldSpeed, deck, lip, ClosedRailFace, rim, true);
            else
                _drop = ParcelDrop.OverRail(path, edge, way, half, worldSpeed, deck, lip, ClosedRailFace, _view.FloorHeight, false);
            BeginDrop(id, cell, inside && !occupied ? target : cell);
            return true;
        }

        private void BeginDrop(string id, GridPos cell, GridPos target)
        {
            _dropId = id;
            _dropCell = cell;
            _dropTarget = target;
            _dropTime = 0f;
            _dropPaused = false;
            ApplyDrop();
        }

        private void AdvanceDrop(float deltaSeconds)
        {
            if (_dropPaused) return; // frozen, as a paused run is
            _dropTime = Mathf.Min(_drop.Duration, _dropTime + Mathf.Min(deltaSeconds, TickSeconds));
            ApplyDrop();
            if (_dropTime >= _drop.Duration)
            {
                ResultVisible = true;
                enabled = GatesMoving;
                if (_belt != null) _belt.Pause();
                RaiseChanged();
            }
            RaisePresented();
        }

        private void ApplyDrop()
        {
            DropPose pose = _drop.At(_dropTime);
            _parcels[_dropId].SetPositionAndRotation(pose.Position, pose.Tilt * Facing(_dropId, pose.Heading));
        }

        private static string TypeOf(BoardState state, string parcelId)
        {
            foreach (ParcelState p in state.Parcels)
                if (p.Id == parcelId) return p.PackageTypeId;
            return null;
        }

        private static Side? EnteredBy(BoardState state, string parcelId)
        {
            foreach (ParcelState p in state.Parcels)
                if (p.Id == parcelId) return p.EnteredBy;
            return null;
        }

        // The side of `cell` that faces the neighbouring `other`.
        private static Side SideTowards(GridPos cell, GridPos other)
        {
            if (other.X > cell.X) return Side.East;
            if (other.X < cell.X) return Side.West;
            return other.Y > cell.Y ? Side.North : Side.South;
        }

        // The top of the board's wooden rim on that side, if the scene shows one (the factory scenes hide the greybox rim).
        private bool TryRimTop(Side side, out float top)
        {
            Transform rim = _markerParent.Find("Environment/Rim_" + side);
            Renderer renderer = rim != null ? rim.GetComponent<Renderer>() : null;
            bool shown = renderer != null && renderer.enabled && rim.gameObject.activeInHierarchy;
            top = shown ? renderer.bounds.max.y : 0f;
            return shown;
        }

        // Turns the moves of an accepted tick into routes and speed profiles. A parcel that is not moving loses its speed.
        private void PlanTravel(StepReport report)
        {
            _travels.Clear();
            bool won = _run.State == RunState.Won;
            _segmentTicks = 1f;
            float longest = 0f;
            bool several = report.Previous.Parcels.Count > 1;
            var carried = new Dictionary<string, float>(_speed);
            _speed.Clear();
            bool gated = false; // a parcel stands behind a gate that is still lifting, so this tick runs long
            foreach (ParcelMove move in report.Moves)
                if (GateDelay(report, move) > 0f) gated = true;
            foreach (ParcelMove move in report.Moves)
            {
                float speed;
                float? start = carried.TryGetValue(move.ParcelId, out speed) ? speed : (float?)null;
                // among several parcels one that stood through the last tick sets off from rest
                if (several && !start.HasValue && report.Previous.Tick > 0) start = 0f;
                float delay = GateDelay(report, move);
                if (delay > 0f) start = 0f;
                bool settles = won || gated || WillWait(move.To) || StopsAtDiverter(move.To) || StopsAtGate(move);
                if (PlanSwitch(report, move, start, settles)) continue;
                ParcelPath path = System.Nullable.Equals(_held, move.From)
                    ? ParcelPath.FromHeld(report.Previous.Layout, move.From, move.To, move.Delivered, DeliveryPoint(move.ParcelId, move.To))
                    : ParcelPath.ForMove(report.Previous.Layout, move.From, move.To, move.Delivered, DeliveryPoint(move.ParcelId, move.To),
                        EnteredBy(report.Previous, move.ParcelId));
                // alone, or winning, a parcel brakes in its own time; otherwise the tick keeps its length
                MotionProfile profile = !settles ? MotionProfile.Create(path.Length, start, move.Delivered)
                    : several && !won ? MotionProfile.Halt(path.Length, start) : MotionProfile.Settle(path.Length, start);
                if (settles) longest = Mathf.Max(longest, delay + profile.Duration);
                _speed[move.ParcelId] = profile.EndSpeed;
                _travels.Add(new Travel { ParcelId = move.ParcelId, From = move.From, Path = path, Profile = profile, Delay = delay });
            }
            if (longest > 0f) _segmentTicks = longest;
            if (_pendingSwitch.HasValue) // everything drawn before the blade sets off must have arrived by then
                foreach (Travel travel in _travels)
                    _segmentTicks = Mathf.Max(_segmentTicks, travel.Delay + travel.Profile.Duration);
            foreach (ParcelMove move in report.Moves)
                if (System.Nullable.Equals(_held, move.From)) _held = null;
        }

        // Whether the parcel that has just moved onto this cell will be waiting there for the player.
        private bool WillWait(GridPos cell)
        {
            if (_run.State != RunState.Running) return false;
            BeltCell belt = _run.CurrentState.Layout.GetBelt(cell);
            return belt != null && !belt.HasExit &&
                BranchResolver.Decide(_run.CurrentState, cell).Outcome == BranchOutcome.Ambiguous;
        }

        // A move that ends on a diverter with no branch chosen ends at its entry edge.
        private bool StopsAtDiverter(GridPos cell)
        {
            BeltCell belt = _run.CurrentState.Layout.GetBelt(cell);
            return belt != null && belt.Kind == PieceKind.Diverter && !belt.HasExit;
        }

        // ---------- Merger gates ----------

        private bool GatesMoving
        {
            get
            {
                foreach (GridPos cell in _view.MergerCells())
                {
                    MergerVisual merger = _view.MergerOn(cell);
                    if (merger != null && merger.IsMoving) return true;
                }
                return false;
            }
        }

        private void AdvanceGates(float seconds)
        {
            foreach (GridPos cell in _view.MergerCells())
            {
                MergerVisual merger = _view.MergerOn(cell);
                if (merger != null) merger.Advance(seconds);
            }
        }

        private void CloseGates()
        {
            foreach (GridPos cell in _view.MergerCells())
            {
                MergerVisual merger = _view.MergerOn(cell);
                if (merger != null) merger.SetTarget(MergerGate.None);
            }
        }

        private static MergerGate GateFor(BeltCell merger, Side input)
        {
            return input == BeltCell.FirstInput(merger.Exit) ? MergerGate.First : MergerGate.Second;
        }

        // Tells every merger which gate this tick needs: the one a parcel is now passing; or else, while its cell is
        // free, the one the next tick will need, so that it is open by the time that parcel sets off; or neither.
        private void SetGates(StepReport report)
        {
            foreach (GridPos cell in _view.MergerCells())
            {
                MergerVisual merger = _view.MergerOn(cell);
                if (merger == null) continue;
                BeltCell belt = _run.CurrentState.Layout.GetBelt(cell);
                MergerGate gate = MergerGate.None;
                bool passing = false;
                foreach (ParcelMove move in report.Moves)
                {
                    if (move.To != cell) continue;
                    gate = GateFor(belt, SideTowards(cell, move.From));
                    passing = true;
                }
                if (!passing && _run.State == RunState.Running)
                {
                    MergeClaim? next = MergeArbiter.Next(_run.CurrentState, cell);
                    if (next.HasValue) gate = GateFor(belt, next.Value.Input);
                }
                merger.SetTarget(gate);
            }
        }

        // Ticks a parcel coming onto a merger has to stand until its gate is open. Normally none: the gate was told a
        // tick ahead.
        private float GateDelay(StepReport report, ParcelMove move)
        {
            BeltCell belt = report.Previous.Layout.GetBelt(move.To);
            if (belt == null || belt.Kind != PieceKind.Merger) return 0f;
            MergerVisual merger = _view.MergerOn(move.To);
            return merger != null ? merger.SecondsToTarget / TickSeconds : 0f;
        }

        // Whether the parcel that has just moved onto this cell will be held there: it is at a merger that the next tick
        // will not bring it onto.
        private bool StopsAtGate(ParcelMove move)
        {
            if (_run.State != RunState.Running) return false;
            BoardState state = _run.CurrentState;
            BeltCell here = state.Layout.GetBelt(move.To);
            SourceConfig source = state.Layout.GetSource(move.To);
            if (here != null && !here.HasExit || here == null && source == null) return false;
            Side leaving = here != null ? here.Exit : source.Output;
            GridPos next = move.To.Step(leaving);
            if (!state.Layout.InBounds(next)) return false;
            BeltCell merger = state.Layout.GetBelt(next);
            if (merger == null || merger.Kind != PieceKind.Merger || !merger.Accepts(leaving.Opposite())) return false;
            MergeClaim? admitted = MergeArbiter.Next(state, next);
            return !admitted.HasValue || admitted.Value.ParcelId != move.ParcelId;
        }

        // ---------- A receiver that takes more than one parcel ----------

        // As a further parcel comes into a dock, the one already there has been taken in and is no longer drawn.
        private void CollectDelivered(StepReport report)
        {
            foreach (ParcelMove move in report.Moves)
            {
                if (!move.Delivered) continue;
                foreach (ParcelState p in report.Previous.Parcels)
                    if (p.Delivered && p.Position == move.To && _collected.Add(p.Id)) ShowParcel(p.Id, false);
            }
        }

        // A parcel released from a queue stands on its source from the start of the tick that released it, and sets off on the next.
        private void ShowReleased(StepReport report)
        {
            foreach (string id in report.Released)
            {
                foreach (ParcelState p in _run.CurrentState.Parcels)
                {
                    if (p.Id != id) continue;
                    PlaceParcel(id, ParcelPath.Rest(_run.CurrentState.Layout, p.Position, false, null, Vector2.right, null));
                    float lift = StagingLift(_run.CurrentState.Layout, p);
                    if (lift > 0f && _parcels.ContainsKey(id)) _parcels[id].position += Vector3.up * lift;
                    ShowParcel(id, true);
                }
            }
        }

        /// <summary>A delivered parcel that its receiver has taken in to make room for the next one.</summary>
        public bool IsCollected(string parcelId) { return _collected.Contains(parcelId); }

        private void ShowParcel(string id, bool shown)
        {
            Renderer[] renderers;
            if (!_renderers.TryGetValue(id, out renderers)) return;
            foreach (Renderer renderer in renderers)
                if (renderer != null) renderer.enabled = shown;
        }

        private void ShowCollected()
        {
            foreach (string id in _collected) ShowParcel(id, true);
            _collected.Clear();
        }

        /// <summary>The parcel on this scene object is the one falling or lying where it fell.</summary>
        public bool IsLost(Transform parcel)
        {
            Transform lost;
            return _drop != null && _parcels.TryGetValue(_dropId, out lost) && lost == parcel;
        }

        private void ClearTravel()
        {
            _pendingSwitch = null;
            _switching = false;
            _travels.Clear();
            _speed.Clear();
            _held = null;
            _segmentTime = 0f;
            _segmentTicks = 1f;
        }

        // ---------- Visuals (read-only with respect to the simulation) ----------

        private void SnapParcelsTo(BoardState state)
        {
            ApplyVisibility(state);
            foreach (ParcelState p in state.Parcels)
            {
                PlaceParcel(p.Id, ParcelPath.Rest(state.Layout, p.Position, p.Delivered, DeliveryPoint(p.Id, p.Position),
                    Vector2.right, p.EnteredBy));
                float lift = StagingLift(state.Layout, p);
                if (lift > 0f && _parcels.ContainsKey(p.Id)) _parcels[p.Id].position += Vector3.up * lift;
            }
        }

        // How far a parcel waiting on its source is raised by a belt under its mouth that does not take it.
        private float StagingLift(BoardLayout layout, ParcelState parcel)
        {
            if (!_level.DropsLostParcels) return 0f;
            SourceConfig source = layout.GetSource(parcel.Position);
            if (source == null) return 0f;
            GridPos next = parcel.Position.Step(source.Output);
            BeltCell belt = layout.InBounds(next) ? layout.GetBelt(next) : null;
            if (belt == null) return 0f;
            Side facing = source.Output.Opposite();
            bool clear = belt.Accepts(facing) || belt.Kind == PieceKind.Merger && belt.Exit == facing || (belt.Kind == PieceKind.Straight && belt.Exit == facing) ||
                ((belt.Kind == PieceKind.TJunction || belt.Kind == PieceKind.Diverter) && facing != belt.Entry.Opposite());
            return clear ? 0f : _view.BeltTop(next);
        }

        private void ApplyTravel(float u)
        {
            foreach (Travel travel in _travels)
                PlaceParcel(travel.ParcelId, travel.Path.At(travel.Profile.DistanceAt(u - travel.Delay)));
        }

        // Optional, visual only: an object "Level/Dock_<destination ID>.../ParcelRest" marks where a delivered parcel is
        // drawn, so that dock art can stop it short of the cell centre. Without it a delivered parcel rests on the centre.
        // A board with several docks for one destination has one such object for each, told apart by where it stands.
        private void FindDeliveryPoints(BoardState start)
        {
            _deliveryPoints.Clear();
            Transform level = _markerParent.Find("Level");
            if (level == null) return;
            foreach (ParcelState p in start.Parcels)
            {
                var points = new List<Transform>();
                foreach (Transform dock in level)
                {
                    if (!dock.name.StartsWith("Dock_" + p.DestinationId, StringComparison.Ordinal)) continue;
                    Transform point = dock.Find("ParcelRest");
                    if (point != null) points.Add(point);
                }
                _deliveryPoints[p.Id] = points;
            }
        }

        private Vector2? DeliveryPoint(string id, GridPos cell)
        {
            List<Transform> points;
            if (!_deliveryPoints.TryGetValue(id, out points)) return null;
            foreach (Transform point in points)
                if (Mathf.Abs(point.position.x - cell.X) <= 0.5f && Mathf.Abs(point.position.z - cell.Y) <= 0.5f)
                    return new Vector2(point.position.x, point.position.z);
            return null;
        }

        // A parcel keeps its authored rotation where it starts and turns by however much its heading has changed since.
        private void RememberStartHeadings(BoardState start)
        {
            _startYaw.Clear();
            foreach (ParcelState p in start.Parcels)
                _startYaw[p.Id] = Yaw(ParcelPath.Rest(start.Layout, p.Position, p.Delivered, null, Vector2.right).Heading);
        }

        private static float Yaw(Vector2 heading)
        {
            return Mathf.Atan2(heading.x, heading.y) * Mathf.Rad2Deg;
        }

        private void PlaceParcel(string id, PathPose pose)
        {
            Transform t;
            if (!_parcels.TryGetValue(id, out t)) return;
            t.SetPositionAndRotation(new Vector3(pose.Position.x, _parcelHeight[id], pose.Position.y), Facing(id, pose.Heading));
        }

        private Quaternion Facing(string id, Vector2 heading)
        {
            float startYaw;
            float turn = _startYaw.TryGetValue(id, out startYaw) ? Mathf.DeltaAngle(startYaw, Yaw(heading)) : 0f;
            return Quaternion.AngleAxis(turn, Vector3.up) * _parcelRotation[id];
        }

        private void ShowFailureMarkers(TickResult result)
        {
            if (result.Cell.HasValue) AddMarker(result.Cell.Value);
            if (result.Target.HasValue && _plan.Plan.Setup.InBounds(result.Target.Value)) AddMarker(result.Target.Value);
        }

        // A terracotta frame hovering above the cell, drawn from four thin boxes.
        private void AddMarker(GridPos cell)
        {
            var frame = new GameObject("FailureMarker_" + cell.X + "_" + cell.Y).transform;
            frame.SetParent(_markerParent, false);
            const float y = 0.12f;
            AddBar(frame, new Vector3(cell.X, y, cell.Y + 0.46f), new Vector3(0.98f, 0.04f, 0.06f));
            AddBar(frame, new Vector3(cell.X, y, cell.Y - 0.46f), new Vector3(0.98f, 0.04f, 0.06f));
            AddBar(frame, new Vector3(cell.X + 0.46f, y, cell.Y), new Vector3(0.06f, 0.04f, 0.86f));
            AddBar(frame, new Vector3(cell.X - 0.46f, y, cell.Y), new Vector3(0.06f, 0.04f, 0.86f));
            _markers.Add(frame.gameObject);
        }

        private void AddBar(Transform parent, Vector3 position, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Discard(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = scale;
            if (_markerMaterial != null) go.GetComponent<MeshRenderer>().sharedMaterial = _markerMaterial;
        }

        private void ClearMarkers()
        {
            foreach (GameObject marker in _markers)
                if (marker != null) Discard(marker);
            _markers.Clear();
        }

        // EditMode tests drive runs outside Play Mode, where Destroy is not allowed.
        private static void Discard(UnityEngine.Object target)
        {
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        private void RaiseChanged()
        {
            Changed?.Invoke();
        }

        private void RaisePresented()
        {
            Presented?.Invoke();
        }
    }
}
