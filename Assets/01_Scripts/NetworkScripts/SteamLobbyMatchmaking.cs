using Steamworks;
using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using FlipFriends.Network;

/// <summary>
/// Quantum용 Steam 로비 생성/참가/코드 검색만 담당한다.
/// </summary>
public sealed class SteamLobbyMatchmaking : IDisposable
{
    internal const string QuantumModeKey = "ff.mode";
    internal const string QuantumMode = "quantum-v1";
    private const string LobbyCodeKey = "FlipFriendsLobbyKey";
    private const string LobbyNameKey = "Name";
    private const float LobbyListTimeoutSeconds = 10f;
    private const int LobbyKeyLength = 8;

    public string LobbyKey { get; private set; }
    public CSteamID CurrentLobbyId { get; private set; }
    internal QuantumRoomCreationSelection CreatedSelection { get; private set; }
    private QuantumRoomCreationSelection pendingCreation;
    private int pendingMaximumPlayers;

    public event Action LobbyCreateFailed;
    public event Action<bool> LobbyJoinFailed;
    public event Action<CSteamID, bool> LobbyEntered;
    public event Action RequestChanged;

    private bool isCreating;
    private bool isJoining;
    private bool isFindingLobby;
    private bool isCanceled;
    private bool isExternalJoin;
    private TaskCompletionSource<CSteamID> pendingLookup;
    public bool IsPending => isCreating || isJoining || isFindingLobby;

    private CallResult<LobbyCreated_t> lobbyCreated;
    private Callback<GameLobbyJoinRequested_t> gameLobbyJoinRequested;
    private CallResult<LobbyEnter_t> lobbyEntered;

    public void Initialize()
    {
        lobbyCreated = CallResult<LobbyCreated_t>.Create(OnLobbyCreated);
        gameLobbyJoinRequested = Callback<GameLobbyJoinRequested_t>.Create(OnGameLobbyJoinRequested);
        lobbyEntered = CallResult<LobbyEnter_t>.Create(OnLobbyEntered);
    }

