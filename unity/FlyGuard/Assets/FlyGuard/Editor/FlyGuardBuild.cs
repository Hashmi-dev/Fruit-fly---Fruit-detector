// Editor helpers for Fly Guard. They appear in Unity's menu bar under "Fly Guard".
//
// - Create Materials: saves two small materials into Assets/FlyGuard/Resources. The game copies them
//   for everything it draws. Without them a built game could lose its shaders (Unity removes shaders
//   that no saved asset uses), and everything would turn pink or flat.
// - Build Linux Player / Build Windows Player: makes a stand-alone game next to the project folder.

using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

public static class FlyGuardBuild
{
    const string ResourceFolder = "Assets/FlyGuard/Resources";

    [MenuItem("Fly Guard/Create Materials")]
    public static void CreateMaterials()
    {
        Directory.CreateDirectory(ResourceFolder);
        AssetDatabase.Refresh();
        bool usesRenderPipeline = GraphicsSettings.currentRenderPipeline != null;  // URP or built-in?
        MakeMaterial("FlyGuardLit", usesRenderPipeline ? "Universal Render Pipeline/Lit" : "Standard");
        MakeMaterial("FlyGuardUnlit", usesRenderPipeline ? "Universal Render Pipeline/Unlit" : "Sprites/Default");
        AssetDatabase.SaveAssets();
    }

    static void MakeMaterial(string name, string shaderName)
    {
        string path = ResourceFolder + "/" + name + ".mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;  // already there
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogWarning("Fly Guard: shader not found: " + shaderName);
            return;
        }
        AssetDatabase.CreateAsset(new Material(shader), path);
        Debug.Log("Fly Guard: created " + path);
    }

    [MenuItem("Fly Guard/Build Linux Player")]
    public static void BuildLinux()
    {
        Build(BuildTarget.StandaloneLinux64, "../FlyGuardBuild/Linux/FlyGuard.x86_64");
    }

    [MenuItem("Fly Guard/Build Windows Player")]
    public static void BuildWindows()
    {
        Build(BuildTarget.StandaloneWindows64, "../FlyGuardBuild/Windows/FlyGuard.exe");
    }

    static void Build(BuildTarget target, string outputPath)
    {
        CreateMaterials();
        string[] sceneIds = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" });  // any scene works: the game builds itself
        if (sceneIds.Length == 0)
        {
            Debug.LogError("Fly Guard: no scene found in Assets. Save an empty scene first.");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }
        string scene = AssetDatabase.GUIDToAssetPath(sceneIds[0]);
        BuildReport report = BuildPipeline.BuildPlayer(new[] { scene }, outputPath, target, BuildOptions.None);
        Debug.Log("Fly Guard build: " + report.summary.result + " -> " + outputPath);
        if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
