using CargoFlow.Gameplay.Feel;
using CargoFlow.Gameplay.Tutorial;
using CargoFlow.Simulation.Planning;
using CargoFlow.Visuals;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Wires Plan Mode for one level (Level 01 unless the scene root has a LevelSelection) onto the generated CargoFlowPrototype scene when Play starts. It only activates if the
    /// loaded scene contains a root object named "CargoFlowPrototype", so other scenes (SampleScene) are unaffected,
    /// and the saved scene file needs no edits. Creates the plan, the board view, the input controller and the HUD.
    /// </summary>
    public sealed class CargoFlowPlanBootstrap : MonoBehaviour
    {
        private const string SceneRootName = "CargoFlowPrototype";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            // a level opened from the map is loaded later, so every scene load is watched, not only the first
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            StartIfLevel();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { StartIfLevel(); }

        private static void StartIfLevel()
        {
            if (GameObject.Find(SceneRootName) == null) return;
            if (FindFirstObjectByType<CargoFlowPlanBootstrap>() != null) return;
            new GameObject("PlanMode").AddComponent<CargoFlowPlanBootstrap>();
        }

        private void Start()
        {
            GameObject sceneRoot = GameObject.Find(SceneRootName);
            Camera camera = Camera.main;
            if (sceneRoot == null || camera == null)
            {
                Debug.LogWarning("[Cargo Flow] Plan Mode needs the CargoFlowPrototype scene root and a MainCamera. Not started.");
                return;
            }

            EnsureEventSystem();

            Transform root = sceneRoot.transform;
            var selection = root.GetComponent<LevelSelection>();       // optional: the level this scene is dressed for
            var bench = root.GetComponent<DiverterTestBench>();        // developer test scene only: not a level
            var merging = root.GetComponent<MergerTestBench>();        // likewise
            if (merging != null) merging.Arrange();                    // moves the test scene's sources and parcels first
            LevelDefinition level = merging != null ? merging.Definition() : bench != null ? bench.Definition()
                : LevelDefinition.Of(selection != null ? selection.Level : LevelId.Level01);

            var session = new PlanSession(level.CreatePlan()) { UndoLimit = level.UndoLimit };
            var style = root.GetComponent<BoardPresentationStyle>();   // optional: continuous floor presentation

            var view = gameObject.AddComponent<PlanBoardView>();
            view.Init(session, root,
                MaterialOf(root, "Board/Cells/Cell_0_0"),          // teal: belt body
                MaterialOf(root, "Environment/Table"),             // cream: arrows
                MaterialOf(root, "Environment/Table"),             // cream: selectable-cell frame
                root.GetComponent<ConveyorVisualSet>(),            // optional: null keeps the procedural belts
                style);

            // chapters 3 and 4: crates, barriers, drums and cones on the obstacle cells
            LevelSpec spec = AuthoredLevels.Spec(level.Id);
            ObstacleDresser.Dress(root, session.Plan.Setup, view.FloorHeight, spec != null ? spec.LookOf : (System.Func<CargoFlow.Simulation.GridPos, ObstacleLook>)null);

            // the parcels wear the cargo skin chosen in the shop (a dye through property blocks; the art is untouched)
            Economy.SkinPainter.Paint(root, Economy.CargoSkins.Equipped);

            var input = gameObject.AddComponent<PlanInputController>();
            if (style != null)
            {
                input.Init(session, camera, style.FloorHeight, view.SetPointedCell);
                input.SetTouchAids(FindObjectsByType<CellHitTarget>(FindObjectsSortMode.None),
                    PlanInputController.TouchPixels(Screen.dpi, Screen.width, Screen.height));
            }
            else input.Init(session, camera);

            var run = gameObject.AddComponent<RunController>();
            run.Init(session, view, input, root,
                MaterialOf(root, "Board/Cells/Cell_0_2"),          // terracotta: failure markers
                level.ParcelIds,
                root.GetComponentInChildren<CF_BeltScrollDriver>(),  // optional: null if the scene has no driver
                level);

            // optional: each parcel is staged in its source's output; before the lamps, which read where it is drawn
            foreach (var emergence in root.GetComponentsInChildren<SourceEmergence>()) emergence.Init(run);

            var indicators = root.GetComponent<MachineIndicators>();   // optional scene settings
            if (indicators == null) indicators = gameObject.AddComponent<MachineIndicators>();
            indicators.Init(run);                                      // lamps of whichever machines the scene has

            PlanHud hud = PlanHud.Create(session, run, level.Title, level.Subtitle,
                camera.GetComponent<BoardCameraFraming>() != null); // the framed camera leaves room for this layout

            // sound, motion and the win card: listens to the session and the run, changes neither
            GameFeelDirector.Attach(session, run, view, hud, camera);

            // how the game works, the first time: Level 1's walkthrough and a card for each new piece
            TutorialOverlay.Attach(session, run, hud, camera, view.FloorHeight, level);

            // an establishing shot along a spline from the depot to the play view (a framed camera only)
            var framing = camera.GetComponent<BoardCameraFraming>();
            LevelIntroCamera intro = null;
            if (framing != null && session.Plan.Setup.Docks.Count > 0)
            {
                var setup = session.Plan.Setup;
                Simulation.Planning.GridMapper.CellCenter(setup.Docks[0].Position, out float dx, out float dz);
                var depot = new Vector3(dx, view.FloorHeight, dz);
                var centre = new Vector3((setup.Width - 1) * 0.5f, view.FloorHeight, (setup.Height - 1) * 0.5f);
                intro = LevelIntroCamera.Play(camera, depot, centre, input, framing, camera.GetComponent<CameraJuice>());
            }

            // chapter 3: some levels give the planning a clock; at zero the shift starts with whatever was built
            if (level.PlanSeconds.HasValue) PlanTimer.Attach(gameObject, run, hud, level.PlanSeconds.Value, intro);
        }

        private static Material MaterialOf(Transform root, string path)
        {
            Transform t = root.Find(path);
            var renderer = t != null ? t.GetComponent<Renderer>() : null;
            if (renderer != null && renderer.sharedMaterial != null) return renderer.sharedMaterial;
            Debug.LogWarning("[Cargo Flow] Material source '" + path + "' not found; using the default material.");
            return null; // views fall back to the primitive's default material
        }

        internal static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }
    }
}
