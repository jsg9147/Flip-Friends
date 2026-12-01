using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using FlipFriends.Network;
using UnityEditor;
using UnityEngine;

public static class QuantumRoomCreationChecks
{
    public static string Status { get; private set; }

    [MenuItem("Tools/Flip Friends/Quantum/Check Public Room Creation UI")]
    public static async void Run()
    {
        var evidence = new List<string>();
        string directory = Path.Combine(Path.GetTempPath(), "FlipFriendsRoomCreation", Guid.NewGuid().ToString("N"));
        var repositoryField = typeof(MapCompletionProgress).GetField("repository", BindingFlags.Static | BindingFlags.NonPublic);
        var changedField = typeof(MapCompletionProgress).GetField("Changed", BindingFlags.Static | BindingFlags.NonPublic);
        object previousRepository = repositoryField.GetValue(null);
        var mapsDirectoryProperty = typeof(MapDataRepository).GetProperty("SaveDirectoryOverride", BindingFlags.Static | BindingFlags.NonPublic);
        string previousMaps = (string)mapsDirectoryProperty.GetValue(null);
        var flow = QuantumGameFlow.Instance;
        int previousSelection = flow != null ? flow.SelectedMap : -1;
        string previousMessage = flow?.Message;
        string previousSavedName = flow?.SavedMapName;
        var selectionFields = new Dictionary<FieldInfo, object>();
        if (flow != null)
            foreach (string name in new[] { "savedFileName", "savedContentHash", "savedMapId", "savedMinimumPlayers", "catalogCursor", "selectedMapPreview" })
            {
                var field = typeof(QuantumGameFlow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
                selectionFields[field] = field.GetValue(flow);
            }
        OnlineEntryScreen entry = null;
        FieldInfo visibilityField = typeof(OnlineEntryScreen).GetField("isPublicRoom", BindingFlags.Instance | BindingFlags.NonPublic);
        bool previousPublic = false;
        try
        {
            Require(Application.isPlaying && flow != null && !flow.IsBusy && flow.Lobby == null, "유휴 Main Play 필요");
            Directory.CreateDirectory(directory);
            mapsDirectoryProperty.SetValue(null, Path.Combine(directory, "Maps"));
            var repository = new MapCompletionRepository(Path.Combine(directory, "Progress"));
            repository.Changed += () => (changedField.GetValue(null) as Action)?.Invoke();
            repositoryField.SetValue(null, repository);
            var stage = flow.OfficialStages.First(QuantumGameFlow.IsPlayerStage);
            flow.SelectMap(flow.OfficialMapIndex(flow.OfficialStages.ToList().IndexOf(stage)));
            var navigator = UnityEngine.Object.FindFirstObjectByType<ScreenNavigator>();
            navigator.OpenOnlineEntry();
            await Task.Yield();
            entry = (OnlineEntryScreen)navigator.CurrentScreen;
            previousPublic = (bool)visibilityField.GetValue(entry);
            visibilityField.SetValue(entry, false);
            flow.RefreshLobby();
            var serialized = new SerializedObject(entry);
            PixelButton Button(string field) => (PixelButton)serialized.FindProperty(field).objectReferenceValue;
            var host = Button("hostButton");
            var visibility = Button("visibilityButton");
            var map = Button("mapSelectionButton");
            Require(host.Button.interactable, "미완료 공식 맵의 코드 전용 방 허용");
            visibility.Button.onClick.Invoke();
            Require(!host.Button.interactable && map.Button.interactable, "미완료 공개방 차단과 맵 변경 허용");
            Require(flow.RoomCreationEligibility(true).BlockReason == RoomCreationBlockReason.CurrentRevisionNotCompleted,
                "UI가 공개방 자격 코어를 사용");
            await flow.HostOnlineLobbyAsync(true);
            Require(!flow.IsOnlineEntryPending && flow.Lobby == null, "UI를 우회한 미완료 공개방 요청도 네트워크 연결 전 차단");
            evidence.Add("미완료 공식 맵: 코드 전용 허용, 공개 UI·생성 요청 차단");

            Require(flow.TryPrepareRoomCreation(false, out var codeSelection, out _), "코드 전용 맵 스냅샷 생성");
            var blockedSelection = new QuantumRoomCreationSelection(true, codeSelection.LobbyMapId, codeSelection.Metadata,
                codeSelection.CompletionTarget, codeSelection.Snapshot, codeSelection.Preview);
            var matchmaking = new SteamLobbyMatchmaking();
            matchmaking.CreateLobby(4, blockedSelection);
            Require(!matchmaking.IsPending, "Steam API 직전 공개방 자격 재검사");
            Require(MapCompletionProgress.TryRecord(codeSelection.CompletionTarget), "격리된 현재 리비전 완료 저장");
            Require(host.Button.interactable, "완료 이벤트 직후 공개방 UI 갱신");
            Require(flow.TryPrepareRoomCreation(true, out var publicSelection, out _), "현재 리비전 완료 공개방 허용");
            Require(publicSelection.Evaluate(4).CanCreate, "생성 스냅샷 재검사 통과");
            evidence.Add("현재 리비전 완료 이벤트로 UI 갱신, Steam 경계 재검사");

            CheckMapLock(publicSelection);
            evidence.Add("공개방 맵 고정·코드 전용 방 맵 변경 유지");
            var revision = new SerializedObject(stage);
            int originalRevision = revision.FindProperty("completionRevision").intValue;
            bool wasStageDirty = EditorUtility.IsDirty(stage);
            try
            {
                revision.FindProperty("completionRevision").intValue = stage.CompletionRevision + 1;
                revision.ApplyModifiedPropertiesWithoutUndo();
                Require(!flow.RoomCreationEligibility(true).CanCreate, "과거 리비전 완료로 새 공개방 생성 불가");
            }
            finally
            {
                revision.Update();
                revision.FindProperty("completionRevision").intValue = originalRevision;
                revision.ApplyModifiedPropertiesWithoutUndo();
                if (!wasStageDirty) EditorUtility.ClearDirty(stage);
            }
            evidence.Add("공식 맵 리비전 변경 시 이전 완료 자격 무효");

            var data = MapDataRepository.FromJson(Resources.Load<TextAsset>("FlipFriendsCustomMap").text);
            data.mapId = Guid.NewGuid().ToString("N");
            data.mapName = "PublicRoomCreationCheck";
            data.minimumPlayersToClear = 3;
            Require(MapDataRepository.TryCreate(data, false, out _), "격리된 저장 맵 생성");
            var saved = flow.GetSavedMapEntries().Single();
            Require(flow.TrySelectSavedMap(saved, out _), "저장 맵 확정");
            Require(!host.Button.interactable, "저장 맵 미완료 공개 UI 차단");
            Require(flow.TryPrepareRoomCreation(false, out codeSelection, out _), "저장 맵 코드 전용 허용");
            Require(codeSelection.Evaluate(2).BlockReason == RoomCreationBlockReason.InsufficientCapacity,
                "저장 맵 최소 인원과 방 정원 검증");
            Require(MapCompletionProgress.TryRecord(codeSelection.CompletionTarget), "저장 맵 현재 해시 완료");
            Require(host.Button.interactable && flow.TryPrepareRoomCreation(true, out publicSelection, out _),
                "저장 맵 현재 해시 공개방 허용");
            data.authorName += " changed";
            Require(MapDataRepository.TryUpdate(saved.FileName, data, out _), "선택 뒤 파일 내용 변경");
            Require(!flow.TryPrepareRoomCreation(true, out _, out _), "선택 뒤 변경된 저장 맵으로 생성 거부");
            Require(flow.TrySelectSavedMap(flow.GetSavedMapEntries().Single(), out _), "변경된 맵 재선택");
            Require(!host.Button.interactable, "변경된 콘텐츠 해시에 이전 완료 기록 적용 불가");
            evidence.Add("저장 맵 최소 인원·해시 완료 자격·선택 뒤 파일 변경 차단");

            string unavailable = Path.Combine(directory, "Unsupported");
            Directory.CreateDirectory(unavailable);
            File.WriteAllText(Path.Combine(unavailable, "map-completions.json"), "{\"schemaVersion\":999,\"completions\":[]}");
            repositoryField.SetValue(null, new MapCompletionRepository(unavailable));
            flow.RefreshLobby();
            Require(flow.RoomCreationEligibility(true).BlockReason == RoomCreationBlockReason.CompletionStatusUnavailable,
                "읽을 수 없는 완료 기록으로 공개방 생성 차단");
            visibility.Button.onClick.Invoke();
            Require(host.Button.interactable, "완료 기록 확인 불가에서도 코드 전용 방 허용");
            evidence.Add("미지원 완료 기록 공개방 차단·코드 전용 방 유지");
            Status = "통과: " + string.Join(" / ", evidence);
        }
        catch (Exception error)
        {
            Status = "실패: " + error;
            Debug.LogException(error);
        }
        finally
        {
            repositoryField.SetValue(null, previousRepository);
            mapsDirectoryProperty.SetValue(null, previousMaps);
            if (flow != null && !flow.IsBusy && flow.Lobby == null)
            {
                typeof(QuantumGameFlow).GetProperty("SelectedMap").SetValue(flow, previousSelection);
                typeof(QuantumGameFlow).GetProperty("SavedMapName").SetValue(flow, previousSavedName);
                foreach (var pair in selectionFields) pair.Key.SetValue(flow, pair.Value);
                flow.ReportLobby(previousMessage);
            }
            if (entry != null) visibilityField.SetValue(entry, previousPublic);
            flow?.RefreshLobby();
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/QuantumRoomCreationChecks.txt", Status);
        }
    }

    private static void CheckMapLock(QuantumRoomCreationSelection selection)
    {
        var game = new GameStub();
        var endpoint = new EndpointStub();
        var publicLobby = new QuantumLobby(endpoint, game, isDevelopment: true, isPublicRoom: true);
        publicLobby.Tick();
        Require(publicLobby.Select(selection.LobbyMapId, selection.Metadata.DisplayName), "공개방 최초 맵 확정");
        Require(!publicLobby.Select("other", "other") && publicLobby.MapId == selection.LobbyMapId,
            "하위 로비 API에서도 공개방 맵 변경 거부");
        var codeLobby = new QuantumLobby(new EndpointStub(), game, isDevelopment: true);
        codeLobby.Tick();
        Require(codeLobby.Select(selection.LobbyMapId, "first") && codeLobby.Select("other", "other"),
            "코드 전용 방은 맵 변경 허용");
    }

    private static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private sealed class EndpointStub : IQuantumLobby
    {
        private string state;
        public string LocalId => "host";
        public string OwnerId => "host";
        public string[] Members => new[] { "host" };
        public string Code => "test";
        public string MemberName(string member) => member;
        public string ReadState() => state;
        public bool WriteState(string value) { state = value; return true; }
        public string ReadReady(string member) => null;
        public void WriteReady(string value) { }
        public bool SetJoinable(bool value) => true;
        public void Leave() { }
        public void Invite() { }
    }

    private sealed class GameStub : IQuantumLobbyGame
    {
        public QuantumGameState State => QuantumGameState.Ready;
        public bool IsBusy => false;
        public string Message => string.Empty;
        public bool CheckLobbyRelease() => false;
        public int LobbyMapMinimum(string map) => 1;
        public void ReportLobby(string message) { }
        public void RefreshLobby() { }
        public void DetachLobby(QuantumLobby lobby) { }
        public Task StartLobbyAsync(QuantumLobbyState start, string localId, bool isOwner,
            MapSessionSnapshot source, bool isDevelopment, Action<string> regionReady) => Task.CompletedTask;
        public Task ReturnFromLobbyAsync(string message) => Task.CompletedTask;
    }
}
