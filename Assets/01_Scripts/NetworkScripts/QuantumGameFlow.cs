using System;
using System.Collections.Generic;
using System.Linq;
#if UNITY_EDITOR || UNITY_ASSERTIONS
using System.Threading;
#endif
using System.Threading.Tasks;
using FlipFriends.Maps;
using Photon.Realtime;
using Quantum;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

namespace FlipFriends.Network
{
    public enum QuantumGameState { Ready, Starting, Playing, Stopping, Failed }

    public sealed class QuantumGameFlow : MonoBehaviour, IQuantumLobbyGame
    {
        public const string PlayScene = "QuantumPlay";
        [SerializeField] private QuantumCustomMapAsset[] supportedMaps;
        [SerializeField] private uint steamAppId;
        [SerializeField] private string releasePhotonAppId;
        public static QuantumGameFlow Instance { get; private set; }
        public QuantumGameState State { get; private set; }
        public bool IsBusy => State == QuantumGameState.Starting || State == QuantumGameState.Playing || State == QuantumGameState.Stopping;
        private bool isMapSelectionMessage;
        internal int MessageVersion { get; private set; }
        internal string LocalizedMessage => isMapSelectionMessage
            ? GameLanguage.Source("선택: {0}", LocalizedSelectedMapName)
            : GameLanguage.Source(Message);
        public string Message { get; private set; } = "맵과 참가 인원을 선택하고 장치 배정을 확인하세요.";
        public QuantumCustomMapAsset[] SupportedMaps => supportedMaps;
        // 공식 스테이지는 기존 사용례 뒤의 선택 번호를 쓴다. 기존 사용례 번호(0~5)는 바꾸지 않는다.
        public IReadOnlyList<QuantumOfficialStageAsset> OfficialStages { get; private set; } = Array.Empty<QuantumOfficialStageAsset>();
        public int MapCount => supportedMaps.Length + OfficialStages.Count;
        public int OfficialMapIndex(int stage) => supportedMaps.Length + stage;
        public IQuantumMapContent SelectedContent => SelectedMap < 0 ? null
            : SelectedMap < supportedMaps.Length ? supportedMaps[SelectedMap] : OfficialStages[SelectedMap - supportedMaps.Length];
        public string SavedMapName { get; private set; }
        private string savedFileName;
        private string savedContentHash;
        private int savedMinimumPlayers = 1;
        private string savedMapId;
        private string catalogCursor;
        private MapEditorPalette SavedMapPalette => supportedMaps.FirstOrDefault(map => map != null && map.Palette != null)?.Palette;
        private const string SavedRoomPrefix = "ff-saved-";
        private const string SteamInviteArgument = "+ffquantum";
        private string hostRoomCode;
        private string pendingSteamInvite;
        private Callback<GameRichPresenceJoinRequested_t> steamInvite;
        public bool CanInviteSavedMapFriends => State == QuantumGameState.Starting && hostRoomCode != null;
        public bool HasSteamInvite => pendingSteamInvite != null;
        public bool HasRejectedSavedMap { get; private set; }
        public int SelectedMap { get; private set; } = -1;
        private readonly List<LocalInputDeviceKind> localSlots = new()
        {
            LocalInputDeviceKind.Keyboard1
        };
        private readonly Gamepad[] localGamepads = new Gamepad[QuantumGameContent.MaxPlayers];
        private string selectedMapPreview;
        public IReadOnlyList<LocalInputDeviceKind> LocalSlots => localSlots;
        public int PlayerCount => localSlots.Count;
        public int KeyboardSlots => localSlots.Count(QuantumPlayerInput.IsKeyboardKind);
        public bool CanAddLocalSlot => !IsBusy && localSlots.Count < QuantumGameContent.MaxPlayers;
        public bool CanRemoveLocalSlot => !IsBusy && localSlots.Count > 1;
        public bool HasLocalDevices => localSlots.Count > 0 && Enumerable.Range(0, localSlots.Count).All(IsLocalSlotConnected);
        internal bool HasSelectedPlayableMap => !HasRejectedSavedMap && (SavedMapName != null || SelectedContent != null);
        internal int SelectedMapMinimumPlayers => SavedMapName != null ? savedMinimumPlayers : SelectedContent?.MinimumPlayers ?? 1;
        internal string SelectedMapDisplayName => HasRejectedSavedMap ? "선택할 수 없음" : SavedMapName ?? SelectedContent?.DisplayName ?? "선택 안 함";
        internal string LocalizedSelectedMapName => HasRejectedSavedMap ? GameLanguage.Source("선택할 수 없음")
            : SavedMapName ?? (SelectedContent is QuantumOfficialStageAsset stage ? LocalizedStageName(stage)
                : GameLanguage.Source(SelectedContent?.DisplayName ?? "선택 안 함"));

        internal Texture2D SelectedScreenshot => SavedMapName == null ? Screenshot(SelectedContent as QuantumOfficialStageAsset) : null;
        internal Texture2D LobbyScreenshot => Lobby?.MapId is string id ? Screenshot(FindLobbyStage(id)) : null;
        internal static Texture2D Screenshot(QuantumOfficialStageAsset stage) =>
            stage == null ? null : Resources.Load<Texture2D>($"OfficialStages/{stage.StageId}/Preview");

        internal string LocalizedLobbyMapName => Lobby?.MapId is string id && FindLobbyStage(id) is { } stage
            ? LocalizedStageName(stage) : Lobby?.MapName;

        internal string LocalizedStageName(QuantumOfficialStageAsset stage) =>
            GameLanguage.Lookup("stage." + stage.StageId, stage.DisplayName);

        internal string SelectedMapSourceLabel => !HasSelectedPlayableMap ? "미선택" : SavedMapName != null ? "저장 맵" : "공식 맵";
        internal string SelectedMapPreview => selectedMapPreview ??= ComputeSelectedMapPreview();
        public QuantumGameSession Session { get; private set; }
        public QuantumMapConversion Content { get; private set; }
        // 메뉴 선택(SelectedContent)은 테스트 플레이·저장 맵·로비 맵 중에도 남아 있으므로, 표시용 원본 타일맵은 실제로 시작한 공식 맵만 따른다.
        public QuantumOfficialStageAsset RunningOfficialStage { get; private set; }
        public event Action Changed;
        private bool isDestroyed;
        private bool isSceneTransition;
        private Task operation;
        private Task returning;
        private string editorReturnScene;
        internal bool IsEditorTest => !string.IsNullOrEmpty(editorReturnScene);
        internal QuantumLobby Lobby { get; private set; }
        internal bool HasPendingOnlineScreen { get; private set; }
        private double nextLobbyPoll;
        private double nextWaitingRetry;
        private string waitingRoom;
        private QuantumGameSession waitingSession;
        private Task waitingStart;
        private bool? previousRunInBackground;
        internal QuantumGameSession WaitingSession => waitingSession;
        internal string WaitingMessage { get; private set; }

#if UNITY_EDITOR || UNITY_ASSERTIONS
        private CancellationTokenSource developmentLobbyRequest;
#if UNITY_EDITOR
        internal static bool UseDevelopmentLobby => true;
#else
        internal static bool UseDevelopmentLobby => Debug.isDebugBuild;
#endif
        internal bool IsDevelopmentLobbyPending => developmentLobbyRequest != null;

