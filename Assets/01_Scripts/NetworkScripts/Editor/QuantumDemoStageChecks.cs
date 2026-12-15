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
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Input = Quantum.Input;

// 체험판에서 바꾼 구간을 실제 시뮬레이션에서 자동 입력으로 통과해 본다. Main 씬 Play와 체험판 미리보기가 필요하다.
public static class QuantumDemoStageChecks
{
    private const float HalfHeight = 0.5f;
    private const float GroundTolerance = 0.06f;

    public static string Status { get; private set; } = "미실행";

    private struct Step
    {
        public float X;
        public float Top;
        public float RopeX;
        public bool IsRope;
    }

    private sealed class Bot
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public bool IsGrounded;
        public bool IsClimbed;
        public bool IsFinished;
        public bool IsCarried;
        public bool IsHolding;
        public bool WasJumping;
        public int Reached = -1;
        public float Feet => Position.y - HalfHeight;
    }

    private static Step At(float x, float top) => new() { X = x, Top = top };
    private static Step Rope(float ropeX, float x, float top) => new() { X = x, Top = top, RopeX = ropeX, IsRope = true };

    // 바닥부터 바뀐 도착점까지 첫 오르막의 발판 중심과 윗면.
    private static readonly Step[] FirstClimb =
    {
        At(9.5f, -2), At(7.5f, -1), At(5.5f, 0), At(3.5f, 1), At(1.5f, 2), At(-0.5f, 3), At(1.5f, 4), At(4.5f, 5),
        At(9.5f, 6), At(11.5f, 7), At(9.5f, 8), At(7.5f, 9), At(5.5f, 10), At(3.5f, 11), At(1.5f, 12), At(3.5f, 13), At(6.5f, 14),
        At(11.5f, 15), At(13.5f, 16), At(11.5f, 17), At(9.5f, 18), At(7.5f, 19), At(5.5f, 20), At(3.5f, 21), At(1.5f, 22), At(3.5f, 23), At(6.5f, 24),
        At(11.5f, 25), At(13.5f, 26), At(11.5f, 27), At(9.5f, 28), At(7.5f, 29), At(5.5f, 30), At(3.5f, 31), At(1.5f, 32), At(3.5f, 33), At(7.5f, 34)
    };

    [MenuItem("Tools/Flip Friends/Demo/체험판 맵 자동 플레이 검사")]
    public static async void Run()
    {
        Status = "실행 중";
        Keyboard checkKeyboard = null;
        try
        {
            Require(EditorApplication.isPlaying && SceneManager.GetActiveScene().name == "Main" && DemoBuild.IsActive,
                "체험판 미리보기를 켠 뒤 Main에서 Play 필요");
            if (Keyboard.current is not { added: true, enabled: true })
            {
                checkKeyboard = InputSystem.AddDevice<Keyboard>();
                InputSystem.EnableDevice(checkKeyboard);
                checkKeyboard.MakeCurrent();
            }
            var flow = QuantumGameFlow.Instance;
            CheckCatalog(flow);
            var results = new List<string>
            {
                await PlayFirstClimb(flow),
                await PlayFirstSteps(flow),
                await PlaySwitchCorridor(flow)
            };
            Status = "통과: 목록 5개와 순서; " + string.Join("; ", results);
        }
        catch (Exception error) { Status = "실패: " + error; Debug.LogException(error); }
        finally
        {
            if (checkKeyboard is { added: true }) InputSystem.RemoveDevice(checkKeyboard);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/QuantumDemoStages.txt", Status);
        }
        Debug.Log("[체험판 맵] " + Status);
    }

    private static void CheckCatalog(QuantumGameFlow flow)
    {
        var stages = flow.OfficialStages.Select(stage => (stage.StageId, stage.MinimumPlayers)).ToArray();
        Require(stages.Length == 5 && flow.SupportedMaps.Length == 0, "체험판 목록은 공식 맵 5개뿐");
        Require(stages[0].MinimumPlayers == 1 && stages.Skip(1).All(stage => stage.MinimumPlayers == 2), "첫 맵만 1인");
        for (int i = 0; i < stages.Length; i++)
            Require(StageSequence.NextId(stages, stages[i].StageId, 2) == (i + 1 < stages.Length ? "official-demo-" + (i + 2) : null),
                "체험판 진행 순서 " + stages[i].StageId);
    }

    private static async Task<string> PlayFirstClimb(QuantumGameFlow flow)
    {
        await Begin(flow, 0, 1);
        var bots = Track(flow, (bot, _) => Climb(bot, FirstClimb, -3, RuntimeGoal(flow)));
        int start = Frame(flow).Number;
        await Wait(flow, () => Frame(flow).FlipFriendsCompletedFrame > 0, 120, () => "첫 오르막 완주 " + Describe(bots));
        string result = $"첫 오르막 1인 완주 {(Frame(flow).Number - start) / 60f:0}초";
        await End(flow);
        return result;
    }

    private static async Task<string> PlayFirstSteps(QuantumGameFlow flow)
    {
        const float floor = -3;
        const float ropeX = 1.5f;
        await Begin(flow, 1, 2);

        // 혼자서는 달려와 뛰어도 첫 로프에 닿지 않아야 협동이 필요하다.
        bool touchedAlone = false;
        var bots = Track(flow, (bot, slot) =>
        {
            if (slot != 0) return default;
            bool isRunningUp = bot.Position.x > 5.5f;
            float target = touchedAlone ? bot.Position.x : isRunningUp || bot.Velocity.x < -3 ? -1.5f : 8;
            bool jump = bot.IsGrounded && bot.Velocity.x < -4 && Mathf.Abs(bot.Position.x - ropeX - 1.3f) < 0.5f;
            return Move(bot, target, jump || !bot.IsGrounded, 1);
        });
        bots[0].Reached = 0;
        for (int i = 0; i < 600; i++)
        {
            touchedAlone |= bots[0].IsClimbed;
            if (i % 60 == 0) await Task.Yield();
            await Task.Delay(16);
        }
        Require(!touchedAlone, "혼자 달려 뛰어서는 첫 로프에 닿지 않음");

        // 던져진 뒤 0.4초는 조작할 수 없어 로프를 지나치므로, 두세 칸 앞에서 뛰어오르며 던진다.
        const float friendSpot = -1.1f;
        const float throwSpot = -1.3f;
        int phase = 0;
        int phaseFrame = 0;
        void Next(int value) { phase = value; phaseFrame = Frame(flow).Number; }
        int Elapsed() => Frame(flow).Number - phaseFrame;
        bots = Track(flow, (bot, slot) => default);
        Bot carrier = bots[0], friend = bots[1];
        flow.Session.InputSource = (_, slot) =>
        {
            Refresh(flow, bots);
            if (phase == 0)
            {
                // 두 사람을 로프 왼쪽 아래에 나란히 세운다.
                if (slot == 1) return Move(friend, friendSpot, false, 0, false);
                if (Mathf.Abs(friend.Position.x - friendSpot) < 0.15f && Mathf.Abs(carrier.Position.x - friendSpot + 0.95f) < 0.15f && carrier.IsGrounded) Next(1);
                return Move(carrier, friendSpot - 0.95f, false, 0, false);
            }
            if (phase == 1)
            {
                if (carrier.IsHolding) Next(2);
                return slot == 0 ? new Input { Horizontal = FP._0_10, Interact = Elapsed() % 20 < 3 } : default;
            }
            if (phase == 2)
            {
                if (Elapsed() > 180) Next(0);
                if (slot != 0) return friend.IsCarried ? default : new Input { Vertical = 1 };
                bool isAtSpot = Mathf.Abs(carrier.Position.x - throwSpot) < 0.2f;
                bool isRising = !carrier.IsGrounded;
                var input = Move(carrier, throwSpot, isRising || isAtSpot && Elapsed() > 20, 0, false);
                input.Horizontal = isRising ? FP._0_10 : input.Horizontal;
                input.Interact = isRising && carrier.Velocity.y < 1.5f && carrier.Feet > floor + 1;
                return input;
            }
            return default;
        };
        await Wait(flow, () => friend.IsGrounded && friend.Feet > 2.9f, 60, () => $"던져서 첫 로프 오르기 단계 {phase} " + Describe(bots));

        // 위에 오른 친구가 머리로 스위치를 치면 남은 사람의 계단이 나온다.
        Next(4);
        bool stepsActive() => ToggleActive(Frame(flow), "friend-step");
        flow.Session.InputSource = (_, slot) =>
        {
            Refresh(flow, bots);
            if (phase == 4)
            {
                if (stepsActive()) { Next(5); return default; }
                if (slot == 1) return Move(friend, 0.5f, Mathf.Abs(friend.Position.x - 0.5f) < 0.3f && (Elapsed() % 60) < 25, 0, false);
                return Move(carrier, -4, false, 0, false);
            }
            if (slot == 1) return Move(friend, 2.6f, false, 0, false);
            var steps = new[] { At(-0.5f, -2), At(0.5f, -1), Rope(ropeX, ropeX, 3) };
            return Climb(carrier, steps, floor, null);
        };
        await Wait(flow, () => carrier.IsGrounded && carrier.Feet > 2.9f, 60, () => "남은 사람이 계단으로 오르기 " + Describe(bots) + " 계단=" + stepsActive());
        await End(flow);
        return "둘이서 첫걸음: 혼자 불가, 던져 오르기와 스위치 계단으로 둘 다 첫 발판 도달";
    }

    private static async Task<string> PlaySwitchCorridor(QuantumGameFlow flow)
    {
        await Begin(flow, 3, 2);
        // 긴 오르막은 원본 그대로이므로 저장 지점 앞에 놓고 기록·복귀·스위치 작동만 확인한다.
        Place(flow, 0, "-18.4", "24.7");
        bool hasSaved = false, isReset = false, isReturned = false, hasToggled = false;
        bool startState = ToggleActive(Frame(flow), "OnOffManager");
        var bots = new[] { new Bot(), new Bot() };
        flow.Session.InputSource = (_, slot) =>
        {
            Refresh(flow, bots);
            if (slot != 0) return default;
            var bot = bots[0];
            if (!hasSaved) { hasSaved = HasCheckpoint(Frame(flow), 0); return default; }
            if (!isReset)
            {
                isReset = bot.IsGrounded && bot.Feet < -2.5f;
                return Move(bot, -16.5f, false, 0);
            }
            if (!isReturned)
            {
                isReturned = Vector2.Distance(bot.Position, new Vector2(-18.5f, 24.55f)) < 0.3f;
                return new Input { Reset = Frame(flow).Number % 60 < 5 };
            }
            hasToggled |= ToggleActive(Frame(flow), "OnOffManager") != startState;
            return Move(bot, -19.45f, bot.Position.x < -19.1f && Frame(flow).Number % 60 < 25, 0, false);
        };
        await Wait(flow, () => hasToggled, 60, () => $"스위치 회랑 저장={hasSaved} 추락={isReset} 복귀={isReturned} " + Describe(bots));
        await End(flow);
        return "스위치 회랑: 저장 지점 기록, 바닥에서 복귀, 첫 스위치 작동";
    }

    private static void Place(QuantumGameFlow flow, int slot, string x, string y)
    {
        var frames = flow.Session.Runner.Game.Frames;
        foreach (var frame in new[] { frames.Verified, frames.Predicted }.Distinct())
        {
            var query = frame.Filter<Transform2D, FlipFriendsPlayer>();
            while (query.Next(out var entity, out var transform, out var player))
            {
                if ((int)player.Player != slot) continue;
                transform.Position = new FPVector2(FP.FromString(x), FP.FromString(y));
                frame.Set(entity, transform);
            }
        }
    }

    private static Vector2? RuntimeGoal(QuantumGameFlow flow)
    {
        var center = Frame(flow).RuntimeConfig.GoalCenters[0];
        return new Vector2(center.X.AsFloat, center.Y.AsFloat);
    }

    // 서 있는 발판을 기준으로 다음 발판을 고르므로 함정에 맞아 떨어져도 그 자리에서 다시 오른다.
    private static Input Climb(Bot bot, Step[] steps, float floor, Vector2? goal)
    {
        if (goal is { } center && Vector2.Distance(bot.Position, center) < 0.7f) return new Input { Vertical = 1 };
        if (bot.IsGrounded)
        {
            int standing = Array.FindIndex(steps, step => Mathf.Abs(step.Top - bot.Feet) < GroundTolerance && Mathf.Abs(step.X - bot.Position.x) < 3);
            if (standing >= 0 || Mathf.Abs(bot.Feet - floor) < GroundTolerance) bot.Reached = standing;
        }
        if (bot.Reached + 1 >= steps.Length) return Move(bot, goal?.x ?? steps[^1].X, false, 0);
        var next = steps[bot.Reached + 1];
        if (next.IsRope)
        {
            var input = Move(bot, bot.IsClimbed && bot.Feet > next.Top ? next.X : next.RopeX, !bot.IsClimbed, 1, !bot.IsClimbed);
            if (bot.IsClimbed) { input.Horizontal = 0; input.Jump = false; }
            return input;
        }
        // 가까이 붙은 다음 발판으로만 뛴다. 넓은 바닥에서는 먼저 걸어간다.
        bool isNear = Mathf.Abs(next.X - bot.Position.x) < 3.3f;
        return Move(bot, next.X, isNear, 0);
    }

    private static Input Move(Bot bot, float x, bool jump, float vertical, bool run = true)
    {
        // 땅에 닿은 틱마다 점프 키를 새로 누르고, 오르는 동안에는 유지해 최고 높이를 쓴다.
        bool isJumping = jump && (bot.IsGrounded ? !bot.WasJumping : bot.Velocity.y > 0);
        bot.WasJumping = isJumping;
        return new Input { Horizontal = Steer(bot, x), Vertical = FP.FromFloat_UNSAFE(vertical), Jump = isJumping, Run = run };
    }

    private static FP Steer(Bot bot, float x)
    {
        float offset = x - bot.Position.x - bot.Velocity.x * 0.18f;
        return Mathf.Abs(offset) < 0.05f ? 0 : FP.FromFloat_UNSAFE(Mathf.Clamp(offset * 3, -1, 1));
    }

    private static Bot[] Track(QuantumGameFlow flow, Func<Bot, int, Input> decide)
    {
        var bots = Enumerable.Range(0, flow.Session.PlayerCount).Select(_ => new Bot()).ToArray();
        flow.Session.InputSource = (_, slot) =>
        {
            Refresh(flow, bots);
            return bots[slot].IsFinished ? default : decide(bots[slot], slot);
        };
        return bots;
    }

    private static void Refresh(QuantumGameFlow flow, Bot[] bots)
    {
        var query = Frame(flow).Filter<Transform2D, FlipFriendsPlayer>();
        while (query.Next(out _, out var transform, out var player))
        {
            var bot = bots[player.Player];
            bot.Position = new Vector2(transform.Position.X.AsFloat, transform.Position.Y.AsFloat);
            bot.Velocity = new Vector2(player.Velocity.X.AsFloat, player.Velocity.Y.AsFloat);
            bot.IsGrounded = player.IsGrounded;
            bot.IsClimbed = player.IsClimbed;
            bot.IsFinished = player.IsFinished;
            bot.IsCarried = player.Carrier.IsValid;
            bot.IsHolding = player.Held.IsValid;
        }
    }

    private static bool HasCheckpoint(Frame frame, int slot)
    {
        var query = frame.Filter<FlipFriendsPlayer>();
        while (query.Next(out _, out var player))
            if ((int)player.Player == slot) return player.HasCheckpoint;
        return false;
    }

    private static bool ToggleActive(Frame frame, string group)
    {
        var query = frame.Filter<FlipFriendsMotion>();
        while (query.Next(out _, out var motion))
            if (frame.RuntimeConfig.Motions[motion.ContentIndex].ToggleGroup == group) return motion.Collidable;
        throw new InvalidOperationException("전환 지형 그룹 없음: " + group);
    }

    private static Frame Frame(QuantumGameFlow flow) => flow.Session.Runner.Game.Frames.Predicted;

    private static string Describe(Bot[] bots) => string.Join(" / ", bots.Select(bot =>
        $"{bot.Position} 땅={bot.IsGrounded} 로프={bot.IsClimbed} 들림={bot.IsCarried} 들기={bot.IsHolding} 발판={bot.Reached}"));

    private static async Task Begin(QuantumGameFlow flow, int stage, int players)
    {
        while (flow.PlayerCount < players) Require(flow.AddLocalSlot(), "참가 인원 추가");
        while (flow.PlayerCount > players) Require(flow.RemoveLocalSlot(flow.PlayerCount - 1), "참가 인원 줄이기");
        flow.SelectMap(flow.OfficialMapIndex(stage));
        await flow.StartAsync(false);
        Require(flow.State == QuantumGameState.Playing, "체험판 맵 시작 " + flow.OfficialStages[stage].StageId + ": " + flow.Message);
        await Wait(flow, () => Frame(flow) != null && Frame(flow).ComponentCount<FlipFriendsPlayer>() == players, 10, () => "참가자 생성");
    }

    private static Task End(QuantumGameFlow flow) => flow.ReturnAsync("체험판 맵 검사 종료");

    private static async Task Wait(QuantumGameFlow flow, Func<bool> condition, float seconds, Func<string> describe)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + seconds;
        while (!condition())
        {
            Require(flow.State == QuantumGameState.Playing, describe() + " 중 세션 종료");
            if (Time.realtimeSinceStartupAsDouble > deadline) throw new TimeoutException(describe());
            await Task.Yield();
        }
    }

    private static void Require(bool isValid, string reason)
    {
        if (!isValid) throw new InvalidOperationException(reason);
    }
}
