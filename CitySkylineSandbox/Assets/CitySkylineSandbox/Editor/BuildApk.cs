using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildApk
{
    const string Root = "Assets/CitySkylineSandbox/";

    // Runs when the project loads, so Unity Cloud Build gets these settings too
    [InitializeOnLoadMethod]
    static void Configure()
    {
        var scene = Root + "Main.unity";
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scene, true) };
        if (PlayerSettings.colorSpace != ColorSpace.Gamma) PlayerSettings.colorSpace = ColorSpace.Gamma;
        PlayerSettings.productName = "City Skyline Sandbox";
        PlayerSettings.companyName = "CitySkyline";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.cityskyline.sandbox");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "icon.png");
        if (icon) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (assets.Length == 0) return;
        var gs = new SerializedObject(assets[0]);
        var strip = gs.FindProperty("m_InstancingStripping");
        if (strip != null) { strip.intValue = 2; gs.ApplyModifiedProperties(); }
    }

    [MenuItem("City Skyline/Build APK")]
    public static void Build()
    {
        Configure();
        var scene = Root + "Main.unity";
        Directory.CreateDirectory("Builds");
        var report = BuildPipeline.BuildPlayer(new[] { scene }, "Builds/CitySkylineSandbox.apk", BuildTarget.Android, BuildOptions.None);
        if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Build failed, see the Console");
    }
}

// Runs during every build (Cloud Build too), after the textures are imported
public class IconStep : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;
    static Texture2D Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/CitySkylineSandbox/" + n);
    public void OnPreprocessBuild(BuildReport report)
    {
        Texture2D icon = Tex("icon.png"), back = Tex("icon_bg.png"), front = Tex("icon_fg.png");
        if (!icon) throw new BuildFailedException("icon.png is missing");
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        if (report.summary.platform != BuildTarget.Android) return;
        foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
        {
            var list = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            foreach (var p in list)
                if (p.maxLayerCount > 1) p.SetTextures(back, front);
                else p.SetTextures(icon);
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, list);
        }
    }
}