        internal async Task OpenDevelopmentLobbyAsync(string input = null, QuantumRoomCreationSelection creation = null)
        {
            if (!UseDevelopmentLobby || IsBusy || Lobby != null || IsDevelopmentLobbyPending) return;
            string code = null;
            if (input != null && !QuantumDevelopmentLobby.TryParseCode(input, out code))
            {
                ReportLobby("DEV-ASIA-로 시작하는 개발 방 코드를 확인하세요.");
                return;
            }

            using var request = new CancellationTokenSource();
            developmentLobbyRequest = request;
            ReportLobby(input == null ? "개발 Photon 방을 만드는 중…" : "개발 Photon 방에 참가하는 중…");
            try
            {
                var transport = await QuantumDevelopmentLobby.ConnectAsync(code, request.Token);
                if (isDestroyed || request.IsCancellationRequested) transport.Leave();
                else if (creation != null && !creation.Evaluate(QuantumGameContent.MaxPlayers).CanCreate)
                {
                    transport.Leave();
                    ReportLobby(QuantumRoomCreationSelection.BlockMessage(creation.Evaluate(QuantumGameContent.MaxPlayers).BlockReason));
                }
                else AttachLobby(transport, isDevelopment: true, creation: creation);
            }
            catch (Exception) when (request.IsCancellationRequested)
            {
                if (!isDestroyed) ReportLobby("개발 방 연결을 취소했습니다.");
            }
            catch (Exception error)
            {
                Debug.LogWarning($"개발 Photon 방 연결 실패: {error}", this);
                if (!isDestroyed) ReportLobby("개발 방에 연결하지 못했습니다. 방 코드와 연결을 확인한 뒤 다시 시도하세요.");
            }
            finally
            {
                developmentLobbyRequest = null;
                if (!isDestroyed) RefreshLobby();
            }
        }

        internal void CancelDevelopmentLobbyRequest() => developmentLobbyRequest?.Cancel();
#else
        internal static bool UseDevelopmentLobby => false;
        internal bool IsDevelopmentLobbyPending => false;
#endif

        internal bool IsOnlineEntryPending => IsBusy || IsDevelopmentLobbyPending ||
            SteamLobbyService.Current?.IsLobbyRequestPending == true;

        internal Task HostOnlineLobbyAsync(bool isPublicRoom = false)
        {
            if (IsOnlineEntryPending || Lobby != null) return Task.CompletedTask;
            if (!TryPrepareRoomCreation(isPublicRoom, out var creation, out string reason))
            {
                ReportLobby(reason);
                return Task.CompletedTask;
            }
#if UNITY_EDITOR || UNITY_ASSERTIONS
            if (UseDevelopmentLobby) return OpenDevelopmentLobbyAsync(creation: creation);
#endif
            SteamLobbyService.Instance.HostQuantumLobby(QuantumGameContent.MaxPlayers, creation);
            return Task.CompletedTask;
        }

        internal RoomCreationEligibility RoomCreationEligibility(bool isPublicRoom)
        {
            return TryDescribeRoomMap(out var metadata, out var target)
                ? RoomCreationRules.Evaluate(isPublicRoom, QuantumGameContent.MaxPlayers, metadata, target,
                    MapCompletionProgress.GetVerificationState(target))
                : global::RoomCreationEligibility.Blocked(RoomCreationBlockReason.InvalidMapSelection);
        }

        internal bool IsCompletionRequiredForPublicRoom => !TryDescribeRoomMap(out var metadata, out _) ||
            RoomCreationRules.RequiresCompletionForPublicRoom(metadata.MapKey.Kind);

        private bool TryDescribeRoomMap(out LobbyMapMetadata metadata, out MapCompletionTarget target)
        {
            metadata = null;
            target = default;
            if (!HasSelectedPlayableMap) return false;
            if (SavedMapName != null)
                return MapCompletionTarget.TryCreateCustom(savedMapId, savedContentHash, out target) &&
                    LobbyMapMetadata.TryCreate(RoomMapPolicy.CustomOnly, LobbyMapKind.Custom, savedMapId,
                        SavedMapName, string.Empty, MapData.CurrentVersion, savedMinimumPlayers, out metadata);
            if (SelectedContent is not QuantumOfficialStageAsset stage || !IsPlayerStage(stage)) return false;
            string id = "official." + stage.StageId;
            return MapCompletionTarget.TryCreateOfficial(id, stage.CompletionRevision, out target) &&
                LobbyMapMetadata.TryCreate(RoomMapPolicy.OfficialOnly, LobbyMapKind.Official, id,
                    stage.DisplayName, "Flip Friends", stage.CompletionRevision.ToString(), stage.MinimumPlayers, out metadata);
        }

        internal bool TryPrepareRoomCreation(bool isPublicRoom, out QuantumRoomCreationSelection creation, out string reason)
        {
            creation = null;
            reason = null;
            var eligibility = RoomCreationEligibility(isPublicRoom);
            if (!eligibility.CanCreate)
            {
                reason = QuantumRoomCreationSelection.BlockMessage(eligibility.BlockReason);
                return false;
            }
            try
            {
                TryDescribeRoomMap(out var metadata, out var target);
                MapSessionSnapshot snapshot = null;
                string map;
                string preview;
                if (SavedMapName != null)
                {
                    var entry = GetSavedMapEntries().FirstOrDefault(item => item.FileName == savedFileName);
                    snapshot = ReadSavedMap(entry, SavedMapPalette, out var conversion);
                    if (snapshot.ContentHash != savedContentHash || snapshot.MapId != savedMapId)
                        throw new InvalidOperationException("저장 맵이 변경되었습니다. 맵 선택에서 다시 확정하세요.");
                    map = "saved:" + snapshot.ContentHash;
                    preview = QuantumLobbyPreview.Encode(conversion);
                }
                else
                {
                    var stage = (QuantumOfficialStageAsset)SelectedContent;
                    map = "official:" + stage.StageId;
                    preview = QuantumLobbyPreview.Encode(stage.ValidateAndApply(new RuntimeConfig()));
                }
                creation = new QuantumRoomCreationSelection(isPublicRoom, map, metadata, target, snapshot, preview);
                return true;
            }
            catch (InvalidOperationException error)
            {
                Debug.LogWarning(error.Message, this);
                reason = error.Message;
                return false;
            }
        }

