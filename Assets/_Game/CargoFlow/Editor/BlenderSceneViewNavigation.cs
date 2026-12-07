
using UnityEngine;
using UnityEditor;

[InitializeOnLoad]
public static class BlenderSceneViewNavigation
{
    private const float OrbitStep = 15f;

    static BlenderSceneViewNavigation()
    {
        SceneView.duringSceneGui += OnSceneGUI;
    }

    private static void OnSceneGUI(SceneView view)
    {
        Event e = Event.current;

        if (e == null || e.type != EventType.KeyDown)
            return;

        // Avoid interfering with text fields and Alt-based Unity controls.
        if (EditorGUIUtility.editingTextField || e.alt)
            return;

        bool reverse = e.control || e.command;
        bool handled = true;

        switch (e.keyCode)
        {
            // NUMPAD 7: TOP / BOTTOM
            case KeyCode.Keypad7:
                SetView(
                    view,
                    reverse ? Vector3.down : Vector3.up,
                    Vector3.forward
                );
                break;

            // NUMPAD 1: FRONT / BACK
            case KeyCode.Keypad1:
                SetView(
                    view,
                    reverse ? Vector3.forward : Vector3.back,
                    Vector3.up
                );
                break;

            // NUMPAD 3: RIGHT / LEFT
            case KeyCode.Keypad3:
                SetView(
                    view,
                    reverse ? Vector3.left : Vector3.right,
                    Vector3.up
                );
                break;

            // NUMPAD 5: PERSPECTIVE / ORTHOGRAPHIC
            case KeyCode.Keypad5:
                view.LookAt(
                    view.pivot,
                    view.rotation,
                    view.size,
                    !view.orthographic,
                    true
                );
                break;

            // NUMPAD 2: ORBIT DOWN
            case KeyCode.Keypad2:
                Orbit(view, 0f, OrbitStep);
                break;

            // NUMPAD 4: ORBIT LEFT
            case KeyCode.Keypad4:
                Orbit(view, -OrbitStep, 0f);
                break;

            // NUMPAD 6: ORBIT RIGHT
            case KeyCode.Keypad6:
                Orbit(view, OrbitStep, 0f);
                break;

            // NUMPAD 8: ORBIT UP
            case KeyCode.Keypad8:
                Orbit(view, 0f, -OrbitStep);
                break;

            // NUMPAD +: ZOOM IN
            case KeyCode.KeypadPlus:
                Zoom(view, 0.8f);
                break;

            // NUMPAD -: ZOOM OUT
            case KeyCode.KeypadMinus:
                Zoom(view, 1.25f);
                break;

            // NUMPAD .: FRAME SELECTED
            case KeyCode.KeypadPeriod:
                view.FrameSelected();
                break;

            default:
                handled = false;
                break;
        }

        if (handled)
        {
            e.Use();
            view.Repaint();
        }
    }

    // Set fixed Blender-style orthographic views.
    private static void SetView(
        SceneView view,
        Vector3 cameraDirection,
        Vector3 upDirection)
    {
        Quaternion rotation = Quaternion.LookRotation(
            -cameraDirection,
            upDirection
        );

        view.LookAt(
            view.pivot,
            rotation,
            view.size,
            true,
            true
        );
    }

    // Orbit around the current pivot.
    private static void Orbit(
        SceneView view,
        float horizontal,
        float vertical)
    {
        Quaternion rotation = view.rotation;

        if (horizontal != 0f)
        {
            rotation = Quaternion.AngleAxis(
                horizontal,
                Vector3.up
            ) * rotation;
        }

        if (vertical != 0f)
        {
            Vector3 right = rotation * Vector3.right;

            rotation = Quaternion.AngleAxis(
                vertical,
                right
            ) * rotation;
        }

        view.LookAt(
            view.pivot,
            rotation,
            view.size,
            view.orthographic,
            true
        );
    }

    // Zoom relative to the current Scene view.
    private static void Zoom(SceneView view, float multiplier)
    {
        float newSize = Mathf.Clamp(
            view.size * multiplier,
            0.01f,
            100000f
        );

        view.LookAt(
            view.pivot,
            view.rotation,
            newSize,
            view.orthographic,
            true
        );
    }
}