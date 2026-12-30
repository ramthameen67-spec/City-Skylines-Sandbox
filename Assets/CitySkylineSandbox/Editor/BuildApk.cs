using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildApk
{
    const string Root = "Assets/CitySkylineSandbox/";

    [InitializeOnLoadMethod]
    static void Setup() { if (PlayerSettings.colorSpace != ColorSpace.Gamma) PlayerSettings.colorSpace = ColorSpace.Gamma; }

    [MenuItem("City Skyline/Build APK")]
    public static void Build()
    {
        var scene = Root + "Main.unity";
        var s = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        EditorSceneManager.SaveScene(s, scene);
        PlayerSettings.productName = "City Skyline Sandbox";
        PlayerSettings.companyName = "CitySkyline";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.cityskyline.sandbox");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "icon.png");
        if (icon) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        var gs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        var strip = gs.FindProperty("m_InstancingStripping");
        if (strip != null) { strip.intValue = 2; gs.ApplyModifiedProperties(); }
        Directory.CreateDirectory("Builds");
        var report = BuildPipeline.BuildPlayer(new[] { scene }, "Builds/CitySkylineSandbox.apk", BuildTarget.Android, BuildOptions.None);
        if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Build failed, see the Console");
    }
}
