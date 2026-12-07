#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace CargoFlow.Visuals.Editor
{
    /// <summary>
    /// Adds clickable Run, Pause, Resume, and Stop buttons + live phase telemetry
    /// directly inside the Unity Inspector for CF_BeltScrollDriver.
    /// Place this script inside an "Editor" folder (e.g. Assets/CargoFlow/Editor/).
    /// </summary>
    [CustomEditor(typeof(CF_BeltScrollDriver))]
    public class CF_BeltScrollDriverEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            CF_BeltScrollDriver driver = (CF_BeltScrollDriver)target;

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Belt Playback Controls (Play Mode)", EditorStyles.boldLabel);

            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(driver.IsRunning))
                    {
                        if (GUILayout.Button("Run", GUILayout.Height(26)))
                            driver.Run();
                    }

                    using (new EditorGUI.DisabledScope(!driver.IsRunning))
                    {
                        if (GUILayout.Button("Pause", GUILayout.Height(26)))
                            driver.Pause();
                    }

                    using (new EditorGUI.DisabledScope(!driver.IsPaused))
                    {
                        if (GUILayout.Button("Resume", GUILayout.Height(26)))
                            driver.Resume();
                    }

                    using (new EditorGUI.DisabledScope(driver.IsStopped))
                    {
                        if (GUILayout.Button("Stop", GUILayout.Height(26)))
                            driver.Stop();
                    }
                }
            }

            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    $"State: {driver.CurrentState}   |   Phase: {driver.CurrentPhase:0.000}   |   Speed: {driver.EffectiveTilesPerSecond:0.00} tiles/s",
                    MessageType.Info
                );
                Repaint();
            }
            else
            {
                EditorGUILayout.HelpBox("Enter Play Mode to test Run / Pause / Resume / Stop live.", MessageType.None);
            }
        }
    }
}
#endif