        internal Task JoinOnlineLobbyAsync(string code, bool fromInvite = false)
        {
            if (IsOnlineEntryPending || Lobby != null) return Task.CompletedTask;
            if (fromInvite) return JoinSavedMapAsync(null);
            code = code.Trim();
#if UNITY_EDITOR || UNITY_ASSERTIONS
            if (UseDevelopmentLobby) return OpenDevelopmentLobbyAsync(code);
#endif
            if (code.Contains(':')) return JoinSavedMapAsync(code);
            if (code.Length == 8 && code.All(character => character >= '0' && character <= '9'))
                return SteamLobbyService.Instance.JoinQuantumLobbyByCodeAsync(code);
            ReportLobby("방 코드 숫자 8자리를 확인해 주세요.");
            return Task.CompletedTask;
        }

        internal void CancelOnlineEntryRequest()
        {
#if UNITY_EDITOR || UNITY_ASSERTIONS
            if (IsDevelopmentLobbyPending)
            {
                CancelDevelopmentLobbyRequest();
                ReportLobby("연결을 취소하는 중…");
                return;
            }
#endif
            if (SteamLobbyService.Current is { IsLobbyRequestPending: true } steam)
            {
                steam.CancelLobbyRequest();
                ReportLobby("방 요청을 취소했습니다.");
                return;
            }
            if (State == QuantumGameState.Starting && Lobby == null)
                _ = ReturnFromLobbyAsync("방 참가를 취소했습니다.");
        }

        internal void AttachLobby(IQuantumLobby transport, bool isDevelopment = false, Func<double> clock = null,
            QuantumRoomCreationSelection creation = null)
        {
            previousRunInBackground ??= Application.runInBackground;
            Application.runInBackground = true;
            Lobby = new QuantumLobby(transport, this, isDevelopment, clock, creation?.IsPublicRoom == true);
            ReportLobby(isDevelopment ? "개발 Photon 로비에 참가했습니다." : "Steam 로비에 참가했습니다.");
            Lobby.Tick();
            if (Lobby.IsOwner && Lobby.MapName == null)
            {
                if (creation != null)
                {
                    if (!Lobby.Select(creation.LobbyMapId, creation.Metadata.DisplayName, creation.Snapshot, creation.Preview))
                    {
                        Lobby.Leave("로비에 맵을 확정하지 못했습니다. 다시 시도하세요.");
                        ReportLobby("로비에 맵을 확정하지 못했습니다. 다시 시도하세요.");
                    }
                }
                else
                {
                    int map = SelectedContent is QuantumOfficialStageAsset stage && IsPlayerStage(stage)
                        ? SelectedMap : FirstPlayerStageIndex();
                    if (map >= 0) SelectMap(map);
                }
            }
            RequestOnlineScreen();
        }

        internal void DetachLobby(QuantumLobby lobby)
        {
            if (Lobby != lobby) return;
            Lobby = null;
            RestoreRunInBackground();
            RequestOnlineScreen();
        }

        private void RestoreRunInBackground()
        {
            if (previousRunInBackground is not bool wasRunning) return;
            Application.runInBackground = wasRunning;
            previousRunInBackground = null;
        }

        private void RequestOnlineScreen()
        {
            HasPendingOnlineScreen = true;
            if (SceneManager.GetActiveScene().name == "Main")
                FindAnyObjectByType<ScreenNavigator>()?.OpenPendingOnlineScreen(this);
        }

        internal void AcknowledgeOnlineScreen() => HasPendingOnlineScreen = false;

        private void Update()
        {
            if (Lobby == null || Time.realtimeSinceStartupAsDouble < nextLobbyPoll) return;
            nextLobbyPoll = Time.realtimeSinceStartupAsDouble + 0.1;
            Lobby.Tick();
            UpdateWaitingRoom();
        }

        private void UpdateWaitingRoom()
        {
            var lobby = Lobby;
            string room = lobby?.WaitingRoom;
            if (SceneManager.GetActiveScene().name != "Main") room = null;
            if (waitingSession != null && (waitingRoom != room ||
                (waitingStart.IsCompleted && (waitingSession.Runner?.IsRunning != true || waitingSession.Client?.InRoom != true))))
            {
                _ = StopWaitingRoomAsync();
                return;
            }
            if (waitingSession != null || room == null || Time.realtimeSinceStartupAsDouble < nextWaitingRetry) return;
            if (!lobby.IsDevelopment && !lobby.IsOwner && string.IsNullOrEmpty(lobby.WaitingRegion)) return;
            if (!lobby.IsDevelopment && !CheckLobbyRelease())
            {
                nextWaitingRetry = Time.realtimeSinceStartupAsDouble + 5;
                return;
            }
            waitingRoom = room;
            waitingSession = new QuantumGameSession { KeyboardCount = 1, IsInputEnabled = false };
            waitingStart = EnterWaitingRoomAsync(waitingSession, lobby, room);
        }

        private async Task EnterWaitingRoomAsync(QuantumGameSession session, QuantumLobby lobby, string room)
        {
            WaitingMessage = "대기실 연결 중…";
            try
            {
                var settings = new AppSettings(PhotonServerSettings.Global.AppSettings) { AppIdQuantum = releasePhotonAppId };
                await session.StartWaitingRoomAsync(settings, steamAppId, "ff-wait-" + room, lobby.WaitingRegion,
                    lobby.LocalId, lobby.IsOwner, lobby.IsDevelopment, region => lobby.PublishWaitingRegion(room, region));
                WaitingMessage = null;
            }
            catch (Exception error)
            {
                if (Lobby != lobby || lobby.WaitingRoom != room) return;
                WaitingMessage = "대기실 연결이 끊겼습니다. 다시 연결하는 중…";
                Debug.LogWarning("[Quantum] 대기실 연결 실패: " + error.GetType().Name, this);
            }
        }

        private async Task StopWaitingRoomAsync()
        {
            var session = waitingSession;
            if (session == null) return;
            try { await session.StopAsync(); }
            catch (Exception error) { Debug.LogException(error, this); }
            finally
            {
                if (waitingSession == session)
                {
                    waitingSession = null;
                    waitingStart = null;
                    waitingRoom = null;
                    nextWaitingRetry = Time.realtimeSinceStartupAsDouble + 1;
                }
            }
        }

        bool IQuantumLobbyGame.CheckLobbyRelease() => CheckLobbyRelease();
        int IQuantumLobbyGame.LobbyMapMinimum(string map) => LobbyMapMinimum(map);
        void IQuantumLobbyGame.ReportLobby(string message) => ReportLobby(message);
        void IQuantumLobbyGame.RefreshLobby() => RefreshLobby();
        void IQuantumLobbyGame.DetachLobby(QuantumLobby lobby) => DetachLobby(lobby);
        Task IQuantumLobbyGame.ReturnFromLobbyAsync(string message) => ReturnFromLobbyAsync(message);
        Task IQuantumLobbyGame.StartLobbyAsync(QuantumLobbyState start, string localId, bool isOwner, MapSessionSnapshot source,
            bool isDevelopment, Action<string> regionReady) => StartLobbyAsync(start, localId, isOwner, source, isDevelopment, regionReady);

        internal void RefreshLobby() => Changed?.Invoke();

