using CargoFlow.Simulation.Planning;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace CargoFlow.Gameplay
{
    /// <summary>
    /// Wires Level 01 Plan Mode onto the generated CargoFlowPrototype scene when Play starts. It only activates if the
    /// loaded scene contains a root object named "CargoFlowPrototype", so other scenes (SampleScene) are unaffected,
    /// and the saved scene file needs no edits. Creates the plan, the board view, the input controller and the HUD.
    /// </summary>
    public sealed class CargoFlowPlanBootstrap : MonoBehaviour
    {
        private const string SceneRootName = "CargoFlowPrototype";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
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

            var session = new PlanSession(Level01PlanFactory.CreatePlan());

            Transform root = sceneRoot.transform;
            var view = gameObject.AddComponent<PlanBoardView>();
            view.Init(session, root,
                MaterialOf(root, "Board/Cells/Cell_0_0"),          // teal: belt body
                MaterialOf(root, "Environment/Table"),             // cream: arrows
                MaterialOf(root, "Environment/Table"));            // cream: selectable-cell frame

            var input = gameObject.AddComponent<PlanInputController>();
            input.Init(session, camera);

            var run = gameObject.AddComponent<RunController>();
            run.Init(session, view, input, root,
                MaterialOf(root, "Board/Cells/Cell_0_2"),          // terracotta: failure markers
                new[] { Level01PlanFactory.ParcelId });

            PlanHud.Create(session, run, Level01PlanFactory.LevelTitle,
                "PLAN  -  Deliver " + Level01PlanFactory.ParcelId + " to " + Level01PlanFactory.DestinationId);
        }

        private static Material MaterialOf(Transform root, string path)
        {
            Transform t = root.Find(path);
            var renderer = t != null ? t.GetComponent<Renderer>() : null;
            if (renderer != null && renderer.sharedMaterial != null) return renderer.sharedMaterial;
            Debug.LogWarning("[Cargo Flow] Material source '" + path + "' not found; using the default material.");
            return null; // views fall back to the primitive's default material
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }
    }
}
