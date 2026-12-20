using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Сборка Windows-версии игры из командной строки:
/// Unity.exe -batchmode -quit -projectPath . -executeMethod BuildScript.BuildWindows</summary>
public static class BuildScript
{
    public static void BuildWindows()
    {
        ConfigureShadowModel();

        Directory.CreateDirectory("Assets/Scenes");
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject go = new GameObject("ArenaRift");
        go.AddComponent<ArenaRiftGame>();
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true) };

        BuildPlayerOptions opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = "Build/ArenaRift.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        UnityEditor.Build.Reporting.BuildReport report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("ARENA_BUILD_RESULT: " + report.summary.result + " size=" + report.summary.totalSize);
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            EditorApplication.Exit(1);
        }
    }

    /// <summary>Сглаженные нормали для OBJ-модели Фантома (в исходнике их нет).</summary>
    static void ConfigureShadowModel()
    {
        const string objPath = "Assets/Resources/PurpleX_Character.obj";
        if (!File.Exists(objPath)) return;
        AssetDatabase.ImportAsset(objPath, ImportAssetOptions.ForceUpdate);
        ModelImporter mi = AssetImporter.GetAtPath(objPath) as ModelImporter;
        if (mi == null) return;
        mi.importNormals = ModelImporterNormals.Calculate;
        mi.normalSmoothingAngle = 62f;
        mi.isReadable = true;
        mi.importBlendShapes = false;
        mi.importAnimation = false;
        mi.SaveAndReimport();
        Debug.Log("SHADOW_IMPORT: normals=Calculate angle=62");
    }
}