        internal void ReportLobby(string message)
        {
            Message = message;
            MessageVersion++;
            isMapSelectionMessage = false;
            RefreshLobby();
        }

        internal void ShowLobbyNotice(string message)
        {
            if (IsBusy) return;
            ReportLobby(message);
            RequestOnlineScreen();
        }

        internal bool CheckLobbyRelease()
        {
            if (UseDevelopmentLobby) return false;
            string reason = !QuantumGameSession.IsReleaseApp(releasePhotonAppId) || steamAppId == 0 || steamAppId == 480
                ? "출시 Steam 앱과 별도 출시 Photon 소유권 인증 설정이 필요합니다."
                : !SteamManager.Initialized || !SteamUser.BLoggedOn() || SteamUtils.GetAppID().m_AppId != steamAppId
                    ? "Steam 로그인과 출시 앱 실행 상태를 확인하세요."
                    : null;
            if (reason == null) return true;
            if (!IsBusy) SetState(QuantumGameState.Failed, reason);
            return false;
        }

        private QuantumOfficialStageAsset FindLobbyStage(string map) =>
            OfficialStages.FirstOrDefault(stage => "official:" + stage.StageId == map);

        internal int LobbyMapMinimum(string map) => map.StartsWith("saved:", StringComparison.Ordinal)
            ? 1 : FindLobbyStage(map)?.MinimumPlayers ?? 0;

        internal Task StartLobbyAsync(QuantumLobbyState start, string localId, bool isOwner, MapSessionSnapshot source,
            bool isDevelopment, Action<string> regionReady)
        {
            if (IsBusy || (!isDevelopment && !CheckLobbyRelease())) return Task.CompletedTask;
            SetState(QuantumGameState.Starting, "Photon 인증 및 참가자 콘텐츠 검증 중…");
            return operation = StartCoreAsync(true, lobbyStart: start, lobbySource: source,
                lobbyLocalId: localId, isLobbyOwner: isOwner, isDevelopment: isDevelopment, regionReady: regionReady);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            LoadMaps();
            SelectedMap = FirstPlayerStageIndex();
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
            RefreshLocalGamepads();
            InputSystem.onDeviceChange += OnLocalDeviceChange;
            Application.runInBackground = true;
        }

        private void LoadMaps()
        {
            // 체험판에는 사용례 맵과 저장 맵 팔레트가 없다. 공식 목록만 읽는다.
            if (DemoBuild.IsActive) supportedMaps = Array.Empty<QuantumCustomMapAsset>();
            else AddUsageMaps();
            try { OfficialStages = QuantumOfficialStageCatalog.LoadStages(); }
            catch (InvalidOperationException error) { Debug.LogException(error, this); }
        }

        private void AddUsageMaps()
        {
            var interactionMap = Resources.Load<QuantumCustomMapAsset>("FlipFriendsInteractionMapManifest");
            if (interactionMap != null && !supportedMaps.Contains(interactionMap)) supportedMaps = supportedMaps.Concat(new[] { interactionMap }).ToArray();
            var respawnMap = Resources.Load<QuantumCustomMapAsset>("FlipFriendsRespawnMapManifest");
            if (respawnMap != null && !supportedMaps.Contains(respawnMap)) supportedMaps = supportedMaps.Concat(new[] { respawnMap }).ToArray();
            var deviceMap = Resources.Load<QuantumCustomMapAsset>("FlipFriendsDeviceMapManifest");
            if (deviceMap != null && !supportedMaps.Contains(deviceMap)) supportedMaps = supportedMaps.Concat(new[] { deviceMap }).ToArray();
            var tilemap = Resources.Load<QuantumCustomMapAsset>("FlipFriendsTilemapMapManifest");
            if (tilemap != null && !supportedMaps.Contains(tilemap)) supportedMaps = supportedMaps.Concat(new[] { tilemap }).ToArray();
        }

        private void Start()
        {
            if (UseDevelopmentLobby || !QuantumGameSession.IsReleaseApp(releasePhotonAppId) || steamAppId == 0 || steamAppId == 480 ||
                !SteamManager.Initialized || SteamUtils.GetAppID().m_AppId != steamAppId) return;

            steamInvite = Callback<GameRichPresenceJoinRequested_t>.Create(invite =>
            {
                string prefix = SteamInviteArgument + " ";
                if (invite.m_rgchConnect.StartsWith(prefix, StringComparison.Ordinal))
                    QueueSteamInvite(invite.m_rgchConnect.Substring(prefix.Length));
            });

            var args = Environment.GetCommandLineArgs();
            int argument = Array.IndexOf(args, SteamInviteArgument);
            if (argument >= 0 && argument + 1 < args.Length) QueueSteamInvite(args[argument + 1]);
        }

        private void QueueSteamInvite(string code)
        {
            if (IsBusy || !TryParseRoomCode(code, out _, out _)) return;
            pendingSteamInvite = code;
            SetState(QuantumGameState.Ready, "Steam 초대가 도착했습니다. 준비 화면에서 참가할 수 있습니다.");
            RequestOnlineScreen();
        }

        public void InviteSavedMapFriends()
        {
            if (!CanInviteSavedMapFriends) return;
            if (!SteamManager.Initialized || !SteamUtils.IsOverlayEnabled())
            {
                SetState(QuantumGameState.Starting, "Steam 오버레이를 사용할 수 없습니다. 복사된 방 코드를 전달하세요.");
                return;
            }
            SteamFriends.ActivateGameOverlayInviteDialogConnectString(SteamInviteArgument + " " + hostRoomCode);
        }

        internal static bool IsPlayerStage(QuantumOfficialStageAsset stage) =>
            !string.IsNullOrEmpty(stage?.StageId) && !stage.StageId.EndsWith("-test", StringComparison.Ordinal);

        private int FirstPlayerStageIndex()
        {
            for (int i = 0; i < OfficialStages.Count; i++)
                if (IsPlayerStage(OfficialStages[i])) return OfficialMapIndex(i);
            return -1;
        }

        public void SelectMap(int index)
        {
            if (!TrySelectMap(index, out string error) && error != null)
                SetState(QuantumGameState.Failed, error);
        }

        internal bool CanChooseMap => !IsBusy && !IsOnlineEntryPending &&
            (Lobby == null || Lobby.IsOwner && !Lobby.IsLocked && !Lobby.IsPublicRoom);

        internal bool TrySelectMap(int index, out string error)
        {
            error = null;
            if (!CanChooseMap || index < 0 || index >= MapCount || Lobby != null && index < supportedMaps.Length)
                return false;

            string encodedPreview = null;
            if (index >= supportedMaps.Length)
            {
                var stage = OfficialStages[index - supportedMaps.Length];
                try
                {
                    var conversion = stage.ValidateAndApply(new RuntimeConfig());
                    encodedPreview = QuantumLobbyPreview.Encode(conversion);
                    if (Lobby != null && !Lobby.Select("official:" + stage.StageId, stage.DisplayName,
                        preview: encodedPreview))
                    {
                        error = "로비에 맵을 확정하지 못했습니다. 다시 시도하세요.";
                        return false;
                    }
                }
                catch (InvalidOperationException exception)
                {
                    Debug.LogWarning(exception.Message, this);
                    error = exception.Message;
                    return false;
                }
            }
            ClearSavedSelection();
            SelectedMap = index;
            selectedMapPreview = encodedPreview;
            SetState(QuantumGameState.Ready, "선택: " + SelectedContent.DisplayName, isMapSelection: true);
            return true;
        }

