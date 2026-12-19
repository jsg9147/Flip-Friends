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
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Button = UnityEngine.UI.Button;
using LogType = UnityEngine.LogType;

public static class QuantumProductChecks
{
    public static string Status { get; private set; } = "미실행";
    private static bool isRunning;

    [MenuItem("Tools/Flip Friends/Quantum/Check Product Offline And Main")]
    public static async void RunOffline()
    {
        if (isRunning) return;
        isRunning = true;
        Status = "오프라인 검사 중";
        var previousKeyboard = Keyboard.current;
        Keyboard checkKeyboard = null;
        int errorCount = 0;
        Application.LogCallback onLog = (_, _, type) => { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errorCount++; };
        Application.logMessageReceived += onLog;
        try
        {
            Require(EditorApplication.isPlaying && SceneManager.GetActiveScene().name == "Main", "Main에서 Play 필요");
            // 배치 에디터에는 OS 키보드가 없을 수 있다. Main의 장치 검증을 통과할 검사 전용 장치를 수명 범위 안에서 제공한다.
            if (Keyboard.current is not { added: true, enabled: true })
            {
                checkKeyboard = InputSystem.AddDevice<Keyboard>();
                InputSystem.EnableDevice(checkKeyboard);
                checkKeyboard.MakeCurrent();
            }
            await QuantumMovementChecks.Run();
            await QuantumInteractionChecks.Run();
            await QuantumRespawnChecks.Run();
            await QuantumDeviceChecks.Run();
            await CheckReplay(false);
            await CheckReplay(true);
            await CheckMain();
            await CheckInteractionMain();
            await CheckRespawnMain();
            await CheckDeviceMain();
            Require(errorCount == 0, "제품 오프라인 실행 중 Unity 오류/예외 없음");
            Status = "통과: 1~4인 오프라인 슬롯·1P/2P 키 재설정·키보드/패드 분리·재연결, 장치 상태/경계·새 재생20개·Main 체크포인트/구간운반대기/소환실패·성공/전원도착/재진입, 복귀 경계/관계·재생20개·Main 복귀 맵 리셋/운반/상자/추락·전원 도착/재진입, 상호작용 전이·재생12개·Main 새 맵 플레이/도착, 이동 재생8개·정적/로프 재생6/8개, 실패/취소/중복/씬 왕복·잔존·Unity 오류0";
        }
        catch (Exception error) { Status = "실패: " + error; Debug.LogException(error); }
        finally
        {
            Application.logMessageReceived -= onLog;
            if (checkKeyboard is { added: true }) InputSystem.RemoveDevice(checkKeyboard);
            if (previousKeyboard is { added: true }) previousKeyboard.MakeCurrent();
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/QuantumProductOffline.txt", Status);
            isRunning = false;
        }
        Debug.Log("[Quantum 제품] " + Status);
    }

    [MenuItem("Tools/Flip Friends/Quantum/Check Three And Four Player Replay")]
    public static async void RunMultiplayerReplay()
    {
        try
        {
            Require(EditorApplication.isPlaying, "Play 모드 필요");
            var results = new List<string>();
            foreach (int count in new[] { 3, 4 }) results.Add(await CheckMultiplayerReplay(count));
            File.WriteAllLines("Logs/QuantumMultiplayerReplay.txt", results);
            Debug.Log(string.Join("\n", results));
        }
        catch (Exception error)
        {
            File.WriteAllText("Logs/QuantumMultiplayerReplay.txt", error.ToString());
            Debug.LogException(error);
        }
    }

    private static async Task<string> CheckMultiplayerReplay(int count)
    {
        const int firstSample = 120;
        const int target = 840;
        var expected = new Dictionary<int, (ulong checksum, string events)>();
        var actual = new Dictionary<int, (ulong checksum, string events)>();
        var session = new QuantumGameSession();
        session.InputSource = (tick, slot) =>
        {
            if (tick >= 720) return new Quantum.Input { Vertical = 1 };
            if (slot >= 2) return tick < 150 ? new Quantum.Input { Horizontal = slot == 2 ? -1 : 1 } : default;
            return QuantumInteractionChecks.InputFor(session.Runner?.Game.Frames.Verified, tick, slot);
        };
        var config = new RuntimeConfig { FlipFriendsPlayerCount = count };
        QuantumGameContent.Prepare(AssetDatabase.LoadAssetAtPath<QuantumCustomMapAsset>(QuantumInteractionSetup.ManifestPath), config);
        config.Traps = new[] { new FlipFriendsTrapConfig
        {
            Id = "다인 피격 시험", Center = new FPVector2(-2, FP.FromString("0.75")),
            Radius = FP.FromString("0.15"), Direction = new FPVector2(FP.FromString("-0.2"), 0)
        } };
        config.GoalCenters = new[] { new FPVector2(0, 1) };
        config.GoalSizes = new[] { new FPVector2(17, 8) };
        bool hasCarry = false, hasStomp = false, hasDamage = false;
        int completion = 0;
        QuantumRunner replay = null;
        try
        {
            using var observer = QuantumCallback.SubscribeManual<CallbackSimulateFinished>(callback =>
            {
                var frame = callback.Frame;
                if (!frame.IsVerified || frame.Number < firstSample || frame.Number > target) return;
                var evidence = callback.Game == session.Runner?.Game ? expected : callback.Game == replay?.Game ? actual : null;
                if (evidence == null) return;
                var query = frame.Filter<FlipFriendsPlayer>();
                var states = new string[count];
                var homes = new HashSet<FPVector2>();
                while (query.Next(out _, out var player))
                {
                    homes.Add(player.HomePosition);
                    states[(int)player.Player] = $"{player.PickupCount}/{player.StompCount}/{player.DamageCount}/{player.DamageFrame}/{player.FinishedFrame}";
                    if (evidence == expected)
                    {
                        hasCarry |= player.PickupCount > 0;
                        hasStomp |= player.StompCount > 0;
                        hasDamage |= player.DamageCount > 0;
                    }
                }
                if (states.All(value => value != null))
                    Require(homes.Count == count, "부족한 시작점 주변에 서로 다른 초기 위치 배정");
                if (evidence == expected) completion = frame.FlipFriendsCompletedFrame;
                evidence[frame.Number] = (frame.Number % 30 == 0 ? frame.CalculateChecksum() : 0,
                    frame.FlipFriendsCompletedFrame + ":" + string.Join(",", states));
            });
            await session.StartLocalAsync(config);
            var original = session.Runner;
            original.IsSessionUpdateDisabled = true;
            for (int i = 0; i < target + 240 && !expected.ContainsKey(target); i++) original.Service(1f / 60);
            Require(expected.ContainsKey(target), "다인 기록 확정 프레임");
            var record = original.Game.GetRecordedReplay(includeChecksums: true);
            File.WriteAllText($"Logs/QuantumMultiplayer{count}Replay.json", JsonUtility.ToJson(record));
            var serializer = new QuantumUnityJsonSerializer();
            replay = QuantumRunner.StartGame(new SessionRunner.Arguments
            {
                RunnerId = "FF_MULTIPLAYER_REPLAY",
                RuntimeConfig = serializer.ConfigFromByteArray<RuntimeConfig>(record.RuntimeConfigData.Decode(), compressed: true),
                SessionConfig = record.DeterministicConfig, ReplayProvider = record.CreateInputProvider(),
                InitialTick = record.InitialTick, FrameData = record.InitialFrameData,
                GameMode = DeterministicGameMode.Replay, PlayerCount = count
            });
            replay.IsSessionUpdateDisabled = true;
            for (int i = 0; i < target + 240 && !actual.ContainsKey(target); i++) replay.Service(1f / 60);
            int mismatch = expected.Keys.FirstOrDefault(tick => !actual.TryGetValue(tick, out var value) || value != expected[tick]);
            Require(expected.Count == actual.Count && mismatch == 0,
                $"다인 기록·재생 일치 ({count}인 기록 {expected.Count}, 재생 {actual.Count}, 첫 불일치 {mismatch})");
            Require(hasCarry && hasStomp && hasDamage && completion > 0,
                $"다인 사건 재현 (운반 {hasCarry}, 밟기 {hasStomp}, 피격 {hasDamage}, 완료 {completion})");
            return $"{count}인: 확정 {actual.Count}프레임, 체크섬 {actual.Count(pair => pair.Value.checksum != 0)}개, 운반/밟기/피격/완료 틱 일치. 완료 {completion}";
        }
        finally
        {
            if (replay != null) await replay.ShutdownAsync();
            await session.StopAsync();
        }
    }

