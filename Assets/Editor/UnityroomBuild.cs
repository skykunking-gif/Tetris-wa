using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// unityroom 投稿用の WebGL ビルド。メニュー: CoreGuard > Build for unityroom
// 出力先: <プロジェクト>/Builds/unityroom/Build/ の 4 ファイルをアップロードする。
public static class UnityroomBuild
{
    public const string OutputDir = "Builds/unityroom";

    [MenuItem("CoreGuard/Build for unityroom")]
    public static void BuildFromMenu()
    {
        var summary = Build();
        EditorUtility.DisplayDialog("unityroom build", summary, "OK");
        if (summary.StartsWith("Succeeded")) EditorUtility.RevealInFinder(Path.Combine(OutputDir, "Build"));
    }

    public static void ApplySettings()
    {
        PlayerSettings.productName = "CORE GUARD";
        // HUD は 1920x1080 基準。unityroom 側の表示サイズも 960x540 に合わせる。
        PlayerSettings.defaultWebScreenWidth = 960;
        PlayerSettings.defaultWebScreenHeight = 540;
        PlayerSettings.runInBackground = false;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = false; // unityroom がサーバー側で Content-Encoding を付けるので不要
        PlayerSettings.WebGL.nameFilesAsHashes = false;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.template = "APPLICATION:Default";
        AssetDatabase.SaveAssets();
    }

    public static string Build()
    {
        ApplySettings();
        if (Directory.Exists(OutputDir)) Directory.Delete(OutputDir, true);

        var opts = new BuildPlayerOptions
        {
            scenes = System.Array.ConvertAll(
                System.Array.FindAll(EditorBuildSettings.scenes, s => s.enabled), s => s.path),
            locationPathName = OutputDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        };
        BuildReport report = BuildPipeline.BuildPlayer(opts);
        var s = report.summary;
        string msg = $"{s.result}: {s.totalErrors} errors, {s.totalSize / 1024f / 1024f:F1} MB, {s.totalTime.TotalSeconds:F0}s\n{Path.GetFullPath(OutputDir)}";
        Debug.Log("[UnityroomBuild] " + msg);
        return msg;
    }
}
