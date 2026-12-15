using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlipFriends.Maps;
using FlipFriends.Network;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

// 체험판 빌드. Resources에 있는 에셋은 참조가 없어도 빌드에 들어가므로, 본편 맵을 빌드 동안만 Assets 밖으로 옮긴다.
public static class DemoBuilder
{
    private const string ProductName = "Slime Climb Demo";
    private const string ResourcesRoot = "Assets/QuantumUser/Resources";
    private const string StashRoot = "Library/DemoBuildStash";
    private const string PreviewMenu = "Tools/Flip Friends/Demo/에디터에서 체험판으로 실행";
    private const string DemoCatalogInResources = ResourcesRoot + "/" + QuantumOfficialStageCatalog.DemoResourceName + ".asset";

    private static readonly string[] Scenes = { "Assets/00_Scenes/Main.unity", "Assets/00_Scenes/QuantumPlay.unity" };
    private static readonly string[] UsageMapPrefixes =
    {
        "FlipFriendsCustomMap", "FlipFriendsDevice", "FlipFriendsInteractionMap", "FlipFriendsRespawnMap",
        "FlipFriendsRopeMap", "FlipFriendsTestMap", "FlipFriendsTilemap"
    };
    // 빌드 보고서에 이 경로가 있으면 본편 콘텐츠가 새어 나간 것이다.
    private static readonly string[] ForbiddenPaths =
    {
        QuantumOfficialStageWriter.ContentRoot + "/", QuantumOfficialStageWriter.CatalogPath,
        "Assets/03_Prefabs/Stage/", "Assets/03_Prefabs/MapEditor/", "Assets/00_Scenes/MapEditor.unity", "Assets/00_Scenes/QuantumOfficialStages/"
    };

    // 같은 폴더의 경사 타일은 체험판 맵도 쓰므로 맵 프리팹만 막는다.
    private const string OfficialPrefabRoot = "Assets/03_Prefabs/OfficialStages/";

    internal static bool IsBuilding { get; private set; }

    [MenuItem(PreviewMenu)]
    private static void TogglePreview() => SessionState.SetBool(DemoBuild.EditorPreviewKey, !DemoBuild.IsActive);

