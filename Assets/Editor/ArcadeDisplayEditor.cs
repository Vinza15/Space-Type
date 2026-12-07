using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(ArcadeDisplay))]
public class ArcadeDisplayEditor : Editor
{
    public override void OnInspectorGUI()
    {
        if (!Application.isPlaying)
        {
            EditorGUILayout.LabelField("Scene preview", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Menu")) Preview("menu");
                if (GUILayout.Button("Arcade HUD")) Preview("hud");
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Classic results")) Preview("classic");
                if (GUILayout.Button("Arcade results")) Preview("results");
            }
            if (GUILayout.Button("Pulse ready")) Preview("ready");
            EditorGUILayout.Space();
        }
        DrawDefaultInspector();
    }

    private void Preview(string screen)
    {
        var display = (ArcadeDisplay)target;
        UIManager ui = null;
        foreach (var root in display.gameObject.scene.GetRootGameObjects())
        {
            ui = root.GetComponentInChildren<UIManager>(true);
            if (ui != null) break;
        }
        if (ui == null) return;
        var classic = new SerializedObject(ui);
        Toggle(classic.FindProperty("menuRoot").objectReferenceValue as GameObject, screen == "menu");
        Toggle(classic.FindProperty("gameOverRoot").objectReferenceValue as GameObject, screen == "classic");
        bool arcadeHud = screen == "hud" || screen == "ready";
        var indicator = (RectTransform)serializedObject.FindProperty("pulseIndicator").objectReferenceValue;
        if (indicator != null)
        {
            Toggle(indicator.gameObject, arcadeHud);
            Toggle((GameObject)serializedObject.FindProperty("chargeMeter").objectReferenceValue, screen != "ready");
            Toggle((GameObject)serializedObject.FindProperty("readyPrompt").objectReferenceValue, screen == "ready");
            var notice = (CanvasGroup)serializedObject.FindProperty("readyNotice").objectReferenceValue;
            Toggle(notice.gameObject, screen == "ready");
        }
        foreach (string name in new[] { "menu", "hud", "results" })
        {
            var panel = serializedObject.FindProperty(name).objectReferenceValue as RectTransform;
            if (panel != null) Toggle(panel.gameObject, name == "hud" ? arcadeHud : screen == name);
        }
        SceneView.RepaintAll();
    }

    private static void Toggle(GameObject panel, bool visible)
    {
        if (panel == null || panel.activeSelf == visible) return;
        Undo.RecordObject(panel, "Preview Space Type UI");
        panel.SetActive(visible);
    }
}
