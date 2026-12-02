#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Делает так, чтобы кнопка Play всегда запускала AR Lab 3D:
/// - Play стартует со сцены ARLabMain, какая бы сцена ни была открыта;
/// - при открытии проекта в пустой безымянной сцене автоматически открывается ARLabMain;
/// - включает оба режима ввода (старый Input + Input System), чтобы не появлялось окно о native backend.
/// </summary>
[InitializeOnLoad]
public static class ARLabEditorStartup
{
    public const string MainScenePath = "Assets/Scenes/ARLabMain.unity";

    static ARLabEditorStartup()
    {
        EditorApplication.delayCall += Apply;
    }

    static void Apply()
    {
        var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainScenePath);
        if (sceneAsset == null) return;

        EditorSceneManager.playModeStartScene = sceneAsset;

        if (!EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Scene active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && !active.isDirty)
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        }

        EnableBothInputHandlers();
    }

    static void EnableBothInputHandlers()
    {
        var ps = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
        if (ps == null) return;
        var so = new SerializedObject(ps);
        var prop = so.FindProperty("activeInputHandler");
        if (prop != null && prop.intValue != 2)
        {
            prop.intValue = 2; // Both
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log("[ARLab] Active Input Handling = Both (вступит в силу после перезапуска Unity).");
        }
    }

    [MenuItem("AR Lab 3D/Открыть главную сцену")]
    public static void OpenMainScene()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
    }

    [MenuItem("AR Lab 3D/Собрать версию для Windows")]
    public static void BuildWindowsMenu() => BuildWindows();

    /// <summary>Batch: -executeMethod ARLabEditorStartup.BuildWindows -arlabOut "C:/path/ARLab3D.exe"</summary>
    public static void BuildWindows()
    {
        string outPath = "Builds/Windows/AR Lab 3D.exe";
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-arlabOut") outPath = args[i + 1];

        var options = new BuildPlayerOptions
        {
            scenes = new[] { MainScenePath },
            locationPathName = outPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"[ARLab] Windows build: {report.summary.result}, {report.summary.totalErrors} errors -> {outPath}");
        if (Application.isBatchMode)
            EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }
}
#endif