    [MenuItem(PreviewMenu, true)]
    private static bool ValidatePreview()
    {
        Menu.SetChecked(PreviewMenu, DemoBuild.IsActive);
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    [MenuItem("Tools/Flip Friends/Demo/체험판 빌드 (공개용)")]
    public static void BuildRelease() => Build("Builds/Demo", BuildOptions.None);

    // 개발 빌드만 개발 Photon에 연결하므로 Steam 앱이 없을 때 지인 온라인 시험에 쓴다.
    [MenuItem("Tools/Flip Friends/Demo/체험판 빌드 (지인 온라인 시험용)")]
    public static void BuildOnlineTest() => Build("Builds/DemoOnlineTest", BuildOptions.Development);

    // 빌드 도중 에디터가 꺼지면 옮겨 둔 맵이 남는다. 다음에 열 때 되돌린다.
    [InitializeOnLoadMethod]
    private static void RecoverInterruptedBuild()
    {
        if (!Directory.Exists(StashRoot)) return;
        EditorApplication.delayCall += () =>
        {
            if (IsBuilding || !Directory.Exists(StashRoot)) return;
            Restore();
            Debug.LogWarning("중단된 체험판 빌드가 옮겨 둔 본편 맵을 되돌렸습니다.");
        };
    }

    private static void Build(string folder, BuildOptions options)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("정지 상태에서만 체험판을 빌드합니다.");
        if (Directory.Exists(StashRoot)) Restore();
        string productName = PlayerSettings.productName;
        IsBuilding = true;
        try
        {
            Stash();
            PlayerSettings.productName = ProductName;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = folder + "/" + ProductName + ".exe",
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = options,
                extraScriptingDefines = new[] { DemoBuild.DefineSymbol }
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"체험판 빌드 실패: {report.summary.result}, 오류 {report.summary.totalErrors}건");
            int count = VerifyContents(report);
            foreach (string pattern in new[] { "*_DoNotShip", "*_ButDontShipItWithYourGame" })
                foreach (string debugFolder in Directory.GetDirectories(folder, pattern)) Directory.Delete(debugFolder, true);
            Debug.Log($"[체험판 빌드] 완료: {report.summary.outputPath}, 에셋 {count}개, 본편 맵·맵 에디터 0개");
        }
        finally
        {
            PlayerSettings.productName = productName;
            Restore();
            IsBuilding = false;
        }
    }

    private static int VerifyContents(BuildReport report)
    {
        var paths = report.packedAssets.SelectMany(pack => pack.contents).Select(asset => asset.sourceAssetPath)
            .Where(path => !string.IsNullOrEmpty(path)).Distinct().ToArray();
        Directory.CreateDirectory("Logs");
        File.WriteAllLines("Logs/DemoBuildAssets.txt", paths.OrderBy(path => path, StringComparer.Ordinal));
        var leaked = paths.Where(IsForbidden).ToArray();
        if (leaked.Length > 0)
            throw new InvalidOperationException("체험판에 본편 콘텐츠가 포함되었습니다:\n" + string.Join("\n", leaked));
        int stages = paths.Count(path => path.StartsWith(QuantumOfficialStageWriter.DemoContentRoot + "/", StringComparison.Ordinal) && path.EndsWith("/Stage.asset", StringComparison.Ordinal));
        if (stages != 5) throw new InvalidOperationException($"체험판 맵이 5개가 아닙니다: {stages}개");
        return paths.Length;
    }

    private static bool IsForbidden(string path) =>
        ForbiddenPaths.Any(forbidden => path.StartsWith(forbidden, StringComparison.Ordinal)) ||
        path.StartsWith(OfficialPrefabRoot, StringComparison.Ordinal) && path.EndsWith(".prefab", StringComparison.Ordinal);

    private static IEnumerable<string> ExcludedAssets()
    {
        yield return QuantumOfficialStageWriter.ContentRoot;
        yield return QuantumOfficialStageWriter.CatalogPath;
        foreach (string path in Directory.GetFiles(ResourcesRoot, "*.asset"))
            if (UsageMapPrefixes.Any(prefix => Path.GetFileName(path).StartsWith(prefix, StringComparison.Ordinal)))
                yield return path.Replace('\\', '/');
    }

    private static void Stash()
    {
        var excluded = ExcludedAssets().ToArray();
        Directory.CreateDirectory(StashRoot);
        foreach (string path in excluded)
        {
            string stashed = StashRoot + "/" + Path.GetFileName(path);
            FileUtil.MoveFileOrDirectory(path, stashed);
            FileUtil.MoveFileOrDirectory(path + ".meta", stashed + ".meta");
        }
        if (!AssetDatabase.CopyAsset(QuantumOfficialStageCatalog.DemoAssetPath, DemoCatalogInResources))
            throw new InvalidOperationException("체험판 맵 목록을 Resources에 넣지 못했습니다.");
        AssetDatabase.Refresh();
    }

    private static void Restore()
    {
        AssetDatabase.DeleteAsset(DemoCatalogInResources);
        if (!Directory.Exists(StashRoot)) return;
        foreach (string stashed in Directory.GetFileSystemEntries(StashRoot))
            FileUtil.MoveFileOrDirectory(stashed, ResourcesRoot + "/" + Path.GetFileName(stashed));
        Directory.Delete(StashRoot);
        AssetDatabase.Refresh();
    }

    // Main 씬이 직접 참조하는 사용례 맵과 맵 에디터 팔레트를 체험판에서 떼어 낸다.
    private sealed class SceneStripper : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (!IsBuilding) return;
            foreach (var flow in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<QuantumGameFlow>(true)))
            {
                var serialized = new SerializedObject(flow);
                serialized.FindProperty("supportedMaps").ClearArray();
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