    private static async Task CheckReplay(bool rope)
    {
        var session = new QuantumGameSession { InputSource = rope ? QuantumRopeChecks.InputFor : QuantumCustomMapChecks.InputFor };
        QuantumRunner replay = null;
        int target = rope ? 960 : 720;
        var expected = new Dictionary<int, ulong>();
        var actual = new Dictionary<int, ulong>();
        IQuantumMovementEvidence evidence = rope ? new QuantumRopeChecks.RopeEvidence() : new QuantumCustomMapChecks.MovementEvidence();
        var config = Config(rope);
        try
        {
            using (QuantumCallback.SubscribeManual<CallbackSimulateFinished>(callback =>
            {
                if (!callback.Frame.IsVerified || callback.Frame.Number > target) return;
                if (callback.Game == session.Runner?.Game)
                {
                    evidence.Observe(callback.Frame);
                    if (callback.Frame.Number % 120 == 0) expected[callback.Frame.Number] = callback.Frame.CalculateChecksum();
                }
                if (callback.Game == replay?.Game && callback.Frame.Number % 120 == 0)
                    actual[callback.Frame.Number] = callback.Frame.CalculateChecksum();
            }))
            {
                await session.StartLocalAsync(config);
                var original = session.Runner;
                original.IsSessionUpdateDisabled = true;
                for (int i = 0; i < target + 240 && !expected.ContainsKey(target); i++) original.Service(1f / 60);
                evidence.AssertComplete();
                Require(expected.Count == target / 120, "제품 기록 체크섬 표본");
                var record = original.Game.GetRecordedReplay(includeChecksums: true);
                var serializer = new QuantumUnityJsonSerializer();
                replay = QuantumRunner.StartGame(new SessionRunner.Arguments
                {
                    RunnerId = "FF_PRODUCT_REPLAY", RuntimeConfig = serializer.ConfigFromByteArray<RuntimeConfig>(record.RuntimeConfigData.Decode(), compressed: true),
                    SessionConfig = record.DeterministicConfig, ReplayProvider = record.CreateInputProvider(),
                    InitialTick = record.InitialTick, FrameData = record.InitialFrameData,
                    GameMode = DeterministicGameMode.Replay, PlayerCount = 2
                });
                replay.IsSessionUpdateDisabled = true;
                for (int i = 0; i < target + 240 && !actual.ContainsKey(target); i++) replay.Service(1f / 60);
                Require(expected.Count == actual.Count && expected.All(pair => actual.TryGetValue(pair.Key, out var value) && pair.Value == value), "제품 확정 프레임 재생 체크섬");
                string prefix = "Logs/QuantumProduct" + (rope ? "Rope" : "Static");
                File.WriteAllText(prefix + "Replay.json", JsonUtility.ToJson(record));
                File.WriteAllText(prefix + "Checks.txt", "제품 코드 새 실행 통과: " + config.CustomMapAgreement + "\n" + string.Join("\n", expected.Select(pair => pair.Key + ": " + pair.Value)) + "\n" + evidence.Summary);
            }
        }
        finally
        {
            if (replay != null) await replay.ShutdownAsync();
            await session.StopAsync();
            Require(session.Runner == null && !session.HasInputSubscription, "재생 뒤 러너·입력 콜백 정리");
        }
    }