        internal string SelectedSavedFileName => savedFileName;

        internal IReadOnlyList<SavedMapListEntry> GetSavedMapEntries() =>
            SavedMapPalette is { } palette ? new SavedMapCatalog(palette).GetEntries() : Array.Empty<SavedMapListEntry>();

        internal string PreviewSavedMap(SavedMapListEntry entry)
        {
            ReadSavedMap(entry, SavedMapPalette, out var conversion);
            return QuantumLobbyPreview.Encode(conversion);
        }

        internal bool TrySelectSavedMap(SavedMapListEntry expected, out string error)
        {
            error = null;
            if (!CanChooseMap) return false;
            try
            {
                var current = GetSavedMapEntries().FirstOrDefault(entry => entry.FileName == expected.FileName);
                if (current?.CanSelect == true && !string.Equals(current.Json, expected.Json, StringComparison.Ordinal))
                    throw new InvalidOperationException("저장 맵이 변경되었습니다. 목록을 다시 열어 확인하세요.");
                CommitSavedMap(current);
                return true;
            }
            catch (InvalidOperationException exception)
            {
                Debug.LogWarning(exception.Message, this);
                error = exception.Message;
                return false;
            }
        }

        private void CommitSavedMap(SavedMapListEntry entry)
        {
            var snapshot = ReadSavedMap(entry, SavedMapPalette, out var conversion);
            string encodedPreview = QuantumLobbyPreview.Encode(conversion);
            if (Lobby != null && !Lobby.Select("saved:" + snapshot.ContentHash, entry.MapName, snapshot,
                encodedPreview))
                throw new InvalidOperationException("로비에 맵을 확정하지 못했습니다. 다시 시도하세요.");
            HasRejectedSavedMap = false;
            savedFileName = entry.FileName;
            savedContentHash = snapshot.ContentHash;
            savedMinimumPlayers = entry.MinimumPlayersToClear;
            savedMapId = snapshot.MapId;
            SavedMapName = entry.MapName;
            selectedMapPreview = encodedPreview;
            SetState(QuantumGameState.Ready, "선택: " + SavedMapName, isMapSelection: true);
        }

        public void SelectNextSavedMap()
        {
            if (!CanChooseMap) return;
            try
            {
                var palette = SavedMapPalette;
                if (palette == null) throw new InvalidOperationException("맵 에디터 팔레트가 연결되지 않았습니다.");
                var entries = new SavedMapCatalog(palette).GetEntries();
                if (entries.Count == 0) throw new InvalidOperationException("저장된 커스텀 맵이 없습니다.");
                int current = entries.ToList().FindIndex(entry => entry.FileName == catalogCursor);
                var selected = entries[(current + 1) % entries.Count];
                catalogCursor = selected.FileName;
                CommitSavedMap(selected);
            }
            catch (InvalidOperationException error)
            {
                Lobby?.Select(null, null);
                HasRejectedSavedMap = true;
                savedFileName = null;
                savedContentHash = null;
                SavedMapName = null;
                Debug.LogWarning(error.Message, this);
                SetState(QuantumGameState.Failed, error.Message);
            }
        }

        private static MapSessionSnapshot ReadSavedMap(SavedMapListEntry entry, MapEditorPalette palette,
            out QuantumMapConversion conversion)
        {
            if (entry == null) throw new InvalidOperationException("선택한 저장 맵을 찾을 수 없습니다.");
            if (!entry.CanSelect) throw new InvalidOperationException(entry.MapName + "\n" + entry.Message);
            if (!MapSessionSnapshot.TryCreate(0, entry.Json, MapSessionSnapshot.MaximumContentBytes, palette, out var snapshot, out string error))
                throw new InvalidOperationException(error);
            conversion = QuantumSavedMapTransfer.Validate(snapshot.MapId, snapshot.ContentHash, snapshot.Content, palette);
            return snapshot;
        }

        public Task JoinSavedMapAsync(string code)
        {
            if (Lobby != null) return Task.CompletedTask;
            if (IsBusy) return operation ?? Task.CompletedTask;
            if (!TryParseRoomCode(code ?? pendingSteamInvite, out string region, out var roomId))
            {
                SetState(QuantumGameState.Failed, "친구가 보낸 방 코드를 확인해 주세요.");
                return Task.CompletedTask;
            }
            pendingSteamInvite = null;
            ClearSavedSelection();
            SetState(QuantumGameState.Starting, "Steam 인증 및 친구 방 입장 중…");
            return operation = StartCoreAsync(true, joinRoom: SavedRoomPrefix + roomId.ToString("N"), joinRegion: region);
        }

        private static bool TryParseRoomCode(string code, out string region, out Guid roomId)
        {
            var parts = code?.Trim().Split(':');
            roomId = Guid.Empty;
            region = parts?.Length == 2 ? parts[0] : null;
            return region != null && region.Length >= 2 && region.Length <= 8 &&
                region.All(character => character >= 'a' && character <= 'z') &&
                Guid.TryParseExact(parts[1], "N", out roomId) && roomId != Guid.Empty;
        }

        public void ClearSavedSelection()
        {
            savedFileName = null;
            savedContentHash = null;
            SavedMapName = null;
            catalogCursor = null;
            HasRejectedSavedMap = false;
            selectedMapPreview = null;
        }

        private string ComputeSelectedMapPreview()
        {
            if (HasRejectedSavedMap || SavedMapName != null || SelectedContent == null) return null;
            try
            {
                var conversion = SelectedContent.ValidateAndApply(new RuntimeConfig());
                return QuantumLobbyPreview.Encode(conversion);
            }
            catch (InvalidOperationException error)
            {
                Debug.LogWarning("선택한 맵 미리보기를 생성하지 못했습니다: " + error.Message, this);
                return null;
            }
        }

        public bool IsLocalSlotConnected(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= localSlots.Count) return false;
            var kind = localSlots[slotIndex];
            return IsLocalDeviceConnected(kind);
        }

        internal Gamepad GetLocalGamepad(LocalInputDeviceKind kind)
        {
            int index = QuantumPlayerInput.GamepadSlotIndex(kind);
            return index >= 0 && index < localGamepads.Length ? localGamepads[index] : null;
        }

        private bool IsLocalDeviceConnected(LocalInputDeviceKind kind) =>
            QuantumPlayerInput.IsKeyboardKind(kind)
                ? Keyboard.current is { added: true, enabled: true }
                : QuantumPlayerInput.IsConnected(GetLocalGamepad(kind));

