#if UNITY_EDITOR || UNITY_ASSERTIONS
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Photon.Client;
using Photon.Realtime;
using UnityEngine;

namespace FlipFriends.Network
{
    internal sealed class QuantumDevelopmentLobby : IQuantumLobby
    {
        private const string CodePrefix = "DEV-ASIA-";
        private const string StateKey = "ff-state";
        private const string ReadyKey = "ff-ready";
        private readonly RealtimeClient client;
        private readonly ConnectionServiceScope service;
        private bool isLeaving;
        private Room Room => client.InRoom ? client.CurrentRoom : null;

        private QuantumDevelopmentLobby(RealtimeClient client, string code)
        {
            this.client = client;
            Code = code;
            service = new ConnectionServiceScope(client, AsyncConfig.CreateUnityAsyncConfig());
        }

        internal static bool TryParseCode(string value, out string code)
        {
            code = null;
            if (value == null || !value.StartsWith(CodePrefix, StringComparison.OrdinalIgnoreCase) ||
                !Guid.TryParseExact(value.Substring(CodePrefix.Length), "N", out var room)) return false;
            code = CodePrefix + room.ToString("N");
            return true;
        }

        internal static async Task<QuantumDevelopmentLobby> ConnectAsync(string code, CancellationToken token)
        {
            bool isHost = code == null;
            code ??= CodePrefix + Guid.NewGuid().ToString("N");
            var client = new RealtimeClient();
            var config = AsyncConfig.CreateUnityAsyncConfig();
            config.CancellationToken = token;
            try
            {
                var settings = QuantumGameSession.DevelopmentSettings();
                settings.AppVersion += "-lobby";
                await MatchmakingExtensions.ConnectToRoomAsync(new MatchmakingArguments
                {
                    NetworkClient = client, PhotonSettings = settings, UserId = Guid.NewGuid().ToString("N"),
                    RoomName = code, CanOnlyJoin = !isHost, MaxPlayers = QuantumGameContent.MaxPlayers,
                    CustomRoomOptions = new RoomOptions
                    {
                        MaxPlayers = QuantumGameContent.MaxPlayers, IsVisible = false, PublishUserId = true,
                        Plugins = new[] { "QuantumPlugin" },
                        // 같은 틱에 방장이 게시 내용을 읽고 시작하므로 로컬 캐시를 즉시 갱신한다.
                        BroadcastPropsChangeToAll = false
                    },
                    AsyncConfig = config
                });
                token.ThrowIfCancellationRequested();
                return new QuantumDevelopmentLobby(client, code);
            }
            catch
            {
                await DisconnectAsync(client);
                throw;
            }
        }

        public string LocalId => client.UserId;
        public string OwnerId => Room?.GetPlayer(Room.MasterClientId)?.UserId;
        public string[] Members => Room?.Players.Values.OrderBy(player => player.ActorNumber)
            .Select(player => player.UserId).Where(id => !string.IsNullOrEmpty(id)).ToArray() ?? Array.Empty<string>();
        public string Code { get; }
        internal bool IsJoinable => Room?.IsOpen == true;
        public string MemberName(string member) => FindPlayer(member) is Player player ? $"플레이어 {player.ActorNumber}" : null;
        private Player FindPlayer(string member) => Room?.Players.Values.FirstOrDefault(player => player.UserId == member);
        public string ReadState() => Read(Room?.CustomProperties, StateKey);
        public bool WriteState(string value) => client.LocalPlayer.IsMasterClient &&
            Room?.SetCustomProperties(new PhotonHashtable { [StateKey] = value }) == true;
        public string ReadReady(string member) => Read(FindPlayer(member)?.CustomProperties, ReadyKey);
        public void WriteReady(string value) => client.LocalPlayer.SetCustomProperties(new PhotonHashtable { [ReadyKey] = value });

        private static string Read(PhotonHashtable properties, string key) =>
            properties != null && properties.TryGetValue(key, out var value) ? value as string : null;

        public bool SetJoinable(bool value)
        {
            var room = Room;
            if (room == null || !client.LocalPlayer.IsMasterClient) return false;
            room.IsOpen = value;
            return true;
        }

        public void Leave()
        {
            if (isLeaving) return;
            isLeaving = true;
            service.Dispose();
            _ = DisconnectAsync(client);
        }

        public void Invite() { }

        private static async Task DisconnectAsync(RealtimeClient client)
        {
            try { await client.DisconnectAsync(AsyncConfig.CreateUnityAsyncConfig()); }
            catch (Exception error) { Debug.LogException(error); }
        }
    }
}
#endif