    private static async Task CheckMain()
    {
        var flow = QuantumGameFlow.Instance;
        var navigator = UnityEngine.Object.FindAnyObjectByType<ScreenNavigator>();
        await Click("Start Button");
        Require(navigator.CurrentScreen is OnlineEntryScreen && !navigator.IsModalOpen,
            "Main 온라인 버튼은 전용 입장 화면을 열고 코드 창은 닫혀 있음");
        await Click("Online Back Button");
        Require(navigator.CurrentScreen.ScreenId == "main-menu", "온라인 기본 진입의 뒤로는 Main 복귀");
        const string inviteFailure = "초대받은 방에 들어갈 수 없어요.";
        flow.ShowLobbyNotice(inviteFailure);
        Require(navigator.CurrentScreen is OnlineEntryScreen &&
            UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>().Any(label => label.text == GameLanguage.Source(inviteFailure)),
            "초대 참가 실패는 온라인 입장을 열고 실패 사유 표시");
        await Click("Online Back Button");
        Require(navigator.CurrentScreen is MainMenuScreen, "초대 실패 안내에서 뒤로 한 번으로 Main 복귀");
        await Click("Offline Button");
        RequireOfflineSetup();
        if (!flow.OfficialStages.Any(QuantumGameFlow.IsPlayerStage))
        {
            var buttons = UnityEngine.Object.FindObjectsByType<Button>();
            Require(flow.SelectedContent == null && !buttons.Any(button => button.name == "Official Map Button") &&
                !buttons.Single(button => button.name == "Start Offline Button").interactable &&
                UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>().Any(label => label.name == "StartReasonLabel" && label.text.Contains(GameLanguage.Source("플레이할 맵을 선택하세요."))),
                "시험 공식 맵만 등록되어 있으면 공식 맵 버튼과 초기 선택 없이 시작 차단 및 1줄 사유 표시");
        }
        // 명시적 로컬 슬롯 추가·장치 전환·제거 검증
        if (flow.PlayerCount == 1) await Click("Slot 2 Add Button");
        int initialCount = flow.PlayerCount;
        await Click($"Slot {initialCount + 1} Add Button");
        Require(flow.PlayerCount == initialCount + 1, "오프라인 준비 슬롯 명시 추가");
        await Click("Slot 4 Add Button");
        Require(flow.PlayerCount == 4 && !flow.CanAddLocalSlot, "오프라인 인원 최대 네 명");
        await Click("Slot 4 Remove Button");
        var prevDevice = flow.LocalSlots[0];
        await Click("Slot 1 Device Button");
        Require(flow.LocalSlots[0] != prevDevice, "오프라인 준비 슬롯 장치 변경");
        await Click($"Slot {flow.PlayerCount} Remove Button");
        Require(flow.PlayerCount == initialCount, "오프라인 준비 슬롯 명시 제거");
        while (flow.LocalSlots[0] != LocalInputDeviceKind.Keyboard1) flow.CycleLocalSlotDevice(0);
        if (flow.PlayerCount > 1)
            while (flow.LocalSlots[1] != LocalInputDeviceKind.Keyboard2) flow.CycleLocalSlotDevice(1);
        await Click("Slot 2 Remove Button");
        Require(flow.PlayerCount == 1 && !flow.CanRemoveLocalSlot, "오프라인 인원 최소 한 명");
        await Click("Slot 2 Add Button");
        await CheckExplicitLocalInput(flow);

        flow.SelectMap(0);
        var valid = flow.SupportedMaps[0];
        var invalid = UnityEngine.Object.Instantiate(valid);
        var data = JsonUtility.FromJson<MapData>(AssetDatabase.LoadAssetAtPath<TextAsset>(QuantumCustomMapSetup.SourcePath).text);
        // 대포는 이제 지원하므로 지원하지 않는 각도로 놓아 변환을 실패시킨다.
        data.objects[3].prefabID = "obstacle.cannon";
        data.objects[3].rotation = 45;
        var badSource = new TextAsset(JsonUtility.ToJson(data));
        try
        {
            var serialized = new SerializedObject(invalid);
            serialized.FindProperty("source").objectReferenceValue = badSource;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            flow.SupportedMaps[0] = invalid;
            await Click("Start Offline Button");
            await Wait(() => flow.State == QuantumGameState.Failed, "미지원 콘텐츠 시작 전 거부");
            Require(flow.Message.Contains("위치=") && flow.Session == null, "미지원 위치·원인 UI 표시 및 부분 시작 없음");
        }
        finally
        {
            flow.SupportedMaps[0] = valid;
            UnityEngine.Object.Destroy(invalid);
            UnityEngine.Object.Destroy(badSource);
        }
        await Click("Back Button");
        await Click("Start Button");
        await Click("Open Join Code Button");
        TMPro.TMP_InputField codeField = null;
        await Wait(() => (codeField = UnityEngine.Object.FindObjectsByType<TMPro.TMP_InputField>()
            .SingleOrDefault(field => field.name == "Join Code Field")) != null && codeField.IsInteractable(), "방 코드 입력란 표시");
        Require(navigator.IsModalOpen && !navigator.CurrentScreen.GetComponent<CanvasGroup>().interactable,
            "코드 창이 배경 조작을 차단함");
        codeField.text = "1234";
        await Click("Join Code Submit Button");
        Require(navigator.IsModalOpen && codeField.text == "1234" && flow.Message.Contains("DEV-ASIA-") && flow.Session == null,
            "잘못된 개발 코드 안내 및 코드 창과 입력 유지");
        await Click("Join Code Cancel Button");
        Require(!navigator.IsModalOpen && navigator.CurrentScreen is OnlineEntryScreen, "코드 창만 취소");
        await Click("Open Join Code Button");
        Require(codeField.text == "1234", "다시 열어도 방 코드 유지");
        await Click("Join Code Cancel Button");
        await Click("Online Back Button");
        await Click("Offline Button");
        flow.SelectMap(1);
        await Click("Start Offline Button");
        var duplicate = flow.StartAsync(false);
        await Wait(() => flow.State == QuantumGameState.Playing, "오프라인 재시도");
        Require(flow.SelectedMap == 1 && UnityEngine.Object.FindObjectsByType<QuantumGameView>().Length == 1, "로프 선택·표시 단일 생성");
        var first = flow.Session;
        var originalRunner = first.Runner;
        await flow.StartAsync(false);
        Require(first == flow.Session && originalRunner == flow.Session.Runner, "중복 시작 거부");
        first.InputSource = (frame, slot) => FinishInput(first, slot, false);
        await Click("Result Retry Button", 15000);
        await Wait(() => flow.State == QuantumGameState.Playing && flow.Session != first, "완료 뒤 같은 맵 재시작");
        Require(flow.SelectedMap == 1 && !first.HasInputSubscription && first.Runner == null, "같은 맵 재시작과 이전 세션 정리");
        var retry = flow.Session;
        retry.InputSource = (frame, slot) => FinishInput(retry, slot, false);
        await Click("Result Menu Button", 15000);
        await Wait(() => SceneManager.GetActiveScene().name == "Main" && flow.State == QuantumGameState.Ready, "완료 메뉴 선택");
        Require(flow.Message.Contains("전원 도착") && !retry.HasInputSubscription && retry.Runner == null, "정상 종료 콜백 해제");
        await AssertNoResidue();
        RequireOfflineSetup();
        flow.SelectMap(0);
        await Click("Start Offline Button");
        await Wait(() => flow.State == QuantumGameState.Playing, "종료 후 재진입");
        await LeavePlay();
        await Wait(() => flow.State == QuantumGameState.Ready && SceneManager.GetActiveScene().name == "Main", "메뉴 종료");
        await AssertNoResidue();
        RequireOfflineSetup();
        await Click("Back Button");
        Require(UnityEngine.Object.FindAnyObjectByType<ScreenNavigator>().CurrentScreen is MainMenuScreen,
            "복귀한 오프라인 준비에서 뒤로 한 번으로 Main 메뉴 이동");
        await Click("Offline Button");
        await Click("Start Offline Button");
        await flow.ReturnAsync("검사 취소");
        Require(flow.State == QuantumGameState.Ready, "시작 중 취소");
        await AssertNoResidue();
        await CheckStageAdvance(flow);
        await flow.StartAsync(false);
        await Wait(() => flow.State == QuantumGameState.Playing, "취소 후 재시도");
        await SceneManager.LoadSceneAsync("Main");
        await Wait(() => flow.State == QuantumGameState.Ready, "외부 씬 왕복 정리");
        await AssertNoResidue();
    }

    private static async Task CheckStageAdvance(QuantumGameFlow flow)
    {
        var ordered = flow.OfficialStages.Where(QuantumGameFlow.IsPlayerStage)
            .OrderBy(stage => stage.MinimumPlayers > 1).ThenBy(stage => StageSequence.StageNumber(stage.StageId)).ToArray();
        int IndexOf(QuantumOfficialStageAsset stage) => flow.OfficialMapIndex(flow.OfficialStages.ToList().IndexOf(stage));
        int lastSolo = Array.FindLastIndex(ordered, stage => stage.MinimumPlayers == 1);
        // 같은 탭, 1인맵에서 2인맵으로 넘어가는 경계, 마지막 맵을 각각 확인한다.
        foreach (int start in new[] { 0, lastSolo, ordered.Length - 1 })
        {
            flow.SelectMap(IndexOf(ordered[start]));
            await flow.StartAsync(false);
            await Wait(() => flow.State == QuantumGameState.Playing, "연속 플레이 시작 " + ordered[start].StageId);
            var previous = flow.Session;
            if (start == ordered.Length - 1)
            {
                Require(flow.NextStage == null, "마지막 맵에는 다음 맵 없음");
                await flow.AdvanceStageAsync();
                Require(flow.Session == previous, "마지막 맵에서 이동 거부");
            }
            else
            {
                await flow.AdvanceStageAsync();
                Require(flow.State == QuantumGameState.Playing && flow.RunningOfficialStage == ordered[start + 1] &&
                    flow.SelectedMap == IndexOf(ordered[start + 1]), "다음 맵 시작 " + ordered[start + 1].StageId);
                Require(previous.Runner == null && !previous.HasInputSubscription && flow.Session.PlayerCount == previous.PlayerCount &&
                    UnityEngine.Object.FindObjectsByType<QuantumGameView>().Length == 1, "이전 맵 정리와 인원 유지");
            }
            await flow.ReturnAsync("연속 플레이 검사 종료");
            await AssertNoResidue();
        }
        flow.SelectMap(0);
        await flow.StartAsync(false);
        await Wait(() => flow.State == QuantumGameState.Playing, "시험 맵 시작");
        Require(flow.NextStage == null, "시험 맵에는 다음 맵 없음");
        await flow.ReturnAsync("연속 플레이 검사 종료");
        await AssertNoResidue();
    }

    private static async Task CheckExplicitLocalInput(QuantumGameFlow flow)
    {
        using var scope = QuantumInputCheckHelper.Begin();
        var keyboard = scope.Keyboard;
        var firstPad = InputSystem.AddDevice<Gamepad>();
        var secondPad = InputSystem.AddDevice<Gamepad>();
        var bindings = UnityEngine.Object.Instantiate(InputSystem.actions);
        try
        {
            bindings.RemoveAllBindingOverrides();
            var jump = bindings.FindAction("Player/Jump", true);
            int keyboardBinding = jump.bindings.ToList().FindIndex(binding =>
                binding.path.StartsWith("<Keyboard>", StringComparison.OrdinalIgnoreCase));
            Require(keyboardBinding >= 0, "기존 키보드 점프 바인딩");
            jump.ApplyBindingOverride(keyboardBinding, "<Keyboard>/x");
            int gamepadBinding = jump.bindings.ToList().FindIndex(binding =>
                binding.path.StartsWith("<Gamepad>", StringComparison.OrdinalIgnoreCase));
            Require(gamepadBinding >= 0, "기존 게임패드 점프 바인딩");
            jump.ApplyBindingOverride(gamepadBinding, "<Gamepad>/buttonWest");
            PlayerPrefs.SetString(QuantumInputCheckHelper.PrimaryBindingsKey, bindings.SaveBindingOverridesAsJson());

            // 1인 키보드 모드에서는 bindings의 재설정 키보드 점프가 반영된다.
            using (var soloInput = new QuantumPlayerInput(new[] { LocalInputDeviceKind.Keyboard1 }))
            {
                Require(string.Equals(soloInput.GetPlayHints(0).Jump, "X", StringComparison.OrdinalIgnoreCase),
                    "1인 키보드 안내에 재설정된 점프 키 표시");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.X));
                await QuantumInputCheckHelper.AfterGameInputUpdate(() =>
                    Require(soloInput.ReadSlot(0).Jump, "1인 키보드 재설정 점프 입력"));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                await QuantumInputCheckHelper.AfterGameInputUpdate(() =>
                    Require(!soloInput.ReadSlot(0).Jump, "1인 키보드 재설정 점프 해제"));
            }

