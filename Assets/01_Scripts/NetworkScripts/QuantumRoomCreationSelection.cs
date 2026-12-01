namespace FlipFriends.Network
{
    // 생성 요청 동안 맵과 공개 범위를 고정해 UI 변경과 비동기 콜백이 다른 자격을 사용하지 않게 한다.
    internal sealed class QuantumRoomCreationSelection
    {
        public bool IsPublicRoom { get; }
        public string LobbyMapId { get; }
        public LobbyMapMetadata Metadata { get; }
        public MapCompletionTarget CompletionTarget { get; }
        public MapSessionSnapshot Snapshot { get; }
        public string Preview { get; }

        public QuantumRoomCreationSelection(bool isPublicRoom, string lobbyMapId,
            LobbyMapMetadata metadata, MapCompletionTarget completionTarget,
            MapSessionSnapshot snapshot, string preview)
        {
            IsPublicRoom = isPublicRoom;
            LobbyMapId = lobbyMapId;
            Metadata = metadata;
            CompletionTarget = completionTarget;
            Snapshot = snapshot;
            Preview = preview;
        }

        public RoomCreationEligibility Evaluate(int maximumPlayers) => RoomCreationRules.Evaluate(
            IsPublicRoom, maximumPlayers, Metadata, CompletionTarget,
            MapCompletionProgress.GetVerificationState(CompletionTarget));

        public static string BlockMessage(RoomCreationBlockReason reason) => reason switch
        {
            RoomCreationBlockReason.CurrentRevisionNotCompleted => "선택한 현재 버전을 완료해야 공개방을 만들 수 있습니다.",
            RoomCreationBlockReason.CompletionStatusUnavailable => "완료 기록을 확인할 수 없어 공개방을 만들 수 없습니다. 코드 전용 방을 선택할 수 있습니다.",
            RoomCreationBlockReason.InsufficientCapacity => "선택한 맵의 최소 인원보다 방 정원이 적습니다.",
            _ => "방을 만들 맵을 먼저 선택하세요."
        };
    }
}