    // 코드 조회를 유지하기 위해 Steam 공개 로비를 쓰고, 게임의 공개 목록 노출 여부는 별도 메타데이터로 구분한다.
    internal void CreateLobby(int maxPlayer, QuantumRoomCreationSelection creation)
    {
        if (IsPending || CurrentLobbyId != CSteamID.Nil) return;
        var eligibility = creation.Evaluate(maxPlayer);
        if (!eligibility.CanCreate)
        {
            QuantumGameFlow.Instance?.ReportLobby(QuantumRoomCreationSelection.BlockMessage(eligibility.BlockReason));
            return;
        }
        pendingCreation = creation;
        pendingMaximumPlayers = maxPlayer;
        isCreating = true;
        isCanceled = false;
        lobbyCreated.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePublic, maxPlayer));
        if (!lobbyCreated.IsActive()) OnLobbyCreated(default, true);
    }

    public void JoinLobby(CSteamID joinId) => JoinLobby(joinId, isExternal: true);

    private void JoinLobby(CSteamID joinId, bool isExternal)
    {
        if (IsPending || CurrentLobbyId != CSteamID.Nil) return;
        isJoining = true;
        isCanceled = false;
        isExternalJoin = isExternal;
        lobbyEntered.Set(SteamMatchmaking.JoinLobby(joinId));
        if (!lobbyEntered.IsActive()) OnLobbyEntered(default, true);
        else if (isExternal) RequestChanged?.Invoke();
    }

    public async Task JoinQuantumLobbyByCodeAsync(string code)
    {
        if (IsPending || CurrentLobbyId != CSteamID.Nil) return;
        isFindingLobby = true;
        isCanceled = false;
        var match = new TaskCompletionSource<CSteamID>(TaskCreationOptions.RunContinuationsAsynchronously);
        pendingLookup = match;
        using var result = CallResult<LobbyMatchList_t>.Create((value, failed) =>
            match.TrySetResult(!failed && value.m_nLobbiesMatching > 0 ? SteamMatchmaking.GetLobbyByIndex(0) : CSteamID.Nil));
        CSteamID target = CSteamID.Nil;
        try
        {
            SteamMatchmaking.AddRequestLobbyListStringFilter(QuantumModeKey, QuantumMode, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter(LobbyCodeKey, code, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
            result.Set(SteamMatchmaking.RequestLobbyList());
            if (result.IsActive() &&
                await Task.WhenAny(match.Task, Task.Delay(TimeSpan.FromSeconds(LobbyListTimeoutSeconds))) == match.Task)
                target = await match.Task;
        }
        finally
        {
            pendingLookup = null;
            isFindingLobby = false;
        }

        if (!isCanceled)
        {
            if (target == CSteamID.Nil) LobbyJoinFailed?.Invoke(false);
            else JoinLobby(target, isExternal: false);
        }
        RequestChanged?.Invoke();
    }

    public void CancelRequest()
    {
        if (!IsPending) return;
        // 이미 보낸 Steam 요청은 응답을 받아야 늦게 만들어지거나 참가한 방을 나갈 수 있다.
        isCanceled = true;
        pendingLookup?.TrySetResult(CSteamID.Nil);
    }

    public void LeaveLobby()
    {
        if (CurrentLobbyId == CSteamID.Nil)
        {
            Debug.LogWarning("현재 참여 중인 로비가 없습니다.");
            return;
        }

        SteamMatchmaking.LeaveLobby(CurrentLobbyId);
        Debug.Log("로비를 떠납니다: " + CurrentLobbyId);
        CurrentLobbyId = CSteamID.Nil;
        LobbyKey = null;
        CreatedSelection = null;
    }

    private void OnLobbyCreated(LobbyCreated_t callback, bool ioFailure)
    {
        if (!isCreating) return;
        isCreating = false;
        bool succeeded = !ioFailure && callback.m_eResult == EResult.k_EResultOK;
        var id = new CSteamID(callback.m_ulSteamIDLobby);
        if (isCanceled)
        {
            if (succeeded) SteamMatchmaking.LeaveLobby(id);
        }
        else if (!succeeded)
        {
            Debug.LogWarning($"Steam 로비 생성 실패: {callback.m_eResult}");
            LobbyCreateFailed?.Invoke();
        }
        else if (ApplyCreatedLobbyData(id)) LobbyEntered?.Invoke(id, false);
        pendingCreation = null;
        RequestChanged?.Invoke();
    }

    private bool ApplyCreatedLobbyData(CSteamID lobbyId)
    {
        LobbyKey = GenerateLobbyKey();
        CurrentLobbyId = lobbyId;
        var eligibility = pendingCreation?.Evaluate(pendingMaximumPlayers) ??
            RoomCreationEligibility.Blocked(RoomCreationBlockReason.InvalidMapSelection);
        if (!eligibility.CanCreate)
        {
            LeaveLobby();
            QuantumGameFlow.Instance?.ReportLobby(QuantumRoomCreationSelection.BlockMessage(eligibility.BlockReason));
            return false;
        }
        CreatedSelection = pendingCreation;

        if (!SteamMatchmaking.SetLobbyData(CurrentLobbyId, QuantumModeKey, QuantumMode) ||
            !SteamMatchmaking.SetLobbyData(CurrentLobbyId, "ff.q.visibility", CreatedSelection.IsPublicRoom ? "public" : "code") ||
            !SteamMatchmaking.SetLobbyData(CurrentLobbyId, "ff.q.mapId", CreatedSelection.Metadata.MapKey.MapId) ||
            !SteamMatchmaking.SetLobbyData(CurrentLobbyId, "ff.q.revision", CreatedSelection.CompletionTarget.Revision) ||
            !SteamMatchmaking.SetLobbyData(CurrentLobbyId, "ff.q.minPlayers", CreatedSelection.Metadata.MinimumPlayersToClear.ToString()))
        {
            LeaveLobby();
            LobbyCreateFailed?.Invoke();
            return false;
        }
        SteamMatchmaking.SetLobbyData(CurrentLobbyId, LobbyCodeKey, LobbyKey);
        SteamMatchmaking.SetLobbyData(CurrentLobbyId, LobbyNameKey, SteamFriends.GetFriendPersonaName(SteamUser.GetSteamID()));
        return true;
    }

    private void OnGameLobbyJoinRequested(GameLobbyJoinRequested_t callback)
    {
        JoinLobby(callback.m_steamIDLobby);
    }

    private void OnLobbyEntered(LobbyEnter_t callback, bool ioFailure)
    {
        var enteredId = new CSteamID(callback.m_ulSteamIDLobby);
        if (!isJoining) return;
        isJoining = false;
        bool succeeded = !ioFailure &&
            callback.m_EChatRoomEnterResponse == (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
        if (isCanceled)
        {
            if (succeeded) SteamMatchmaking.LeaveLobby(enteredId);
        }
        else if (!succeeded) LobbyJoinFailed?.Invoke(isExternalJoin);
        else
        {
            CurrentLobbyId = enteredId;
            CreatedSelection = null;
            LobbyKey = SteamMatchmaking.GetLobbyData(CurrentLobbyId, LobbyCodeKey);
            LobbyEntered?.Invoke(CurrentLobbyId, isExternalJoin);
        }
        RequestChanged?.Invoke();
    }

    private static string GenerateLobbyKey()
    {
        const string chars = "0123456789";
        byte[] data = new byte[LobbyKeyLength];
        RandomNumberGenerator.Fill(data);

        StringBuilder result = new StringBuilder(LobbyKeyLength);
        foreach (byte value in data)
        {
            result.Append(chars[value % chars.Length]);
        }

        return result.ToString();
    }

    public void Dispose()
    {
        CancelRequest();
        lobbyCreated?.Dispose();
        gameLobbyJoinRequested?.Dispose();
        lobbyEntered?.Dispose();
    }
}