            // 2인 공유 키보드 모드에서는 Keyboard1이 Player1SharedKeyboardBindings를 사용한다.
            Player1SharedKeyboardBindings.SetPath(Player2KeyboardAction.Jump, "<Keyboard>/x");
            var slots = new[] { LocalInputDeviceKind.Keyboard2, LocalInputDeviceKind.Gamepad2,
                LocalInputDeviceKind.Keyboard1, LocalInputDeviceKind.Gamepad1 };
            using var input = new QuantumPlayerInput(slots, false, new[] { firstPad, secondPad });
            Require(input.GetPlayHints(0).Jump == "RCtrl" &&
                string.Equals(input.GetPlayHints(2).Jump, "X", StringComparison.OrdinalIgnoreCase) &&
                input.GetPlayHints(1).Jump == "<sprite name=\"x\">",
                "플레이 안내에서도 슬롯별 키와 재설정된 점프 키·패드 아이콘 표시");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(
                Key.X,
                scope.KeyForPath(Player2KeyboardBindings.GetDefaultPath(Player2KeyboardAction.Jump)),
                scope.KeyForPath(Player2KeyboardBindings.GetDefaultPath(Player2KeyboardAction.MoveLeft))));
            InputSystem.QueueStateEvent(firstPad, new GamepadState { leftStick = Vector2.left });
            InputSystem.QueueStateEvent(secondPad, new GamepadState { leftStick = Vector2.right });
            await QuantumInputCheckHelper.AfterGameInputUpdate(() =>
            {
                Require(input.ReadSlot(0).Jump && input.ReadSlot(0).Horizontal < FP._0, "임의 슬롯의 기본 2P 점프·이동");
                Require(input.ReadSlot(2).Jump && input.ReadSlot(2).Horizontal == FP._0, "재설정한 공유 1P 점프와 2P 이동의 분리");
                Require(input.ReadSlot(1).Horizontal > FP._0 && input.ReadSlot(3).Horizontal < FP._0,
                    "배정한 실제 패드가 각 슬롯에 입력");
            });

            Player2KeyboardBindings.SetPath(Player2KeyboardAction.Jump, "<Keyboard>/rightAlt");
            Player2KeyboardBindings.SetPath(Player2KeyboardAction.MoveLeft, "<Keyboard>/j");
            Player2KeyboardBindings.Reload();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightAlt, Key.J));
            await QuantumInputCheckHelper.AfterGameInputUpdate(() =>
            {
                Require(input.ReadSlot(0).Jump && input.ReadSlot(0).Horizontal < FP._0,
                    "2P 재설정 키 저장·복원 후 점프·이동");
                Require(!input.ReadSlot(2).Jump && input.ReadSlot(2).Horizontal == FP._0,
                    "재설정된 2P 키로 1P 입력이 발생하지 않음");
            });
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(
                scope.KeyForPath(Player2KeyboardBindings.GetDefaultPath(Player2KeyboardAction.Jump)),
                scope.KeyForPath(Player2KeyboardBindings.GetDefaultPath(Player2KeyboardAction.MoveLeft))));
            await QuantumInputCheckHelper.AfterGameInputUpdate(() => Require(!input.ReadSlot(0).Jump && input.ReadSlot(0).Horizontal == FP._0,
                "2P 재설정 뒤 이전 기본 키로 입력하지 않음"));

            var registered = Enumerable.Range(0, QuantumGameContent.MaxPlayers)
                .Select(i => LocalInputDeviceKind.Gamepad1 + i)
                .Where(kind => flow.GetLocalGamepad(kind) == firstPad || flow.GetLocalGamepad(kind) == secondPad)
                .ToArray();
            InputSystem.RemoveDevice(firstPad);
            await QuantumInputCheckHelper.AfterGameInputUpdate(() => Require(input.ReadSlot(3).Horizontal == FP._0 && input.ReadSlot(1).Horizontal > FP._0,
                "패드 분리 시 해당 슬롯만 중립 및 다른 슬롯 유지"));
            if (registered.Length == 2)
                Require(registered.All(kind => flow.GetLocalGamepad(kind) == firstPad || flow.GetLocalGamepad(kind) == secondPad) &&
                    flow.GetLocalGamepad(registered[0]) != flow.GetLocalGamepad(registered[1]), "준비 화면도 패드 번호를 유지");

            InputSystem.AddDevice(firstPad);
            InputSystem.QueueStateEvent(firstPad, new GamepadState { leftStick = Vector2.left });
            await QuantumInputCheckHelper.AfterGameInputUpdate(() => Require(input.ReadSlot(3).Horizontal < FP._0 && input.ReadSlot(1).Horizontal > FP._0,
                "동일한 패드가 연결되면 원래 슬롯에서 입력 재개"));

            InputSystem.RemoveDevice(keyboard);
            await QuantumInputCheckHelper.AfterGameInputUpdate(() => Require(!input.ReadSlot(0).Jump && input.ReadSlot(0).Horizontal == FP._0,
                "키보드 분리 시 2P 중립 입력"));
            InputSystem.AddDevice(keyboard);
            InputSystem.EnableDevice(keyboard);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightAlt, Key.J));
            await QuantumInputCheckHelper.AfterGameInputUpdate(() => Require(input.ReadSlot(0).Jump && input.ReadSlot(0).Horizontal < FP._0,
                "키보드 재연결 뒤 재설정된 2P 입력 재개"));
        }
        finally
        {
            UnityEngine.Object.Destroy(bindings);
            if (firstPad.added) InputSystem.RemoveDevice(firstPad);
            if (secondPad.added) InputSystem.RemoveDevice(secondPad);
        }
    }

    private static async Task CheckInteractionMain()
    {
        var flow = QuantumGameFlow.Instance;
        RequireOfflineSetup();
        flow.SelectMap(2);
        await Click("Start Offline Button");
        await Wait(() => flow.State == QuantumGameState.Playing, "상호작용 맵 Main 진입");
        Require(flow.SelectedMap == 2 && flow.Content.MovableBoxes.Count == 1, "상자 맵 선택");
        var session = flow.Session;
        var evidence = new QuantumInteractionChecks.Evidence();
        session.InputSource = (tick, slot) => QuantumInteractionChecks.InputFor(session.Runner?.Game.Frames.Verified, tick, slot);
        using (QuantumCallback.SubscribeManual<CallbackSimulateFinished>(callback =>
        {
            if (callback.Game == session.Runner?.Game && callback.Frame.IsVerified) evidence.Observe(callback.Frame);
        }))
        {
            await Wait(() => session.Runner.Game.Frames.Verified.Number >= 1440, "Main 실제 상호작용 입력", 30000);
            evidence.AssertComplete();
            session.InputSource = (tick, slot) => FinishInput(session, slot, false);
            await Click("Result Menu Button", 20000);
            await Wait(() => flow.State == QuantumGameState.Ready && SceneManager.GetActiveScene().name == "Main", "상자 맵 완료 메뉴");
        }
        await AssertNoResidue();
        flow.SelectMap(2); await Click("Start Offline Button");
        await Wait(() => flow.State == QuantumGameState.Playing, "상호작용 맵 재진입");
        await LeavePlay();
        await Wait(() => flow.State == QuantumGameState.Ready, "상호작용 재진입 종료");
        await AssertNoResidue();
    }

    private static async Task CheckRespawnMain()
    {
        var flow = QuantumGameFlow.Instance;
        flow.SelectMap(3); await Click("Start Offline Button");
        await Wait(() => flow.State == QuantumGameState.Playing, "복귀 맵 Main 진입");
        Require(flow.SelectedMap == 3 && flow.Content.Version == 4, "새 복귀 콘텐츠 선택");
        var session = flow.Session;
        var evidence = new QuantumRespawnChecks.Evidence();
        session.InputSource = (tick, slot) => QuantumRespawnChecks.InputFor(session.Runner?.Game.Frames.Verified, tick, slot);
        using (QuantumCallback.SubscribeManual<CallbackSimulateFinished>(callback =>
        {
            if (callback.Game == session.Runner?.Game && callback.Frame.IsVerified) evidence.Observe(callback.Frame);
        }))
        {
            await Wait(() => session.Runner.Game.Frames.Verified.Number >= 2400, "Main 리셋/운반/상자/추락 실제 입력", 55000);
            File.WriteAllText("Logs/QuantumRespawnMainTrace.txt", string.Join("\n", evidence.Trace));
            evidence.AssertComplete();
            session.InputSource = (tick, slot) => QuantumInteractionChecks.FinishInput(session, slot);
            await Click("Result Menu Button", 25000);
            await Wait(() => flow.State == QuantumGameState.Ready && SceneManager.GetActiveScene().name == "Main", "복귀 맵 완료 메뉴");
        }
        await AssertNoResidue();
        flow.SelectMap(3); await Click("Start Offline Button");
        await Wait(() => flow.State == QuantumGameState.Playing, "복귀 맵 재진입");
        await LeavePlay(); await Wait(() => flow.State == QuantumGameState.Ready, "복귀 맵 메뉴 종료");
        await AssertNoResidue();
    }

    private static async Task CheckDeviceMain()
    {
        var flow = QuantumGameFlow.Instance;
        flow.SelectMap(4); await Click("Start Offline Button");
        await Wait(() => flow.State == QuantumGameState.Playing, "장치 맵 Main 진입");
        Require(flow.SelectedMap == 4 && flow.Content.Version == 5, "새 장치 콘텐츠 선택");
        var session = flow.Session;
        var evidence = new QuantumDeviceChecks.Evidence();
        session.InputSource = (tick, slot) => QuantumDeviceChecks.InputFor(session.Runner?.Game.Frames.Verified, tick, slot);
        using (QuantumCallback.SubscribeManual<CallbackSimulateFinished>(callback =>
        {
            if (callback.Game == session.Runner?.Game && callback.Frame.IsVerified) evidence.Observe(callback.Frame);
        }))
        {
            await Wait(() => session.Runner.Game.Frames.Verified.Number >= 2400, "Main 체크포인트/구간/운반대기/막힌소환/성공 실제 입력", 55000);
            File.WriteAllText("Logs/QuantumDeviceMainTrace.txt", string.Join("\n", evidence.Trace));
            evidence.AssertComplete();
            session.InputSource = (tick, slot) => QuantumDeviceChecks.FinishInput(session, slot);
            await Click("Result Menu Button", 25000);
            await Wait(() => flow.State == QuantumGameState.Ready && SceneManager.GetActiveScene().name == "Main", "장치 맵 완료 메뉴");
        }
        await AssertNoResidue();
        flow.SelectMap(4); await Click("Start Offline Button");
        await Wait(() => flow.State == QuantumGameState.Playing, "장치 맵 재진입");
        await LeavePlay(); await Wait(() => flow.State == QuantumGameState.Ready, "장치 맵 메뉴 종료");
        await AssertNoResidue();
        await Click("Back Button");
    }

    private static void RequireOfflineSetup()
    {
        var buttons = UnityEngine.Object.FindObjectsByType<Button>();
        Require(UnityEngine.Object.FindAnyObjectByType<ScreenNavigator>().CurrentScreen is OfflineSetupScreen &&
            buttons.Any(button => button.name == "Start Offline Button") &&
            buttons.Any(button => button.name == "Map Selection Button") &&
            buttons.Any(button => button.name == "Back Button"),
            "오프라인 준비 화면과 맵 선택·시작·뒤로 버튼 표시");
        Require(!buttons.Any(button => button.name is "온라인 시작" or "코드로 참가" or "Copy Room Code Button"),
            "오프라인 준비에 중복 온라인 버튼이 없음");
        Require(!buttons.Any(button => button.name is "정적 맵 선택" or "로프 맵 선택" or "상호작용 맵 선택"
            or "복귀 맵 선택" or "장치 맵 선택" or "Tilemap 사용례 선택" or "공식 스테이지 선택"),
            "사용례와 시험 맵 버튼이 플레이어 화면에 노출되지 않음");
    }

    private static async Task AssertNoResidue()
    {
        await Task.Delay(150);
        Require(!QuantumRunner.ActiveRunners.Any(), "잔존 Quantum 러너 없음");
        Require(QuantumGameSession.ActiveInputSubscriptions == 0, "잔존 제품 입력 콜백 없음");
        Require(!UnityEngine.Object.FindObjectsByType<QuantumGameView>().Any(), "잔존 표시 객체 없음");
        Require(QuantumGameFlow.Instance.Session == null, "잔존 세션 없음");
        var menuEvent = typeof(InputManager).GetField("OnMenuEvent", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(InputManager.instance) as Action;
        Require(menuEvent == null || menuEvent.GetInvocationList().All(callback => callback.Target is not QuantumGameView), "잔존 메뉴 콜백 없음");
    }

    [MenuItem("Tools/Flip Friends/Quantum/Check Product Development Two Clients")]
    public static async void RunCloud()
    {
        if (isRunning) return;
        isRunning = true;
        Status = "제품 Photon 연결 중";
        int errorCount = 0;
        Application.LogCallback onLog = (_, _, type) => { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errorCount++; };
        Application.logMessageReceived += onLog;
        var sessions = new[] { new QuantumGameSession(), new QuantumGameSession() };
        var clients = new Photon.Realtime.RealtimeClient[2];
        var checks = new[] { new Dictionary<int, ulong>(), new Dictionary<int, ulong>() };
        var evidence = new[] { new QuantumRopeChecks.RopeEvidence(), new QuantumRopeChecks.RopeEvidence() };
        var movementEvidence = new[] { new QuantumMovementChecks.Evidence(), new QuantumMovementChecks.Evidence() };
        Task[] starts = null;
        bool isFinishing = false;
        try
        {
            Require(EditorApplication.isPlaying && QuantumGameFlow.Instance.Session == null, "Main 유휴 상태 필요");
            await CheckConnectionFailures();
            for (int i = 0; i < 2; i++)
            {
                var session = sessions[i];
                session.InputSource = (frame, slot) =>
                {
                    var players = session.Runner?.Game.GetLocalPlayers();
                    if (players == null || players.Count <= slot) return default;
                    return isFinishing ? FinishInput(session, slot, true) : frame <= 960
                        ? QuantumRopeChecks.InputFor(frame, (int)players[slot]) : QuantumMovementChecks.InputFor(frame - 720, (int)players[slot]);
                };
            }
            using (QuantumCallback.SubscribeManual<CallbackSimulateFinished>(callback =>
            {
                if (!callback.Frame.IsVerified) return;
                for (int i = 0; i < 2; i++)
                    if (callback.Game == sessions[i].Runner?.Game && callback.Frame.Number <= 1920)
                    {
                        if (callback.Frame.Number <= 960) evidence[i].Observe(callback.Frame);
                        else movementEvidence[i].Observe(callback.Frame);
                        if (callback.Frame.Number % 120 == 0) checks[i][callback.Frame.Number] = callback.Frame.CalculateChecksum();
                    }
            }))
            {
                string room = "ff-product-check-" + Guid.NewGuid().ToString("N");
                starts = new Task[2];
                starts[0] = sessions[0].StartDevelopmentAsync(Config(true), room, false);
                await Wait(() => sessions[0].Client?.InRoom == true || starts[0].IsFaulted, "개발 방 생성");
                if (starts[0].IsFaulted) await starts[0];
                starts[1] = sessions[1].StartDevelopmentAsync(Config(true), room, true);
                await Task.WhenAll(starts);
                clients[0] = sessions[0].Client; clients[1] = sessions[1].Client;
                await Wait(() => checks.All(values => values.ContainsKey(1920)), "Photon 확정 프레임", 45000);
                foreach (var item in evidence) item.AssertComplete();
                foreach (var item in movementEvidence) item.AssertComplete();
                var samples = checks[0].Where(pair => pair.Key >= 240).ToArray();
                Require(samples.Length == 15 && samples.All(pair => checks[1].TryGetValue(pair.Key, out var other) && other == pair.Value), "제품 Photon 동일 확정 체크섬 15개");
                isFinishing = true;
                await Wait(() => sessions.All(session => session.Runner.Game.Frames.Verified.FlipFriendsCompletedFrame > 0), "Photon 도착 완료", 15000);
                Require(sessions[0].Runner.Game.Frames.Verified.FlipFriendsCompletedFrame == sessions[1].Runner.Game.Frames.Verified.FlipFriendsCompletedFrame, "두 연결 완료 프레임 일치");
                Require(errorCount == 0, "제품 Photon 실행 중 Unity 오류/예외 없음");
                Status = $"통과: 연결 대기 중 취소·콘텐츠 불일치 거부 후 새 QuantumGameSession 두 연결·맵 합의·로프/새 이동 상태 전이·확정 체크섬 15개·도착 완료 프레임={sessions[0].Runner.Game.Frames.Verified.FlipFriendsCompletedFrame}\n지역={clients[0].CurrentRegion}, RTT={clients[0].RealtimePeer.Stats.RoundtripTime}/{clients[1].RealtimePeer.Stats.RoundtripTime}ms, 같은 PC, 지연/손실 주입 없음, Unity={Application.unityVersion}\n" +
                    string.Join("\n", samples.Select(pair => pair.Key + ": " + pair.Value)) + "\n" + evidence[0].Summary + "\n" + evidence[1].Summary + "\n" + movementEvidence[0].Summary + "\n" + movementEvidence[1].Summary;
            }
            foreach (var session in sessions) await session.StopAsync();
            File.WriteAllText("Logs/QuantumProductCloudMovement.txt", Status);
            Status += "\n" + await QuantumInteractionChecks.RunCloud();
            Status += "\n" + await QuantumRespawnChecks.RunCloud();
            Status += "\n" + await QuantumDeviceChecks.RunCloud();
        }
        catch (Exception error) { Status = "실패: " + error; Debug.LogException(error); }
        finally
        {
            foreach (var session in sessions) await session.StopAsync();
            Application.logMessageReceived -= onLog;
            if (errorCount > 0) Status = "실패: 제품 Photon 실행/정리 중 Unity 오류/예외 " + errorCount + "건\n" + Status;
            bool isClean = sessions.All(session => session.Runner == null && session.Client == null && !session.HasInputSubscription) && clients.All(client => client == null || !client.IsConnected);
            Status += "\n종료 후 러너·Photon 연결·입력 콜백 정리=" + isClean;
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/QuantumProductCloud.txt", Status);
            isRunning = false;
        }
        Debug.Log("[Quantum 제품] " + Status);
    }

    private static async Task CheckConnectionFailures()
    {
        var canceled = new QuantumGameSession();
        var start = canceled.StartDevelopmentAsync(Config(true), "ff-cancel-" + Guid.NewGuid().ToString("N"), false);
        await Wait(() => canceled.Client?.InRoom == true || start.IsCompleted, "연결 취소 준비");
        var client = canceled.Client;
        await canceled.StopAsync();
        Require(start.IsCompleted && canceled.Runner == null && !canceled.HasInputSubscription && !client.IsConnected, "Photon 참가자 대기 중 취소 정리");
        var mismatch = new[] { new QuantumGameSession(), new QuantumGameSession() };
        Task[] starts = null;
        try
        {
            string room = "ff-mismatch-" + Guid.NewGuid().ToString("N");
            starts = new Task[2];
            starts[0] = mismatch[0].StartDevelopmentAsync(Config(false), room, false);
            await Wait(() => mismatch[0].Client?.InRoom == true || starts[0].IsCompleted, "불일치 검사 방 생성");
            starts[1] = mismatch[1].StartDevelopmentAsync(Config(true), room, true);
            try { await Task.WhenAll(starts); }
            catch (InvalidOperationException error) { Debug.LogWarning("[Quantum 제품] 예상된 콘텐츠 거부: " + error.Message); }
            Require(starts.All(task => task.IsFaulted || task.IsCanceled) && mismatch.All(session => session.Runner == null), "전원 콘텐츠 합의 전 러너 시작 금지");
        }
        finally { foreach (var session in mismatch) await session.StopAsync(); }
        await AssertNoResidue();
    }

    private static Quantum.Input FinishInput(QuantumGameSession session, int slot, bool online)
    {
        var frame = session.Runner?.Game.Frames.Verified;
        if (frame == null) return default;
        var locals = session.Runner.Game.GetLocalPlayers();
        if (locals.Count <= slot) return default;
        var playerRef = locals[slot];
        var query = frame.Filter<Transform2D, FlipFriendsPlayer>();
        while (query.Next(out var entity, out var transform, out var player))
            if (player.Player == playerRef)
            {
                var distance = frame.RuntimeConfig.GoalCenters[0].X - transform.Position.X;
                bool hasBoxAhead = false;
                var boxes = frame.Filter<Transform2D, FlipFriendsBox>();
                while (boxes.Next(out _, out var boxTransform, out var box))
                    hasBoxAhead |= !box.Carrier.IsValid && FPMath.Abs(boxTransform.Position.X - transform.Position.X) < FP.FromString("1.4");
                return new Quantum.Input { Horizontal = FPMath.Clamp(distance * 2 - player.Velocity.X, -FP._1, FP._1),
                    Jump = hasBoxAhead && frame.Number % 90 < 40,
                    Vertical = FPMath.Abs(distance) < FP.FromString("0.3") ? 1 : 0 };
            }
        return default;
    }

    private static RuntimeConfig Config(bool rope, int playerCount = 2)
    {
        var config = new RuntimeConfig { FlipFriendsPlayerCount = playerCount };
        QuantumGameContent.Prepare(AssetDatabase.LoadAssetAtPath<QuantumCustomMapAsset>(rope ? QuantumRopeTestSetup.ManifestPath : QuantumCustomMapSetup.ManifestPath), config);
        return config;
    }

    // 준비 화면은 화면 전환 중 CanvasGroup으로 입력을 막고 그동안의 클릭을 버린다. 실제로 누를 수 있을 때까지 기다린다.
    internal static async Task LeavePlay()
    {
        await Click("Exit Play Button");
        var session = QuantumGameFlow.Instance.Session;
        Require(!session.IsInputEnabled && (session.Client != null || session.Runner.IsSessionUpdateDisabled),
            "메뉴 입력 차단 및 로컬 정지");
        if (session.Client == null)
        {
            int before = session.Runner.Game.Frames.Verified.Number;
            await Task.Delay(350);
            Require(session.Runner.Game.Frames.Verified.Number == before, "메뉴에서 확정 틱 정지");
            await Click("Resume Button");
            await Wait(() => session.Runner.Game.Frames.Verified.Number > before, "메뉴 닫기 후 재개");
            Require(session.Runner.Game.Frames.Verified.Number - before < 20, "일시정지 시간 제외");
            await Click("Exit Play Button");
        }
        await Click("Leave Stage Button");
        await Click("Cancel Stage Action Button");
        Require(session == QuantumGameFlow.Instance.Session, "나가기 취소 후 세션 유지");
        await Click("Leave Stage Button");
        await Click("Confirm Leave Button");
    }

    internal static async Task Click(string name, int timeout = 5000)
    {
        Button button = null;
        await Wait(() => (button = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude)
            .SingleOrDefault(x => x.name == name)) != null && button.IsInteractable(), "버튼 활성: " + name, timeout);
        button.onClick.Invoke();
    }

    internal static async Task ClickMapRow(string label)
    {
        PixelButton row = null;
        await Wait(() => (row = UnityEngine.Object.FindObjectsByType<PixelButton>()
            .SingleOrDefault(button => button.name == "Map Row" && button.Text == label)) != null &&
            row.Button.IsInteractable(), "맵 항목 활성: " + label);
        row.Button.onClick.Invoke();
    }

    [MenuItem("Tools/Flip Friends/Quantum/Check Saved Map Sharing")]
    public static async void RunSavedMapSharing()
    {
        if (isRunning) return;
        isRunning = true;
        string directory = Path.Combine(Path.GetTempPath(), "ff-saved-map-" + Guid.NewGuid().ToString("N"));
        var saveDirectory = typeof(MapDataRepository).GetProperty("SaveDirectoryOverride",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        var previousDirectory = saveDirectory.GetValue(null);
        var flow = QuantumGameFlow.Instance;
        var evidence = new List<string>();
        try
        {
            Require(EditorApplication.isPlaying && flow != null && !flow.IsBusy && SceneManager.GetActiveScene().name == "Main", "Main 유휴 상태 필요");
            Directory.CreateDirectory(directory);
            saveDirectory.SetValue(null, directory);
            var palette = AssetDatabase.LoadAssetAtPath<MapEditorPalette>(QuantumMapConverter.PaletteAssetPath);
            var data = MapDataRepository.FromJson(Resources.Load<TextAsset>("FlipFriendsCustomMap").text);
            data.mapId = Guid.NewGuid().ToString("N");
            data.mapName = "친구 맵 검사";
            for (int index = 0; index < 240; index++)
                data.objects.Add(new PlacedObjectData("terrain.ground.basic",
                    new Vector3(index % 80 - 40, 20 + index / 80, 0), 0, Vector3.one));
            Require(MapDataRepository.TryCreate(data, false, out _), "격리한 저장 맵 생성");
            string path = Directory.GetFiles(directory, "*.json").Single();
            byte[] original = File.ReadAllBytes(path);
            Require(MapSessionSnapshot.TryCreate(0, MapDataRepository.ToJson(data), MapSessionSnapshot.MaximumContentBytes,
                palette, out var source, out _), "전송 스냅샷 생성");

            if (UnityEngine.Object.FindAnyObjectByType<ScreenNavigator>().CurrentScreen is MainMenuScreen)
                await Click("Offline Button");
            var other = MapDataRepository.FromJson(MapDataRepository.ToJson(data));
            other.mapId = Guid.NewGuid().ToString("N");
            other.mapName = "가나다 순으로 앞선 맵";
            Require(MapDataRepository.TryCreate(other, false, out _), "목록의 두 번째 검사 파일 생성");
            string otherPath = Directory.GetFiles(directory, "*.json").Single(file => file != path);

            await Click("Map Selection Button");
            var navigator = UnityEngine.Object.FindAnyObjectByType<ScreenNavigator>();
            Require(navigator.IsModalOpen && navigator.CurrentScreen.IsVisible &&
                !navigator.CurrentScreen.GetComponent<CanvasGroup>().interactable, "준비 화면을 보존하고 배경 입력 차단");
            if (!flow.OfficialStages.Any(QuantumGameFlow.IsPlayerStage))
            {
                await Click("Solo Maps Tab");
                Require(!UnityEngine.Object.FindObjectsByType<PixelButton>().Any(button => button.name == "Map Row"),
                    "공식 탭의 빈 목록과 회귀 맵 제외");
            }
            await Click("Saved Maps Tab");
            await ClickMapRow(data.mapName);
            Require(flow.SavedMapName == null, "목록 탐색 중 확정 맵 유지");
            await Click("Confirm Map Selection Button");
            Require(flow.SavedMapName == data.mapName, "저장 맵 선택");
            int playerCount = flow.PlayerCount;
            int keyboardSlots = flow.KeyboardSlots;

            await Click("Map Selection Button");
            await ClickMapRow(other.mapName);
            if (Application.isFocused)
            {
                await QuantumLobbyChecks.PressRoomMenu();
                Require(UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject?.name == "Map Selection Button",
                    "Esc로 창을 닫은 뒤 호출 버튼에 포커스 복원");
            }
            else await Click("Cancel Map Selection Button");
            Require(!navigator.IsModalOpen && flow.SavedMapName == data.mapName && flow.PlayerCount == playerCount &&
                flow.KeyboardSlots == keyboardSlots && navigator.CurrentScreen.IsVisible, "취소 시 확정 맵과 로컬 배정 유지");

            await Click("Map Selection Button");
            await ClickMapRow(other.mapName);
            File.Delete(otherPath);
            await Click("Confirm Map Selection Button");
            Require(navigator.IsModalOpen && flow.SavedMapName == data.mapName, "삭제된 파일 확정 실패와 이전 맵 보존");
            await Click("Cancel Map Selection Button");

            Require(MapDataRepository.TryCreate(other, false, out _), "변경 확인용 파일 생성");
            otherPath = Directory.GetFiles(directory, "*.json").Single(file => file != path);
            await Click("Map Selection Button");
            await ClickMapRow(other.mapName);
            other.mapName = "열어 둔 동안 변경한 맵";
            File.WriteAllText(otherPath, MapDataRepository.ToJson(other));
            await Click("Confirm Map Selection Button");
            Require(navigator.IsModalOpen && flow.SavedMapName == data.mapName, "변경된 파일 확정 실패와 이전 맵 보존");
            await Click("Cancel Map Selection Button");
            File.Delete(otherPath);
            evidence.Add("맵 선택 모달: 공식 빈 목록·저장 목록 직접 선택·배경 입력 차단·취소·삭제/변경 뒤 이전 맵 유지");
            if (flow.PlayerCount != flow.KeyboardSlots)
                while (flow.PlayerCount != flow.KeyboardSlots) flow.CycleParticipants();
            await Click("Start Offline Button");
            Require(flow.IsBusy, "저장 맵을 오프라인 시작 버튼으로 실행");
            var localStart = flow.StartAsync(false);
            Require(ReferenceEquals(localStart, flow.StartAsync(false)), "중복 시작 공유");
            await localStart;
            Require(flow.State == QuantumGameState.Playing && flow.Content != null, "저장 맵 오프라인 시작");
            await flow.ReturnAsync("저장 맵 검사");
            Require(flow.Session == null && flow.Content == null && flow.SavedMapName == null &&
                QuantumGameSession.ActiveInputSubscriptions == 0, "저장 맵 오프라인 정리");

            var unsupported = JsonUtility.FromJson<MapData>(MapDataRepository.ToJson(data));
            unsupported.objects[0].prefabID = "unknown.prefab";
            File.WriteAllText(path, MapDataRepository.ToJson(unsupported));
            flow.SelectNextSavedMap();
            Require(flow.SavedMapName == null && flow.State == QuantumGameState.Failed, "미지원 맵 거부");
            File.WriteAllText(path, MapDataRepository.ToJson(data).Replace("\"" + MapData.CurrentVersion + "\"", "\"9.0\""));
            flow.SelectNextSavedMap();
            Require(flow.SavedMapName == null && flow.State == QuantumGameState.Failed, "다른 MapData 버전 거부");
            string legacy = MapDataRepository.ToJson(data).Replace("\"" + MapData.CurrentVersion + "\"", "\"2.0\"");
            File.WriteAllText(path, legacy);
            flow.SelectNextSavedMap();
            Require(flow.SavedMapName == null && File.ReadAllText(path) == legacy, "2.0 맵 선택 거부 및 파일 보존");
            File.WriteAllBytes(path, original);
            flow.SelectNextSavedMap();
            Require(flow.SavedMapName == data.mapName, "실패 후 다시 선택");
            evidence.Add("저장 맵 선택·오프라인 시작/중복·정리·미지원/버전 거부·재선택");

            var bad = new QuantumGameSession();
            try
            {
                source.Content[0] ^= 1;
                await ExpectSavedMapFailure(bad.StartSavedMapDevelopmentAsync(new RuntimeConfig { FlipFriendsPlayerCount = 2 },
                    "ff-saved-check-" + Guid.NewGuid().ToString("N"), palette, source), "해시");
            }
            finally
            {
                source.Content[0] ^= 1;
                await bad.StopAsync();
            }
            evidence.Add("잘못된 스냅샷 해시 거부");

            var release = new QuantumGameSession();
            try
            {
                await ExpectSavedMapFailure(release.StartOnlineAsync(new RuntimeConfig { FlipFriendsPlayerCount = 2 },
                    new Photon.Realtime.AppSettings { AppIdQuantum = QuantumGameSession.DevelopmentAppId.ToUpperInvariant() },
                    0, "ff-release-check"), "출시 Photon");
            }
            finally { await release.StopAsync(); }
            Require(release.Client == null, "출시 경로에서 개발 앱 접속 차단");
            evidence.Add("출시 경로에서 개발 앱 접속 차단");

            await CheckSavedMapPair(palette, source, false);
            Require(File.ReadAllBytes(path).SequenceEqual(original), "보유 맵 바이트 보존");
            evidence.Add("동일 PC 개발 Photon 2연결 보유 맵 합의·시작·정리");

            File.Delete(path);
            await CheckSavedMapPair(palette, source, true);
            Require(Directory.GetFiles(directory).Length == 0, "자동 수신 파일 없음");
            evidence.Add("동일 PC 개발 Photon 2연결 필요 청크 전송·합의·시작·정리 및 수신 파일 없음");

            var waiting = new QuantumGameSession();
            try
            {
                bool connected = false;
                var start = waiting.StartSavedMapDevelopmentAsync(new RuntimeConfig { FlipFriendsPlayerCount = 2 },
                    "ff-saved-check-" + Guid.NewGuid().ToString("N"), palette, source, () => connected = true);
                await Wait(() => connected || start.IsCompleted, "취소 전 방 연결", 20000);
                if (start.IsCompleted) await start;
                var client = waiting.Client;
                await waiting.StopAsync();
                Require(start.IsCanceled && client != null && !client.IsConnected &&
                    waiting.Client == null && waiting.Runner == null && !waiting.HasInputSubscription, "취소 정리");
            }
            finally { await waiting.StopAsync(); }
            evidence.Add("맵 보유 확인 대기 중 취소·Photon 정리");

            await CheckSavedMapPair(palette, source, true, true);
            evidence.Add("여러 청크 중 첫 수신 뒤 취소·참가자 이탈로 시작 거부 및 정리");
            await CheckSavedMapPair(palette, source, true, corrupt: true);
            evidence.Add("수신 콘텐츠 해시 불일치로 시작 거부");
            var timeout = new QuantumGameSession();
            try
            {
                var start = timeout.StartSavedMapDevelopmentAsync(new RuntimeConfig { FlipFriendsPlayerCount = 2 },
                    "ff-saved-check-" + Guid.NewGuid().ToString("N"), palette, source);
                await ExpectSavedMapFailure(start, "초과");
            }
            finally { await timeout.StopAsync(); }
            Require(timeout.Client == null && timeout.Runner == null && !timeout.HasInputSubscription, "제한 시간 초과 정리");
            await CheckSavedMapPair(palette, source, true);
            evidence.Add("시간 초과·정리 뒤 새 방에서 전송 재시도");
            Status = "통과";
        }
        catch (Exception error) { Status = "실패: " + error; Debug.LogException(error); }
        finally
        {
            if (flow != null && flow.IsBusy) await flow.ReturnAsync("저장 맵 검사 종료");
            flow?.ClearSavedSelection();
            saveDirectory.SetValue(null, previousDirectory);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
            File.WriteAllLines("Logs/QuantumSavedMapSharing.txt", evidence.Append(Status));
            isRunning = false;
        }
    }

    private static async Task CheckSavedMapPair(MapEditorPalette palette, MapSessionSnapshot source, bool needsTransfer, bool leaves = false, bool corrupt = false)
    {
        var host = new QuantumGameSession();
        var guest = new QuantumGameSession();
        Photon.Realtime.RealtimeClient hostClient = null, guestClient = null;
        var dynamicMap = typeof(QuantumGameSession).GetField("dynamicMap",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var maps = new UnityEngine.Object[2];
        byte originalByte = source.Content[0];
        try
        {
            string room = "ff-saved-check-" + Guid.NewGuid().ToString("N");
            bool connected = false;
            var hostStart = host.StartSavedMapDevelopmentAsync(new RuntimeConfig { FlipFriendsPlayerCount = 2 },
                room, palette, source, () => connected = true);
            await Wait(() => connected || hostStart.IsCompleted, "방장 개발 연결", 20000);
            if (hostStart.IsCompleted) await hostStart;
            hostClient = host.Client;
            if (corrupt) source.Content[0] ^= 1;
            int chunks = 0;
            var guestStart = guest.StartSavedMapDevelopmentAsync(new RuntimeConfig { FlipFriendsPlayerCount = 2 },
                room, palette, null, () =>
                {
                    guestClient = guest.Client;
                    guestClient.EventReceived += message => { if (message.Code == 75) chunks++; };
                });
            if (leaves)
            {
                await Wait(() => chunks > 0 || guestStart.IsCompleted, "이탈 전 첫 청크 수신", 20000);
                if (guestStart.IsCompleted) await guestStart;
                await guest.StopAsync();
                Require(guestStart.IsCanceled, "전송 중 수신 취소");
                await ExpectSavedMapFailure(hostStart, "나갔습니다");
                return;
            }

            if (corrupt)
            {
                await ExpectSavedMapFailure(guestStart, "해시");
                await guest.StopAsync();
                await ExpectSavedMapFailure(hostStart, "나갔습니다");
                return;
            }

            await Task.WhenAll(hostStart, guestStart);
            maps[0] = (UnityEngine.Object)dynamicMap.GetValue(host);
            maps[1] = (UnityEngine.Object)dynamicMap.GetValue(guest);
            Require(maps.All(map => map != null), "동적 맵 생성");
            Require((needsTransfer ? chunks > 1 : chunks == 0) && host.Runner != null && guest.Runner != null &&
                !hostClient.CurrentRoom.IsOpen && !guestClient.CurrentRoom.IsOpen, "필요한 경우만 전송하고 방을 닫은 뒤 시작");
            await Wait(() => host.Runner.Game.Frames.Verified?.Number > 120 && guest.Runner.Game.Frames.Verified?.Number > 120,
                "두 러너의 확정 프레임", 15000);
        }
        finally
        {
            source.Content[0] = originalByte;
            await Task.WhenAll(host.StopAsync(), guest.StopAsync());
            await Wait(() => maps.All(map => map == null), "동적 맵 파괴");
            Require(hostClient?.IsConnected != true && guestClient?.IsConnected != true &&
                host.Runner == null && guest.Runner == null && host.Client == null && guest.Client == null &&
                QuantumGameSession.ActiveInputSubscriptions == 0 && QuantumPlayerInput.ActiveDeviceSubscriptions == 0, "두 러너·Photon·입력 정리");
        }
    }

    private static async Task ExpectSavedMapFailure(Task start, string reason)
    {
        try { await start; }
        catch (InvalidOperationException error) when (error.Message.Contains(reason)) { return; }
        throw new InvalidOperationException("예상한 저장 맵 실패 사유가 없습니다: " + reason);
    }

    private static async Task Wait(Func<bool> ready, string label, int timeout = 10000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeout);
        while (!ready() && DateTime.UtcNow < deadline && EditorApplication.isPlaying) await Task.Delay(20);
        Require(ready(), "제한 시간: " + label);
    }

    private static void Require(bool value, string label)
    {
        if (!value) throw new InvalidOperationException("제품 자동 검사 실패: " + label);
    }
}
