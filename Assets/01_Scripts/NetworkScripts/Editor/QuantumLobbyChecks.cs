using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FlipFriends.Maps;
using FlipFriends.Network;
using Photon.Realtime;
using Quantum;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class QuantumLobbyChecks
{
    [MenuItem("Tools/Flip Friends/Quantum/Check Steam Lobby With Development Photon")]
    public static async void Run()
    {
        var evidence = new List<string>();
        var flow = QuantumGameFlow.Instance;
        GuestGame guest = null;
        try
        {
            Require(Application.isPlaying && SceneManager.GetActiveScene().name == "Main" && flow != null &&
                !flow.IsBusy && flow.Lobby == null, "RunOffline 이후 유휴 Main에서 실행");
            Require(!flow.CheckLobbyRelease() && flow.Session == null, "개발 모드에서 출시 접속 차단");
            evidence.Add("개발 모드에서 출시 접속 차단");

            var stage = flow.OfficialStages[0];
            var palette = AssetDatabase.LoadAssetAtPath<MapEditorPalette>(QuantumMapConverter.PaletteAssetPath);
            var data = MapDataRepository.FromJson(Resources.Load<TextAsset>("FlipFriendsCustomMap").text);
            data.mapId = Guid.NewGuid().ToString("N");
            data.mapName = "로비 전송 검사";
            Require(MapSessionSnapshot.TryCreate(0, MapDataRepository.ToJson(data), MapSessionSnapshot.MaximumContentBytes,
                palette, out var snapshot, out var error), "저장 맵 스냅샷: " + error);

            var store = new LobbyStore();
            double now = 0;
            flow.AttachLobby(new LobbyEndpoint(store, "host"), isDevelopment: true, clock: () => now);
            guest = new GuestGame(flow.OfficialStages, palette);
            var visitor = new QuantumLobby(new LobbyEndpoint(store, "guest"), guest, isDevelopment: true, clock: () => now);
            var host = flow.Lobby;
            host.Select("official:" + stage.StageId, stage.DisplayName);
            visitor.Tick();
            await QuantumProductChecks.Click("Ready Button");
            host.Start();
            Require(store.Joinable && flow.Session == null, "준비 미완료 시작 거부");
            visitor.ToggleReady();
            visitor.ToggleReady();
            host.Start();
            Require(store.Joinable && flow.Session == null, "준비 해제 후 시작 거부");
            evidence.Add("Steam 모의: 준비 미완료·준비 해제 거부");

            visitor.ToggleReady();
            await QuantumProductChecks.Click("Start Match Button");
            string attempt = QuantumLobbyState.Read(store.State).Attempt;
            host.Start();
            Require(!store.Joinable && attempt == QuantumLobbyState.Read(store.State).Attempt, "입장 잠금·중복 시작");
            await QuantumProductChecks.Click("Leave Room Button");
            await WaitUntil(() => store.Joinable && !host.HasStartAttempt, "대기실 시작 취소 버튼");
            visitor.Tick();
            Require(store.Joinable && !host.IsReady && !visitor.IsReady && flow.Session == null, "시작 취소 후 초기화");
            evidence.Add("Steam 모의: 입장 잠금·중복 시작·시작 취소·준비 초기화");

            StartBoth(host, visitor);
            now += 76;
            host.Tick();
            await WaitUntil(() => store.Joinable && flow.Session == null, "로비 제한 시간");
            visitor.Tick();
            evidence.Add("Steam 모의: 제한 시간 후 로비 복구");

            guest.Mismatch = true;
            StartBoth(host, visitor);
            await WaitUntil(() =>
            {
                visitor.Tick();
                return store.Joinable && !guest.IsBusy && flow.Session == null;
            }, "콘텐츠 불일치 복구");
            Require(guest.LastStartError?.Contains("해시") == true || flow.Message.Contains("해시"),
                $"콘텐츠 불일치 사유: {guest.LastStartError} / {flow.Message}");
            guest.Mismatch = false;
            evidence.Add("Photon 실제: 공식 콘텐츠 불일치 뒤 복구");

            await RoundTrip(host, visitor, flow, guest, () => store.Joinable, verifyRetry: true);
            evidence.Add("Photon 실제: 공식 맵 두 연결·방장 재시작·QuantumPlay·메뉴 복귀·정리");
            var coopStage = flow.OfficialStages.Where(item => QuantumGameFlow.IsPlayerStage(item) && item.MinimumPlayers == 2)
                .OrderBy(item => StageSequence.StageNumber(item.StageId)).First();
            host.Select("official:" + coopStage.StageId, coopStage.DisplayName);
            await RoundTrip(host, visitor, flow, guest, () => store.Joinable, verifyAdvance: true);
            evidence.Add("Photon 실제: 방장의 다음 맵 이동·게스트 거부·준비 유지·로비 맵 갱신");
            host.Select("saved:" + snapshot.ContentHash, data.mapName, snapshot);
            await RoundTrip(host, visitor, flow, guest, () => store.Joinable);
            evidence.Add("Photon 실제: 저장 맵 미보유 게스트 전송·두 연결·복귀·정리");
            await RoundTrip(host, visitor, flow, guest, () => store.Joinable);
            evidence.Add("Photon 실제: 같은 저장 맵으로 재시작");

            StartBoth(host, visitor);
            visitor.Leave("검사: 참가자 이탈");
            host.Tick();
            await WaitUntil(() => store.Joinable && flow.Session == null, "참가자 이탈");
            Require(!host.IsReady && !guest.IsBusy, "이탈 후 준비 초기화");
            store.Members = new[] { "guest", "host" };
            host.Tick();
            visitor = new QuantumLobby(new LobbyEndpoint(store, "guest"), guest, isDevelopment: true);
            StartBoth(host, visitor);
            host.Leave("검사: 방장 이탈");
            visitor.Tick();
            await WaitUntil(() =>
            {
                visitor.Tick();
                return flow.Lobby == null && store.Joinable && !guest.IsBusy;
            }, "방장 이탈");
            evidence.Add("Steam 모의: 참가자 이탈 복구·방장 이탈 후 새 방장의 로비 복구");

            flow.AttachLobby(new LobbyEndpoint(store, "guest"), isDevelopment: true);
            await QuantumProductChecks.Click("Map Selection Button");
            Require(UnityEngine.Object.FindAnyObjectByType<ScreenNavigator>().IsModalOpen, "방장의 공통 맵 선택 창");
            store.Members = Array.Empty<string>();
            flow.Lobby.Tick();
            await WaitUntil(() => flow.Lobby == null, "로비 소멸");
            Require(SceneManager.GetActiveScene().name == "Main" && flow.Message.Contains("사라졌"), "Main 복귀·소멸 사유");
            Require(!UnityEngine.Object.FindAnyObjectByType<ScreenNavigator>().IsModalOpen, "방 소멸 시 맵 선택 창 종료");
            await WaitUntil(() => UnityEngine.Object.FindAnyObjectByType<ScreenNavigator>().CurrentScreen is OnlineEntryScreen &&
                UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>().Any(label => label.text == flow.LocalizedMessage),
                "로비 소멸 후 온라인 입장과 실패 사유 표시");
            await QuantumProductChecks.Click("Online Back Button");
            Require(UnityEngine.Object.FindAnyObjectByType<ScreenNavigator>()?.CurrentScreen is MainMenuScreen,
                "로비 소멸 안내에서 뒤로 한 번으로 Main 복귀");
            UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>().Single(button => button.name == "Offline Button").onClick.Invoke();
            Require(UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>().Any(button => button.name == "Start Offline Button"),
                "로비 소멸 전환 중에도 화면을 닫고 오프라인 준비로 재진입 가능");
            UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>().Single(button => button.name == "Back Button").onClick.Invoke();
            evidence.Add("Steam 모의: 로비 소멸과 Main 안내");
            evidence.Add("PASS");
        }
        catch (Exception error)
        {
            evidence.Add("FAIL " + error);
            Debug.LogException(error);
        }
        finally
        {
            flow?.Lobby?.Leave("로비 검사 종료");
            if (guest != null) await guest.ReturnFromLobbyAsync("로비 검사 종료");
            File.WriteAllLines("Logs/QuantumSteamLobbyChecks.txt", evidence);
        }
    }

    [MenuItem("Tools/Flip Friends/Quantum/Check Development Code Lobby")]
    public static async void RunDevelopment()
    {
        var flow = QuantumGameFlow.Instance;
        QuantumDevelopmentLobby guestTransport = null;
        GuestGame guest = null;
        QuantumGameSession guestWaiting = null;
        try
        {
            Require(Application.isPlaying && SceneManager.GetActiveScene().name == "Main" && flow != null &&
                !flow.IsBusy && flow.Lobby == null, "RunOffline 이후 유휴 Main에서 실행");
            await CheckOnlineEntry(flow);
            using var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(45));
            await QuantumProductChecks.Click("Start Button");
            await QuantumProductChecks.Click("Configure Host Button");
            await QuantumProductChecks.Click("Host Lobby Button");
            await WaitUntil(() => flow.Lobby != null || !flow.IsDevelopmentLobbyPending, "Main 방 만들기");
            var host = flow.Lobby;
            Require(host != null, "Main 방 만들기 실패: " + flow.Message);
            if (!flow.OfficialStages.Any(QuantumGameFlow.IsPlayerStage))
                Require(host.MapName == null, "새 대기실이 시험 맵을 자동 확정하지 않음");
            var stage = flow.OfficialStages[0];
            QuantumOfficialStageChecks.SelectTestStage(flow, stage);
            Require(QuantumDevelopmentLobby.TryParseCode(host.Code, out var code), "생성한 코드 파싱");
            await WaitUntil(() => flow.WaitingSession?.Runner?.Game.Frames.Verified?.Number > 120, "방장 단독 대기실 진행");
            var hostWaiting = flow.WaitingSession;
            var roomStatus = UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>()
                .Single(label => label.name == "Room Status");
            Require(!UnityEngine.EventSystems.EventSystem.current.sendNavigationEvents, "캐릭터 조작 중 UI 확인 입력 차단");
            string menuHint = GameLanguage.Source(InputManager.instance.GetMenuBindingHint());
            Require(roomStatus.text.Contains(GameLanguage.Source("캐릭터 조작 중 · {0}로 메뉴 열기", menuHint)), "대기실 캐릭터 조작 안내");
            await PressRoomMenu();
            Require(!hostWaiting.IsInputEnabled && UnityEngine.EventSystems.EventSystem.current.sendNavigationEvents &&
                !host.IsReady, "메뉴 입력으로 캐릭터만 정지하고 준비 유지");
            Require(roomStatus.text.Contains(GameLanguage.Source("메뉴 조작 중 · {0}로 캐릭터 조작", menuHint)), "대기실 메뉴 조작 안내");
            var copy = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>().Single(button => button.name == "Copy Room Code Button");
            string previousClipboard = GUIUtility.systemCopyBuffer;
            try
            {
                copy.onClick.Invoke();
                Require(GUIUtility.systemCopyBuffer == host.Code && copy.GetComponent<PixelButton>().Text == GameLanguage.Source("복사됨"),
                    "대기실 전용 코드 복사 버튼");
            }
            finally { GUIUtility.systemCopyBuffer = previousClipboard; }
            await PressRoomMenu();
            Require(hostWaiting.IsInputEnabled && !UnityEngine.EventSystems.EventSystem.current.sendNavigationEvents &&
                !host.IsReady, "메뉴 종료 후 조작 복원과 확인 입력 차단");
            guestTransport = await QuantumDevelopmentLobby.ConnectAsync(code, timeout.Token);
            var palette = AssetDatabase.LoadAssetAtPath<MapEditorPalette>(QuantumMapConverter.PaletteAssetPath);
            guest = new GuestGame(flow.OfficialStages, palette);
            var visitor = new QuantumLobby(guestTransport, guest, isDevelopment: true);
            await WaitUntil(() =>
            {
                visitor.Tick();
                return visitor.MapName == stage.DisplayName &&
                    QuantumLobbyState.Read(guestTransport.ReadState())?.Members.Length == 2;
            }, "실제 준비 로비에서 참가자·공식 맵 동기화");
            Require(visitor.Preview == host.Preview && QuantumLobbyPreview.TryDecode(visitor.Preview, out _), "공식 지형 미리보기 동기화");
            visitor.Select("official:invalid", "잘못된 맵");
            Require(visitor.MapName == stage.DisplayName && !visitor.CanStart && ReferenceEquals(flow.WaitingSession, hostWaiting),
                "게스트 권한 제한·늦은 입장 시 기존 러너 유지");
            guestWaiting = new QuantumGameSession();
            await guestWaiting.StartWaitingRoomAsync(null, 0, "ff-wait-" + visitor.WaitingRoom, null, visitor.LocalId, false, true, null);
            await CheckFourWaitingPlayers(code, host, visitor, hostWaiting, guestWaiting, timeout.Token);
            await CheckWaitingControls(hostWaiting, guestWaiting, host, visitor);
            await guestWaiting.StopAsync();
            guestWaiting = null;
            await WaitUntil(() => !TryCharacter(hostWaiting, visitor.LocalId, out _, out _) &&
                TryCharacter(hostWaiting, host.LocalId, out var player, out _) && !player.Held.IsValid,
                "들려 있던 게스트 연결 해제 시 남은 방장의 운반 관계 정리");
            hostWaiting.InputSource = null;
            guestWaiting = new QuantumGameSession();
            await guestWaiting.StartWaitingRoomAsync(null, 0, "ff-wait-" + visitor.WaitingRoom, null, visitor.LocalId, false, true, null);
            guestWaiting.InputSource = (tick, _) => ApproachAndGrab(guestWaiting, visitor.LocalId, host.LocalId, tick);
            await WaitUntil(() => TryCharacter(hostWaiting, host.LocalId, out var player, out _) && player.Carrier.IsValid,
                "재입장한 게스트가 방장을 듦");
            await guestWaiting.StopAsync();
            guestWaiting = null;
            await WaitUntil(() => TryCharacter(hostWaiting, host.LocalId, out var player, out _) && !player.Carrier.IsValid && player.IsGrounded,
                "들고 있던 게스트 연결 해제 시 방장 착지");
            await RoundTrip(host, visitor, flow, guest, () => guestTransport.IsJoinable, waitForReadySync: true);

            var data = MapDataRepository.FromJson(Resources.Load<TextAsset>("FlipFriendsCustomMap").text);
            data.mapId = Guid.NewGuid().ToString("N");
            data.mapName = "개발 방 전송 검사";
            Require(MapSessionSnapshot.TryCreate(0, MapDataRepository.ToJson(data), MapSessionSnapshot.MaximumContentBytes,
                palette, out var snapshot, out var error), "저장 맵 스냅샷: " + error);
            host.ToggleReady();
            visitor.ToggleReady();
            await WaitUntil(() => host.CanStart, "맵 변경 전 전원 준비");
            var conversion = QuantumSavedMapTransfer.Validate(snapshot.MapId, snapshot.ContentHash, snapshot.Content, palette);
            string preview = QuantumLobbyPreview.Encode(conversion);
            var saveDirectory = typeof(MapDataRepository).GetProperty("SaveDirectoryOverride",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            var previousDirectory = saveDirectory.GetValue(null);
            string directory = Path.Combine(Path.GetTempPath(), "ff-lobby-map-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(directory);
                saveDirectory.SetValue(null, directory);
                Require(MapDataRepository.TryCreate(data, false, out _), "격리한 방장 저장 맵 생성");
                await QuantumProductChecks.Click("Map Selection Button");
                await QuantumProductChecks.Click("Saved Maps Tab");
                await QuantumProductChecks.ClickMapRow(data.mapName);
                Require(!flow.WaitingSession.IsInputEnabled && host.IsReady && visitor.IsReady && host.MapName == stage.DisplayName,
                    "모달 탐색 중 조작 차단, 로비 맵·준비 유지");
                await QuantumProductChecks.Click("Cancel Map Selection Button");
                Require(host.IsReady && visitor.IsReady && host.MapName == stage.DisplayName, "모달 취소 후 기존 로비 유지");
                await QuantumProductChecks.Click("Map Selection Button");
                await QuantumProductChecks.Click("Saved Maps Tab");
                await QuantumProductChecks.ClickMapRow(data.mapName);
                await QuantumProductChecks.Click("Confirm Map Selection Button");
            }
            finally
            {
                saveDirectory.SetValue(null, previousDirectory);
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
            await WaitUntil(() => { visitor.Tick(); return visitor.MapName == data.mapName; }, "커스텀 맵 선택 전파");
            Require(!host.IsReady && !visitor.IsReady && visitor.Preview == preview &&
                QuantumLobbyPreview.TryDecode(visitor.Preview, out var pixels) && pixels.Any(value => value != 0), "준비 초기화와 미보유 맵 미리보기");
            var returnedRoomStatus = UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>()
                .Single(label => label.name == "Room Status");
            Require(visitor.WasReadinessResetByMapSelection, "맵 선택에 따른 준비 초기화 안내 전파");
            Require(returnedRoomStatus.text.Contains(GameLanguage.Source(visitor.Notice)) &&
                UnityEngine.Object.FindObjectsByType<PixelButton>().Any(button => button.name == "Ready Button" &&
                    button.Text == GameLanguage.Source("다시 준비")), "맵 선택에 따른 준비 초기화 안내 표시");
            await RoundTrip(host, visitor, flow, guest, () => guestTransport.IsJoinable, waitForReadySync: true);
            guestWaiting = new QuantumGameSession();
            await guestWaiting.StartWaitingRoomAsync(null, 0, "ff-wait-" + visitor.WaitingRoom, null, visitor.LocalId, false, true, null);
            await CheckWaitingLabels(flow.WaitingSession, guestWaiting, host, visitor);
            File.WriteAllText("Logs/QuantumDevelopmentLobbyChecks.txt", "PASS: 전용 입장·없는 코드·중복 누르기·창 닫기와 요청 취소·재시도 및 실제 Photon 코드 참가·방 만들기·늦은 대기실 참가·4인 표시·벽 이름 추종/높이·이동/점프/운반/던지기·이탈 정리·맵 미리보기·준비 초기화·공식/미보유 저장 맵 시작·복귀");
        }
        catch (Exception error)
        {
            File.WriteAllText("Logs/QuantumDevelopmentLobbyChecks.txt", "FAIL: " + error);
            Debug.LogException(error);
        }
        finally
        {
            if (guestWaiting != null) await guestWaiting.StopAsync();
            guestTransport?.Leave();
            flow?.CancelDevelopmentLobbyRequest();
            flow?.Lobby?.Leave("개발 로비 검사 종료");
            if (guest != null) await guest.ReturnFromLobbyAsync("개발 로비 검사 종료");
        }
    }

    private static async Task CheckOnlineEntry(QuantumGameFlow flow)
    {
        using var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(30));
        var remote = await QuantumDevelopmentLobby.ConnectAsync(null, timeout.Token);
        var navigator = UnityEngine.Object.FindAnyObjectByType<ScreenNavigator>();
        try
        {
            await QuantumProductChecks.Click("Start Button");
            await QuantumProductChecks.Click("Open Join Code Button");
            var field = UnityEngine.Object.FindObjectsByType<TMPro.TMP_InputField>()
                .Single(input => input.name == "Join Code Field");
            field.text = "DEV-ASIA-" + Guid.NewGuid().ToString("N");
            await QuantumProductChecks.Click("Join Code Submit Button");
            await WaitUntil(() => !flow.IsDevelopmentLobbyPending, "없는 방 참가 결과");
            Require(navigator.IsModalOpen && flow.Lobby == null && field.IsInteractable() &&
                flow.Message.Contains("다시 시도"), "없는 방 참가 실패 뒤 입력 허용");

            field.text = remote.Code;
            var submit = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>()
                .Single(button => button.name == "Join Code Submit Button");
            submit.onClick.Invoke();
            Require(flow.IsDevelopmentLobbyPending && !submit.IsInteractable(), "참가 요청 중 중복 입력 차단");
            submit.onClick.Invoke();
            await QuantumProductChecks.Click("Join Code Cancel Button");
            await WaitUntil(() => !flow.IsDevelopmentLobbyPending, "코드 참가 취소 정리");
            Require(navigator.CurrentScreen is OnlineEntryScreen && !navigator.IsModalOpen && flow.Lobby == null &&
                remote.Members.Length == 1, "취소 뒤 늦은 참가가 대기실을 열지 않음");
            await QuantumProductChecks.Click("Online Back Button");
            Require(navigator.CurrentScreen is MainMenuScreen, "코드 참가 취소 뒤 Main 복귀");

            await QuantumProductChecks.Click("Start Button");
            await QuantumProductChecks.Click("Open Join Code Button");
            Require(field.text == remote.Code, "재진입 후 이전 코드 유지");
            await QuantumProductChecks.Click("Join Code Submit Button");
            await WaitUntil(() => flow.Lobby?.Code == remote.Code && !flow.IsDevelopmentLobbyPending, "실제 방 코드 UI 참가");
            Require(!flow.Lobby.IsOwner && navigator.CurrentScreen is OnlineLobbyScreen && !navigator.IsModalOpen,
                "참가 성공 뒤 대기실 열기");
            var controls = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>();
            Require(!controls.Any(button => button.name is "Map Selection Button" or "Start Match Button" or "Invite Friend Button") &&
                controls.Any(button => button.name == "Ready Button"), "게스트 조작과 개발 방에서 사용할 수 있는 버튼만 표시");
            await QuantumProductChecks.Click("Leave Room Button");
            Require(navigator.IsModalOpen && flow.Lobby != null &&
                !navigator.CurrentScreen.GetComponent<CanvasGroup>().interactable, "나가기 확인 모달과 배경 차단");
            await QuantumProductChecks.Click("Stay In Room Button");
            Require(!navigator.IsModalOpen && flow.Lobby?.Code == remote.Code, "나가기 취소 뒤 같은 방 유지");
            await QuantumProductChecks.Click("Leave Room Button");
            await QuantumProductChecks.Click("Confirm Leave Room Button");
            await WaitUntil(() => navigator.CurrentScreen is OnlineEntryScreen && flow.Lobby == null,
                "나가기 확정 뒤 온라인 입장 복귀");
        }
        finally
        {
            flow.CancelDevelopmentLobbyRequest();
            flow.Lobby?.Leave("온라인 입장 검사 종료");
            remote.Leave();
        }
        await QuantumProductChecks.Click("Online Back Button");
    }

    internal static async Task PressRoomMenu()
    {
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        Require(keyboard != null, "메뉴 키 검사에 키보드 필요");
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
            new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Escape));
        UnityEngine.InputSystem.InputSystem.Update();
        await Task.Delay(50);
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
            new UnityEngine.InputSystem.LowLevel.KeyboardState());
        UnityEngine.InputSystem.InputSystem.Update();
        await Task.Delay(100);
    }

    private static async Task CheckFourWaitingPlayers(string code, QuantumLobby host, QuantumLobby visitor,
        QuantumGameSession first, QuantumGameSession second, System.Threading.CancellationToken token)
    {
        var connections = new List<QuantumDevelopmentLobby>();
        var sessions = new List<QuantumGameSession>();
        try
        {
            for (int slot = 2; slot < QuantumGameContent.MaxPlayers; slot++)
            {
                var transport = await QuantumDevelopmentLobby.ConnectAsync(code, token);
                connections.Add(transport);
                var session = new QuantumGameSession();
                sessions.Add(session);
                await session.StartWaitingRoomAsync(null, 0, "ff-wait-" + host.WaitingRoom, null, transport.LocalId, false, true, null);
            }
            var ids = connections.Select(transport => transport.LocalId).Concat(new[] { host.LocalId, visitor.LocalId }).ToArray();
            await WaitUntil(() => ids.All(id => TryCharacter(first, id, out _, out _) && TryCharacter(second, id, out _, out _)) &&
                UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>().Count(label => label.name == "Waiting Player Label") == 4,
                "동일 대기실 네 명과 이름/준비 상태 표시");
            ScreenCapture.CaptureScreenshot(Path.GetFullPath("Logs/QuantumWaitingRoomFour.png"));
        }
        finally
        {
            foreach (var session in sessions) await session.StopAsync();
            foreach (var transport in connections) transport.Leave();
        }
        await WaitUntil(() =>
        {
            visitor.Tick();
            return first.Client?.CurrentRoom?.PlayerCount == 2 &&
                connections.All(transport => host.CharacterLabel(transport.LocalId) == null) &&
                UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>().Count(label => label.name == "Waiting Player Label") == 2;
        }, "대기 중 두 명 이탈 후 표시 정리");
    }

    private static async Task CheckWaitingControls(QuantumGameSession host, QuantumGameSession guest, QuantumLobby owner, QuantumLobby visitor)
    {
        await WaitUntil(() => TryCharacter(host, visitor.LocalId, out var player, out _) && player.IsGrounded &&
            TryCharacter(guest, owner.LocalId, out _, out _), "양쪽 대기실 캐릭터");
        guest.InputSource = (_, _) => new Quantum.Input { Jump = true };
        await WaitUntil(() => TryCharacter(host, visitor.LocalId, out var player, out _) && player.Velocity.Y > 0,
            "방장이 게스트 점프 관측");
        guest.InputSource = (_, _) => default;
        await WaitUntil(() => TryCharacter(host, visitor.LocalId, out var player, out _) && player.IsGrounded,
            "게스트 착지");

        host.InputSource = (tick, _) => ApproachAndGrab(host, owner.LocalId, visitor.LocalId, tick);
        await WaitUntil(() => TryCharacter(guest, owner.LocalId, out var player, out _) && player.Held.IsValid,
            "게스트가 방장 이동과 운반 관측");
        host.InputSource = (tick, _) => new Quantum.Input { Interact = tick / 16 % 2 == 0 };
        await WaitUntil(() => TryCharacter(guest, owner.LocalId, out var player, out _) && player.ThrowCount > 0,
            "게스트가 방장의 던지기 관측");
        host.InputSource = (_, _) => default;
        await WaitUntil(() => TryCharacter(host, visitor.LocalId, out var player, out _) && player.IsGrounded,
            "던지기 이후 착지");
        host.InputSource = (tick, _) => ApproachAndGrab(host, owner.LocalId, visitor.LocalId, tick);
        await WaitUntil(() => TryCharacter(guest, visitor.LocalId, out var player, out _) && player.Carrier.IsValid,
            "이탈 검사 전 다시 운반");
    }

    private static async Task CheckWaitingLabels(QuantumGameSession host, QuantumGameSession guest, QuantumLobby owner, QuantumLobby visitor)
    {
        await WaitUntil(() => TryCharacter(host, visitor.LocalId, out var player, out _) && player.IsGrounded &&
            TryCharacter(guest, owner.LocalId, out _, out _), "이름 검사 전 양쪽 캐릭터" );
        host.InputSource = (_, _) => new Quantum.Input { Horizontal = -1 };
        guest.InputSource = (_, _) => new Quantum.Input { Horizontal = 1 };
        await WaitUntil(() => TryCharacter(host, owner.LocalId, out _, out float left) && left < -7 &&
            TryCharacter(host, visitor.LocalId, out _, out float right) && right > 7,
            "양쪽 벽까지 이동");
        await Task.Delay(150);
        var bodies = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Image>()
            .Where(body => body.name == "Waiting Slime").OrderBy(body => body.rectTransform.anchoredPosition.x).ToArray();
        var labels = UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>()
            .Where(label => label.name == "Waiting Player Label")
            .Select(label => (RectTransform)label.rectTransform.parent)
            .OrderBy(plate => plate.anchoredPosition.x).ToArray();
        Require(bodies.Length == 2 && labels.Length == 2 && Enumerable.Range(0, 2).All(index =>
            Mathf.Abs(labels[index].anchoredPosition.x - bodies[index].rectTransform.anchoredPosition.x) < 0.01f) &&
            Mathf.Abs((labels[0].anchoredPosition.y - bodies[0].rectTransform.anchoredPosition.y) -
                (labels[1].anchoredPosition.y - bodies[1].rectTransform.anchoredPosition.y)) < 0.01f,
            "벽에서도 이름의 가로 위치 추종·플레이어별 같은 높이");
        host.InputSource = (_, _) => default;
        guest.InputSource = (_, _) => default;
    }

    private static Quantum.Input ApproachAndGrab(QuantumGameSession session, string ownId, string targetId, int tick)
    {
        if (!TryCharacter(session, ownId, out var player, out float x) || player.Held.IsValid ||
            !TryCharacter(session, targetId, out _, out float target)) return default;
        return new Quantum.Input { Horizontal = Math.Sign(target - x), Interact = tick / 8 % 2 == 0 };
    }

    private static bool TryCharacter(QuantumGameSession session, string id, out FlipFriendsPlayer player, out float x)
    {
        var frame = session.Runner?.Game.Frames.Verified;
        if (frame != null)
        {
            var players = frame.Filter<Transform2D, FlipFriendsPlayer>();
            while (players.Next(out _, out var transform, out player))
            {
                if (session.WaitingMember(frame, player.Player) != id) continue;
                x = transform.Position.X.AsFloat;
                return true;
            }
        }
        player = default;
        x = 0;
        return false;
    }

    private static void StartBoth(QuantumLobby host, QuantumLobby visitor)
    {
        visitor.Tick();
        host.ToggleReady();
        visitor.ToggleReady();
        Require(host.CanStart, "전원 준비");
        host.Start();
        visitor.Tick();
    }

    private static async Task RoundTrip(QuantumLobby host, QuantumLobby visitor, QuantumGameFlow flow, GuestGame guest,
        Func<bool> isJoinable, bool waitForReadySync = false, bool verifyRetry = false, bool verifyAdvance = false)
    {
        visitor.Tick();
        host.ToggleReady();
        visitor.ToggleReady();
        if (waitForReadySync) await WaitUntil(() => host.CanStart, "실제 준비 상태 전파");
        Require(host.CanStart, "전원 준비");
        host.Start();
        await WaitUntil(() =>
        {
            visitor.Tick();
            return flow.State == QuantumGameState.Playing && guest.State == QuantumGameState.Playing;
        }, "두 연결 Quantum 시작");
        var sessions = new[] { flow.Session, guest.Session };
        if (verifyRetry)
        {
            await QuantumProductChecks.Click("Exit Play Button");
            int before = flow.Session.Runner.Game.Frames.Verified.Number;
            Require(!flow.Session.IsInputEnabled && !flow.Session.Runner.IsSessionUpdateDisabled,
                "온라인 메뉴는 로컬 입력만 차단");
            await WaitUntil(() => flow.Session.Runner.Game.Frames.Verified.Number > before, "온라인 메뉴 중 확정 틱 진행");
            await QuantumProductChecks.Click("Resume Button");
            Require(flow.Session.IsInputEnabled, "메뉴 닫기 후 온라인 입력 복원");
            await visitor.RetryAsync();
            Require(flow.Session == sessions[0] && guest.Session == sessions[1], "게스트 재시작 거부");
            await Task.Yield();
            await QuantumProductChecks.Click("Exit Play Button");
            await QuantumProductChecks.Click("Restart Button");
            await QuantumProductChecks.Click("Confirm Restart Button");
            await WaitUntil(() =>
            {
                visitor.Tick();
                return flow.State == QuantumGameState.Playing && guest.State == QuantumGameState.Playing &&
                    flow.Session != sessions[0] && guest.Session != sessions[1];
            }, "방장 재시작과 양쪽 새 세션");
            Require(host.IsReady && visitor.IsReady && sessions.All(session => session.Runner == null &&
                session.Client == null && !session.HasInputSubscription), "재시작 때 기존 세션만 정리하고 준비 유지");
            sessions = new[] { flow.Session, guest.Session };
        }
        if (verifyAdvance)
        {
            var next = flow.NextStage;
            string nextMap = "official:" + next.StageId;
            Require(!await visitor.AdvanceAsync(nextMap, next.DisplayName, null) &&
                flow.Session == sessions[0] && guest.Session == sessions[1], "게스트의 다음 맵 이동 거부");
            await flow.AdvanceStageAsync();
            await WaitUntil(() =>
            {
                visitor.Tick();
                return flow.State == QuantumGameState.Playing && guest.State == QuantumGameState.Playing &&
                    flow.Session != sessions[0] && guest.Session != sessions[1];
            }, "다음 맵의 양쪽 새 세션");
            Require(flow.RunningOfficialStage == next && guest.StartedMap == nextMap && host.MapId == nextMap && visitor.MapId == nextMap &&
                host.IsReady && visitor.IsReady && sessions.All(session => session.Runner == null && session.Client == null &&
                !session.HasInputSubscription), "다음 맵 일치·이전 세션 정리·준비 유지");
            sessions = new[] { flow.Session, guest.Session };
        }
        var clients = sessions.Select(session => session.Client).ToArray();
        Require(SceneManager.GetActiveScene().name == QuantumGameFlow.PlayScene && !isJoinable() &&
            clients.All(client => client.CurrentRoom.PlayerCount == 2 && !client.CurrentRoom.IsOpen), "QuantumPlay·Photon 입장 잠금");
        await WaitUntil(() => sessions.All(session => session.Runner.Game.Frames.Verified?.Number > 120), "양쪽 확정 프레임");
        UnityEngine.Object.FindAnyObjectByType<QuantumGameView>().ReturnToMenu();
        await WaitUntil(() =>
        {
            visitor.Tick();
            return !guest.IsBusy && !flow.IsBusy && (!waitForReadySync || (!visitor.IsLocked && isJoinable()));
        }, "게스트 로비 복귀");
        Require(SceneManager.GetActiveScene().name == "Main" && flow.Lobby == host && isJoinable() &&
            !host.IsReady && !visitor.IsReady && flow.Content == null &&
            sessions.All(session => session.Runner == null && session.Client == null && !session.HasInputSubscription) &&
            clients.All(client => !client.IsConnected), "복귀 후 본 게임 러너·연결·입력·맵 정리");
        await WaitUntil(() => flow.WaitingSession?.Runner?.Game.Frames.Verified != null, "Main 대기실 복귀");
        Require(UnityEngine.Object.FindAnyObjectByType<ScreenNavigator>()?.CurrentScreen is OnlineLobbyScreen &&
            UnityEngine.Object.FindAnyObjectByType<QuantumWaitingRoomView>() != null,
            "복귀 직후 Main 메뉴 대신 대기실 화면 표시");
        Require(QuantumGameSession.ActiveInputSubscriptions == 1 && QuantumRunner.ActiveRunners.Count() == 1,
            "복귀 후 대기실 러너와 입력 각 하나");
    }

    private static async Task WaitUntil(Func<bool> ready, string label)
    {
        var deadline = DateTime.UtcNow.AddSeconds(35);
        while (!ready())
        {
            Require(DateTime.UtcNow < deadline, "제한 시간: " + label);
            await Task.Delay(50);
        }
    }

    private static void Require(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
    }

    private sealed class LobbyStore
    {
        public string[] Members = { "guest", "host" };
        public string Owner = "host";
        public string State;
        public bool Joinable = true;
        public readonly Dictionary<string, string> Ready = new();
    }

    private sealed class LobbyEndpoint : IQuantumLobby
    {
        private readonly LobbyStore store;
        public LobbyEndpoint(LobbyStore store, string id) { this.store = store; LocalId = id; }
        public string LocalId { get; }
        public string OwnerId => store.Owner;
        public string[] Members => store.Members;
        public string Code => "test";
        public string MemberName(string member) => member;
        public string ReadState() => store.State;
        public bool WriteState(string value)
        {
            if (LocalId != OwnerId) return false;
            store.State = value;
            return true;
        }
        public string ReadReady(string member) => store.Ready.TryGetValue(member, out string ready) ? ready : null;
        public void WriteReady(string value) => store.Ready[LocalId] = value;
        public bool SetJoinable(bool value)
        {
            if (LocalId != OwnerId) return false;
            store.Joinable = value;
            return true;
        }
        public void Invite() { }
        public void Leave()
        {
            store.Members = Members.Where(member => member != LocalId).ToArray();
            store.Ready.Remove(LocalId);
            if (LocalId == OwnerId) store.Owner = Members.FirstOrDefault();
        }
    }

    private sealed class GuestGame : IQuantumLobbyGame
    {
        private readonly IReadOnlyList<QuantumOfficialStageAsset> stages;
        private readonly MapEditorPalette palette;
        public GuestGame(IReadOnlyList<QuantumOfficialStageAsset> stages, MapEditorPalette palette) { this.stages = stages; this.palette = palette; }
        public QuantumGameState State { get; private set; }
        public bool IsBusy => State is QuantumGameState.Starting or QuantumGameState.Playing or QuantumGameState.Stopping;
        public string Message { get; private set; }
        public QuantumGameSession Session { get; private set; }
        public bool Mismatch { get; set; }
        public string StartedMap { get; private set; }
        public string LastStartError { get; private set; }
        public bool CheckLobbyRelease() => false;
        public int LobbyMapMinimum(string map) => 1;
        public void ReportLobby(string message) => Message = message;
        public void RefreshLobby() { }
        public void DetachLobby(QuantumLobby lobby) { }
        public async Task StartLobbyAsync(QuantumLobbyState start, string localId, bool isOwner, MapSessionSnapshot source,
            bool isDevelopment, Action<string> regionReady)
        {
            State = QuantumGameState.Starting;
            LastStartError = null;
            StartedMap = start.Map;
            var config = new RuntimeConfig { FlipFriendsPlayerCount = start.Members.Length };
            if (start.Map.StartsWith("official:", StringComparison.Ordinal)) QuantumGameContent.Prepare(stages.Single(stage => "official:" + stage.StageId == start.Map), config);
            if (Mismatch) config.CustomMapAgreement += "-mismatch";
            var session = Session = new QuantumGameSession { IsInputEnabled = false };
            try
            {
                await session.StartLobbyAsync(config, null, 0, start, localId, isOwner, isDevelopment, palette, source,
                    null, regionReady, null);
                State = QuantumGameState.Playing;
            }
            catch (Exception error)
            {
                LastStartError = error.Message;
                if (State == QuantumGameState.Stopping) return;
                ReportLobby(error.Message);
                await session.StopAsync();
                Session = null;
                State = QuantumGameState.Failed;
            }
        }
        public async Task ReturnFromLobbyAsync(string message)
        {
            State = QuantumGameState.Stopping;
            if (Session != null) await Session.StopAsync();
            Session = null;
            State = QuantumGameState.Ready;
            ReportLobby(message);
        }
    }
}
