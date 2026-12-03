using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class ArtPrototypeGameViewFit
{
    private const string ArtScene = "Assets/_Project/Scenes/ArtPrototype.unity";
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly System.Type GameView = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");

    static ArtPrototypeGameViewFit()
    {
        if (Application.isBatchMode) return;

        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
                EditorApplication.delayCall += FitArtPrototype;
        };
        EditorApplication.delayCall += FitArtPrototype;
    }

    private static void FitArtPrototype()
    {
        if (GameView == null || SceneManager.GetActiveScene().path != ArtScene) return;

        foreach (var preview in Resources.FindObjectsOfTypeAll(GameView))
            if (preview is EditorWindow window)
                FitIfCropped(window);
    }

    // Unity 2022.3 exposes the Game preview's viewport transform only inside the editor.
    // Using its own fit scale preserves the selected resolution and the running game.
    internal static bool FitIfCropped(EditorWindow window)
    {
        var zoom = GameView?.GetField("m_ZoomArea", Members)?.GetValue(window);
        var target = GameView?.GetProperty("targetInContent", Members)?.GetValue(window);
        var fitScale = GameView?.GetField("m_defaultScale", Members)?.GetValue(window);
        if (zoom == null || !(target is Rect content) || !(fitScale is float scale) ||
            scale <= 0f || content.width <= 0f || content.height <= 0f)
            return false;

        var zoomType = zoom.GetType();
        if (!(zoomType.GetProperty("shownArea", Members)?.GetValue(zoom) is Rect shown) ||
            ContainsPreview(shown, content))
            return false;

        var setTransform = zoomType.GetMethod("SetTransform", Members, null,
            new[] { typeof(Vector2), typeof(Vector2) }, null);
        var center = GameView.GetMethod("EnforceZoomAreaConstraints", Members);
        if (setTransform == null || center == null) return false;

        setTransform.Invoke(zoom, new object[] { Vector2.zero, Vector2.one * scale });
        center.Invoke(window, null);
        window.Repaint();
        return true;
    }

    private static bool ContainsPreview(Rect shown, Rect target)
    {
        const float tolerance = 1f;
        return shown.xMin <= target.xMin + tolerance && shown.yMin <= target.yMin + tolerance &&
            shown.xMax >= target.xMax - tolerance && shown.yMax >= target.yMax - tolerance;
    }
}