        private void OnLocalDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is not Gamepad && device is not Keyboard) return;
            if (device is Gamepad) RefreshLocalGamepads();
            Changed?.Invoke();
        }

        private void RefreshLocalGamepads()
        {
            // 연결 순서가 줄어들어도 배정된 패드의 자리를 당기지 않는다.
            foreach (var pad in Gamepad.all)
            {
                if (!QuantumPlayerInput.IsConnected(pad) || Array.IndexOf(localGamepads, pad) >= 0) continue;
                int index = Array.IndexOf(localGamepads, null);
                if (index < 0)
                {
                    for (int i = 0; i < localGamepads.Length; i++)
                    {
                        if (QuantumPlayerInput.IsConnected(localGamepads[i]) ||
                            localSlots.Contains(LocalInputDeviceKind.Gamepad1 + i)) continue;
                        index = i;
                        break;
                    }
                }
                if (index >= 0) localGamepads[index] = pad;
            }
        }

        internal bool TryJoinLocal(Gamepad pad)
        {
            if (!CanAddLocalSlot) return false;
            RefreshLocalGamepads();
            var kind = localSlots.Contains(LocalInputDeviceKind.Keyboard1)
                ? LocalInputDeviceKind.Keyboard2 : LocalInputDeviceKind.Keyboard1;
            if (pad != null)
            {
                int index = Array.IndexOf(localGamepads, pad);
                if (index < 0) return false;
                kind = LocalInputDeviceKind.Gamepad1 + index;
            }
            if (localSlots.Contains(kind) || !IsLocalDeviceConnected(kind)) return false;
            localSlots.Add(kind);
            Changed?.Invoke();
            return true;
        }

        public bool AddLocalSlot()
        {
            if (!CanAddLocalSlot) return false;
            var available = AllLocalDeviceKinds.Where(kind => !localSlots.Contains(kind))
                .OrderByDescending(IsLocalDeviceConnected);
            localSlots.Add(available.First());
            Changed?.Invoke();
            return true;
        }

        public bool RemoveLocalSlot(int slotIndex)
        {
            if (!CanRemoveLocalSlot || slotIndex < 0 || slotIndex >= localSlots.Count) return false;
            localSlots.RemoveAt(slotIndex);
            RefreshLocalGamepads();
            Changed?.Invoke();
            return true;
        }

        public bool CycleLocalSlotDevice(int slotIndex, int direction = 1)
        {
            if (IsBusy || slotIndex < 0 || slotIndex >= localSlots.Count) return false;
            int step = direction < 0 ? -1 : 1;
            int count = AllLocalDeviceKinds.Length;
            int start = Array.IndexOf(AllLocalDeviceKinds, localSlots[slotIndex]);
            for (int offset = 1; offset < count; offset++)
            {
                var candidate = AllLocalDeviceKinds[(start + offset * step + count) % count];
                if (SetLocalSlotDevice(slotIndex, candidate)) return true;
            }
            return false;
        }

        public bool SetLocalSlotDevice(int slotIndex, LocalInputDeviceKind kind)
        {
            if (IsBusy || slotIndex < 0 || slotIndex >= localSlots.Count ||
                Array.IndexOf(AllLocalDeviceKinds, kind) < 0 || localSlots.Contains(kind)) return false;
            localSlots[slotIndex] = kind;
            RefreshLocalGamepads();
            Changed?.Invoke();
            return true;
        }

        internal string GetOfflineStartBlockReason()
        {
            if (HasRejectedSavedMap) return GameLanguage.Source("선택한 맵을 불러올 수 없습니다.");
            if (!HasSelectedPlayableMap) return GameLanguage.Source("플레이할 맵을 선택하세요.");
            int minimum = SelectedMapMinimumPlayers;
            if (PlayerCount < minimum) return GameLanguage.Source("이 맵은 최소 {0}명이 필요합니다. (현재 {1}명)", minimum, PlayerCount);
            for (int i = 0; i < localSlots.Count; i++)
                if (!IsLocalSlotConnected(i))
                    return GameLanguage.Source("{0}P의 {1} 장치를 연결하거나 배정을 변경하세요.", i + 1, FormatLocalDeviceLabel(localSlots[i]));
            return null;
        }

        internal static string FormatLocalDeviceLabel(LocalInputDeviceKind kind) => kind switch
        {
            LocalInputDeviceKind.Keyboard1 => GameLanguage.Source("키보드 1P"),
            LocalInputDeviceKind.Keyboard2 => GameLanguage.Source("키보드 2P"),
            _ => GameLanguage.Source("패드 {0}", QuantumPlayerInput.GamepadSlotIndex(kind) + 1)
        };

        internal string FormatLocalDeviceHint(LocalInputDeviceKind kind, bool isConnected)
        {
            if (kind == LocalInputDeviceKind.Keyboard1)
            {
                if (!isConnected) return GameLanguage.Source("키보드 연결 안 됨");
                if (localSlots.Contains(LocalInputDeviceKind.Keyboard2))
                    return Player1SharedKeyboardBindings.FormatDeviceSummary();
                using var input = new QuantumPlayerInput(1, 1);
                var keys = input.GetPlayHints(0);
                return GameLanguage.Get("play1.intro", keys.Move, keys.Jump);
            }
            if (kind == LocalInputDeviceKind.Keyboard2)
                return isConnected ? Player2KeyboardBindings.FormatDeviceSummary() : GameLanguage.Source("키보드 연결 안 됨");
            if (!isConnected) return GameLanguage.Source("장치가 분리됨 — 재연결 또는 제거");
            string displayName = GetLocalGamepad(kind)?.displayName;
            return string.IsNullOrWhiteSpace(displayName) ? GameLanguage.Source("연결됨") : GameLanguage.Source("연결됨 ({0})", displayName);
        }

        private static readonly LocalInputDeviceKind[] AllLocalDeviceKinds =
        {
            LocalInputDeviceKind.Keyboard1,
            LocalInputDeviceKind.Keyboard2,
            LocalInputDeviceKind.Gamepad1,
            LocalInputDeviceKind.Gamepad2,
            LocalInputDeviceKind.Gamepad3,
            LocalInputDeviceKind.Gamepad4
        };

        public void CycleParticipants()
        {
            if (State == QuantumGameState.Starting || State == QuantumGameState.Playing || State == QuantumGameState.Stopping) return;
            int nextCount = PlayerCount;
            int nextKeyboards = KeyboardSlots;
            if (nextKeyboards > 0) nextKeyboards--;
            else
            {
                nextCount = nextCount % QuantumGameContent.MaxPlayers + 1;
                nextKeyboards = Math.Min(2, nextCount);
            }
            localSlots.Clear();
            int padIndex = 0;
            for (int i = 0; i < nextCount; i++)
            {
                if (i < nextKeyboards && i == 0) localSlots.Add(LocalInputDeviceKind.Keyboard1);
                else if (i < nextKeyboards && i == 1) localSlots.Add(LocalInputDeviceKind.Keyboard2);
                else localSlots.Add(LocalInputDeviceKind.Gamepad1 + Math.Min(padIndex++, 3));
            }
            RefreshLocalGamepads();
            Changed?.Invoke();
        }

        public Task StartAsync(bool isOnline)
        {
            if (Lobby != null) return Task.CompletedTask;
            if (IsBusy)
                return operation ?? Task.CompletedTask;
            if (HasRejectedSavedMap) return Task.CompletedTask;
            if (!isOnline && GetOfflineStartBlockReason() is { } reason)
            {
                SetState(QuantumGameState.Failed, reason);
                return Task.CompletedTask;
            }
            pendingSteamInvite = null;
            SetState(QuantumGameState.Starting, isOnline ? "Steam 인증 및 Photon 연결 중… 취소할 수 있습니다." : "콘텐츠 검증 및 Quantum 시작 중…");
            return operation = StartCoreAsync(isOnline);
        }

        internal Task StartEditorTestAsync(QuantumMapConversion conversion, string returnScene)
        {
            editorReturnScene = returnScene;
            SetState(QuantumGameState.Starting, "Quantum 테스트 플레이 시작 중…");
            return operation = StartCoreAsync(false, conversion);
        }

        private async Task StartCoreAsync(bool isOnline, QuantumMapConversion editorContent = null, string joinRoom = null,
            string joinRegion = null, QuantumLobbyState lobbyStart = null, MapSessionSnapshot lobbySource = null,
            string lobbyLocalId = null, bool isLobbyOwner = false, bool isDevelopment = false, Action<string> regionReady = null)
        {
            try
            {
                if (lobbyStart != null)
                {
                    await StopWaitingRoomAsync();
                    if (isDestroyed || State != QuantumGameState.Starting) return;
                }
                bool isEditorTest = editorContent != null;
                var config = new RuntimeConfig { FlipFriendsPlayerCount = lobbyStart?.Members.Length ?? (isEditorTest ? 1 : PlayerCount) };
                var palette = SavedMapPalette;
                bool isSavedMap = lobbyStart != null ? lobbyStart.Map.StartsWith("saved:", StringComparison.Ordinal)
                    : !isEditorTest && (savedFileName != null || joinRoom != null);
                MapSessionSnapshot snapshot = null;
                RunningOfficialStage = null;
                if (isSavedMap)
                {
                    if (palette == null) throw new InvalidOperationException("맵 에디터 팔레트가 연결되지 않았습니다.");
                    if (lobbyStart != null)
                    {
                        snapshot = isLobbyOwner ? lobbySource : null;
                        if (snapshot != null)
                            Content = QuantumSavedMapTransfer.Validate(snapshot.MapId, snapshot.ContentHash, snapshot.Content, palette);
                    }
                    else if (joinRoom == null)
                    {
                        var entry = new SavedMapCatalog(palette).GetEntries()
                            .FirstOrDefault(item => item.FileName == savedFileName);
                        snapshot = ReadSavedMap(entry, palette, out var savedConversion);
                        if (snapshot.ContentHash != savedContentHash)
                            throw new InvalidOperationException("저장 맵이 변경되었습니다. 맵 선택에서 다시 확정하세요.");
                        Content = savedConversion;
                    }
                }
                else
                {
                    IQuantumMapContent map = lobbyStart == null ? SelectedContent : FindLobbyStage(lobbyStart.Map);
                    if (!isEditorTest && map == null) throw new InvalidOperationException("확정된 공식 맵을 찾을 수 없습니다.");
                    Content = editorContent ?? QuantumGameContent.Prepare(map, config);
                    if (editorContent == null) RunningOfficialStage = map as QuantumOfficialStageAsset;
                }
                int keyboards = isEditorTest || lobbyStart != null ? (Keyboard.current != null ? 1 : 0) : KeyboardSlots;
                bool hasDevices = isEditorTest ? keyboards == 1 || Gamepad.all.Count > 0 : HasLocalDevices;
                if (!isOnline && !hasDevices) throw new InvalidOperationException("배정할 키보드 또는 게임패드를 연결하세요.");
                Session = new QuantumGameSession
                {
                    KeyboardCount = keyboards,
                    LocalSlotDevices = !isOnline && !isEditorTest ? localSlots.ToArray() : null,
                    LocalGamepads = !isOnline && !isEditorTest ? (Gamepad[])localGamepads.Clone() : null,
                    IsInputEnabled = false
                };
                if (isEditorTest)
                    await Session.StartEditorTestAsync(config, editorContent);
                else if (isSavedMap && !isOnline)
                    await Session.StartSavedMapAsync(config, Content, snapshot.ContentHash);
                else if (isOnline)
                {
                    var settings = new AppSettings(PhotonServerSettings.Global.AppSettings) { AppIdQuantum = releasePhotonAppId };
                    if (lobbyStart != null)
                        await Session.StartLobbyAsync(config, settings, steamAppId, lobbyStart, lobbyLocalId, isLobbyOwner,
                            isDevelopment, palette, snapshot, Content, regionReady, conversion => Content = conversion,
                            () => ReportLobby(isLobbyOwner ? "친구들과 맵을 공유하는 중…" : "맵 받는 중…"));
                    else if (isSavedMap)
                    {
                        if (joinRegion != null) settings.FixedRegion = joinRegion;
                        string code = Guid.NewGuid().ToString("N");
                        await Session.StartSavedMapOnlineAsync(config, settings, steamAppId, joinRoom ?? SavedRoomPrefix + code,
                            palette, snapshot, Content, () =>
                            {
                                if (joinRoom == null)
                                {
                                    hostRoomCode = Session.Client.CurrentRegion.Split('/')[0] + ":" + code;
                                    GUIUtility.systemCopyBuffer = hostRoomCode;
                                }
                                SetState(QuantumGameState.Starting, joinRoom == null
                                    ? "방 코드를 복사했습니다. 친구에게 전달하세요. 참가자 맵 확인 중…"
                                    : "방장의 맵을 확인하는 중…");
                            }, conversion =>
                            {
                                hostRoomCode = null;
                                Content = conversion;
                                SetState(QuantumGameState.Starting, "참가자 콘텐츠 합의 및 Quantum 시작 중…");
                            });
                    }
                    else await Session.StartOnlineAsync(config, settings, steamAppId, "ff-release-" + config.CustomMapAgreement);
                }
                else await Session.StartLocalAsync(config);
                if (!isEditorTest && !isSavedMap &&
                    (lobbyStart == null ? SelectedContent : FindLobbyStage(lobbyStart.Map)) is QuantumOfficialStageAsset completedStage)
                {
                    MapCompletionTarget.TryCreateOfficial("official." + completedStage.StageId,
                        completedStage.CompletionRevision, out var target);
                    Session.CompletionTarget = target;
                }
                if (isDestroyed || State != QuantumGameState.Starting) return;
                if (!Application.CanStreamedLevelBeLoaded(PlayScene))
                    throw new InvalidOperationException("QuantumPlay 씬을 불러올 수 없습니다.");
                isSceneTransition = true;
                await SceneManager.LoadSceneAsync(PlayScene);
                isSceneTransition = false;
                if (isDestroyed || State != QuantumGameState.Starting) return;
                Session.IsInputEnabled = true;
                SetState(QuantumGameState.Playing, "도착점에서 위를 입력하세요. 메뉴로 종료할 수 있습니다.");
            }
            catch (Exception error)
            {
                if (Session != null) await Session.StopAsync();
                Session = null;
                Content = null;
                RunningOfficialStage = null;
                if (State != QuantumGameState.Stopping && !isDestroyed)
                {
                    if (editorReturnScene != null)
                    {
                        await RestoreEditorAsync();
                        editorReturnScene = null;
                    }
                    string reason = error is InvalidOperationException ? error.Message : "연결 또는 시작에 실패했습니다. 인증 설정과 연결 상태를 확인하고 재시도하세요.";
                    Debug.LogWarning("[Quantum] 시작 실패: " + error.GetType().Name);
                    SetState(QuantumGameState.Failed, reason);
                }
            }
            finally
            {
                hostRoomCode = null;
                isSceneTransition = false;
            }
        }

        internal bool CanRetryStage => State == QuantumGameState.Playing && Session != null &&
            (Lobby?.IsOwner ?? (Session.Client == null));

        internal async Task RetryStageAsync()
        {
            if (!CanRetryStage) return;
            if (Lobby != null)
            {
                await Lobby.RetryAsync();
                return;
            }

            string editorScene = editorReturnScene;
            var editorContent = editorScene != null ? Content : null;
            await (returning = ReturnCoreAsync("스테이지를 다시 시작합니다.", preserveSavedSelection: true));
            if (isDestroyed || State != QuantumGameState.Ready) return;
            if (editorContent != null) await StartEditorTestAsync(editorContent, editorScene);
            else await StartAsync(false);
        }

        internal bool IsFinalPlayerStage => !IsEditorTest && Session != null && IsPlayerStage(RunningOfficialStage) &&
            StageSequence.NextId(OfficialStages.Where(IsPlayerStage)
                .Select(stage => (stage.StageId, stage.MinimumPlayers)), RunningOfficialStage.StageId, Session.PlayerCount) == null;

        internal QuantumOfficialStageAsset NextStage
        {
            get
            {
                if (!CanRetryStage || IsEditorTest || !IsPlayerStage(RunningOfficialStage) || Lobby?.IsPublicRoom == true) return null;
                string next = StageSequence.NextId(OfficialStages.Where(IsPlayerStage)
                    .Select(stage => (stage.StageId, stage.MinimumPlayers)), RunningOfficialStage.StageId, Session.PlayerCount);
                return next == null ? null : OfficialStages.First(stage => stage.StageId == next);
            }
        }

        internal async Task AdvanceStageAsync()
        {
            var next = NextStage;
            if (next == null) return;
            int index = OfficialMapIndex(OfficialStages.ToList().IndexOf(next));
            if (Lobby != null)
            {
                string preview = QuantumLobbyPreview.Encode(next.ValidateAndApply(new RuntimeConfig()));
                if (!await Lobby.AdvanceAsync("official:" + next.StageId, next.DisplayName, preview)) return;
                SelectedMap = index;
                selectedMapPreview = preview;
                return;
            }

            await (returning = ReturnCoreAsync("다음 맵으로 이동합니다."));
            if (isDestroyed || State != QuantumGameState.Ready) return;
            if (TrySelectMap(index, out string error)) await StartAsync(false);
            else if (error != null) SetState(QuantumGameState.Failed, error);
        }

        public Task ReturnAsync(string message) => Lobby != null ? Lobby.ReturnAsync(message) : ReturnFromLobbyAsync(message);

        internal Task ReturnFromLobbyAsync(string message) => State == QuantumGameState.Stopping
            ? returning ?? Task.CompletedTask
            : returning = ReturnCoreAsync(message);

        private async Task ReturnCoreAsync(string message, bool preserveSavedSelection = false)
        {
            bool playedGame = State == QuantumGameState.Playing && Session != null;
            bool playedOnline = playedGame && Session.Client != null;
            bool isEditorTest = editorReturnScene != null;
            hostRoomCode = null;
            pendingSteamInvite = null;
            SetState(QuantumGameState.Stopping, "세션 정리 중…");
            var previous = operation;
            var session = Session;
            await StopWaitingRoomAsync();
            if (session != null) await session.StopAsync();
            if (previous != null) await previous;
            Session = null;
            Content = null;
            RunningOfficialStage = null;
            if (isDestroyed) return;
            if (editorReturnScene != null)
            {
                await RestoreEditorAsync();
                editorReturnScene = null;
            }
            else if (SceneManager.GetActiveScene().name != "Main")
            {
                isSceneTransition = true;
                await SceneManager.LoadSceneAsync("Main");
                isSceneTransition = false;
            }
            if (!preserveSavedSelection) ClearSavedSelection();
            SetState(QuantumGameState.Ready, message);
            if (Lobby != null || playedOnline) RequestOnlineScreen();
            else if (playedGame && !isEditorTest && SceneManager.GetActiveScene().name == "Main")
                FindAnyObjectByType<ScreenNavigator>()?.OpenOfflineSetup(rememberCurrent: false);
        }

        private async Task RestoreEditorAsync()
        {
            if (SceneManager.GetActiveScene().path != editorReturnScene)
            {
                isSceneTransition = true;
                await SceneManager.LoadSceneAsync(editorReturnScene);
                isSceneTransition = false;
            }
            MapEditorDraftStore.Clear();
        }

        private async void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!isSceneTransition && !IsBusy && scene.name != "Main") ClearSavedSelection();
            if (isSceneTransition || (State != QuantumGameState.Playing && State != QuantumGameState.Starting) || scene.name == PlayScene) return;
            try { await ReturnAsync("씬 이동으로 Quantum 세션을 종료했습니다."); }
            catch (Exception error) { Debug.LogException(error); }
        }

        private void SetState(QuantumGameState state, string message, bool isMapSelection = false)
        {
            State = state;
            Message = message;
            MessageVersion++;
            isMapSelectionMessage = isMapSelection;
            Changed?.Invoke();
        }

        private async void OnDestroy()
        {
            if (Instance != this) return;
            InputSystem.onDeviceChange -= OnLocalDeviceChange;
            isDestroyed = true;
#if UNITY_EDITOR || UNITY_ASSERTIONS
            CancelDevelopmentLobbyRequest();
#endif
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
            Changed = null;
            Lobby?.Close();
            Lobby = null;
            RestoreRunInBackground();
            steamInvite?.Dispose();
            steamInvite = null;
            try
            {
                await StopWaitingRoomAsync();
                if (Session != null) await Session.StopAsync();
            }
            catch (Exception error) { Debug.LogException(error); }
        }
    }
}
