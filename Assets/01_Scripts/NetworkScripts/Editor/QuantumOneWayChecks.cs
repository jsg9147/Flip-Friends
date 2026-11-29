using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FlipFriends.Maps;
using FlipFriends.Network;
using Photon.Deterministic;
using Quantum;
using UnityEditor;
using UnityEngine;
using LogType = UnityEngine.LogType;

// 공식 Stage 1의 일방통행 발판을 실제 입력으로 검사한다. 바닥 높이의 첫 발판(x 9~10, 윗변 -2)을 옆으로 통과한 뒤
// 그 아래에서 점프해 윗변에 서는지, 같은 입력 기록을 새 러너로 재생해 체크섬이 같은지 본다.
public static class QuantumOneWayChecks
{
    public const string StagePath = QuantumOfficialStageWriter.ContentRoot + "/official-stage-1/Stage.asset";
    private const int RecordTicks = 600;
    private static readonly FP FloorTop = -3, PlatformTop = -2, PlatformCenterX = FP.FromString("9.5"), PassedX = FP.FromString("8.3");
    public static string Status { get; private set; } = "미실행";

    [MenuItem("Tools/Flip Friends/Quantum/Check One-Way Stage 1")]
    public static async void RunStandalone()
    {
        int errors = 0; Application.LogCallback onLog = (_, _, type) => { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++; };
        Application.logMessageReceived += onLog;
        try
        {
            if (!EditorApplication.isPlaying) throw new InvalidOperationException("Play 모드에서 실행합니다.");
            Status = "Play 모드 검사"; await Run(); Require(errors == 0, "실행 중 Unity 오류0"); Status += "\nUnity 오류0 통과";
        }
        catch (Exception error) { Status = "실패: " + error; Debug.LogException(error); }
        finally { Application.logMessageReceived -= onLog; File.WriteAllText("Logs/QuantumOneWayChecks.txt", Status); }
    }

    private static RuntimeConfig Config()
    {
        var config = new RuntimeConfig { FlipFriendsPlayerCount = 1 };
        QuantumGameContent.Prepare(AssetDatabase.LoadAssetAtPath<QuantumOfficialStageAsset>(StagePath), config);
        return config;
    }

    private static FP Foot(Transform2D t, FlipFriendsPlayer p) => t.Position.Y + FlipFriendsInteractionSystem.Offset(p).Y - FlipFriendsInteractionSystem.HalfSize(p).Y;

    public static async Task Run()
    {
        var session = new QuantumGameSession(); QuantumRunner replay = null;
        var expected = new Dictionary<int, ulong>(); var actual = new Dictionary<int, ulong>(); var trace = new List<string>();
        bool passedThrough = false, landedOnTop = false, roseThrough = false; int jumpStart = -1;
        session.InputSource = (tick, player) =>
        {
            var frame = session.Runner?.Game.Frames.Verified;
            if (frame == null || tick < 60 || player != 0) return default;
            var query = frame.Filter<Transform2D, FlipFriendsPlayer>();
            if (!query.Next(out _, out var t, out var p)) return default;
            var input = new Quantum.Input();
            FP target = passedThrough ? PlatformCenterX : PassedX - 1;
            input.Horizontal = FPMath.Clamp((target - t.Position.X) * 4 - p.Velocity.X, -FP._1, FP._1);
            if (passedThrough && jumpStart < 0 && p.IsGrounded && FPMath.Abs(t.Position.X - PlatformCenterX) < FP.FromString("0.1") && FPMath.Abs(p.Velocity.X) < FP.FromString("0.2"))
                jumpStart = tick;
            input.Jump = jumpStart >= 0 && tick - jumpStart < 20;
            return input;
        };
        try
        {
            using (QuantumCallback.SubscribeManual<CallbackSimulateFinished>(callback =>
            {
                if (!callback.Frame.IsVerified || callback.Frame.Number > RecordTicks) return;
                if (callback.Game == session.Runner?.Game)
                {
                    var query = callback.Frame.Filter<Transform2D, FlipFriendsPlayer>();
                    while (query.Next(out _, out var t, out var p))
                    {
                        var foot = Foot(t, p);
                        // 바닥에 선 채 발판 칸(바닥 위 1칸)을 지나 왼쪽까지 갔으면 옆 통과다.
                        // Ground는 Composite 윤곽이라 윗면이 정확히 -3이 아니다(-2.99997). 일방통행 윗변은 FP로 정확하다.
                        if (p.IsGrounded && FPMath.Abs(foot - FloorTop) < FP.FromString("0.01") && t.Position.X < PassedX) passedThrough = true;
                        if (jumpStart >= 0 && foot > PlatformTop && p.Velocity.Y > 0) roseThrough = true;
                        if (roseThrough && p.IsGrounded && foot == PlatformTop && FPMath.Abs(t.Position.X - PlatformCenterX) < FP._0_50) landedOnTop = true;
                        if (callback.Frame.Number % 10 == 0) trace.Add($"{callback.Frame.Number} pos={t.Position} foot={foot} v={p.Velocity} grounded={p.IsGrounded}");
                    }
                    if (callback.Frame.Number % 120 == 0) expected[callback.Frame.Number] = callback.Frame.CalculateChecksum();
                }
                if (callback.Game == replay?.Game && callback.Frame.Number % 120 == 0) actual[callback.Frame.Number] = callback.Frame.CalculateChecksum();
            }))
            {
                await session.StartLocalAsync(Config()); session.Runner.IsSessionUpdateDisabled = true;
                for (int i = 0; i < RecordTicks + 300 && !expected.ContainsKey(RecordTicks); i++) session.Runner.Service(1f / 60);
                File.WriteAllText("Logs/QuantumOneWayTrace.txt", string.Join("\n", trace));
                Require(passedThrough, "바닥에서 일방통행 칸 옆으로 통과");
                Require(roseThrough, "아래에서 점프로 윗변 위까지 관통");
                Require(landedOnTop, "일방통행 윗변(-2)에 착지·접지");
                var record = session.Runner.Game.GetRecordedReplay(includeChecksums: true); var serializer = new QuantumUnityJsonSerializer();
                replay = QuantumRunner.StartGame(new SessionRunner.Arguments { RunnerId = "FF_ONEWAY_REPLAY", RuntimeConfig = serializer.ConfigFromByteArray<RuntimeConfig>(record.RuntimeConfigData.Decode(), compressed: true),
                    SessionConfig = record.DeterministicConfig, ReplayProvider = record.CreateInputProvider(), InitialTick = record.InitialTick, FrameData = record.InitialFrameData, GameMode = DeterministicGameMode.Replay, PlayerCount = 1 });
                replay.IsSessionUpdateDisabled = true;
                for (int i = 0; i < RecordTicks + 300 && !actual.ContainsKey(RecordTicks); i++) replay.Service(i % 2 == 0 ? 1f / 30 : 1f / 120);
                Require(expected.Count == 5 && actual.Count == 5 && expected.All(p => actual[p.Key] == p.Value), "새 러너 재생 확정 체크섬5개 일치");
                Status += "\n통과: 옆 통과·아래 관통·윗변 착지·재생5개\n" + string.Join("\n", expected.Select(p => p.Key + ": " + p.Value));
            }
        }
        finally { if (replay != null) await replay.ShutdownAsync(); await session.StopAsync(); }
    }

    private static void Require(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException("일방통행 검사 실패: " + label);
        Status += "\n" + label;
    }
}
