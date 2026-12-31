using System;
using Unity.BossRoom.Gameplay.Configuration;
using Unity.BossRoom.Utils;
using Unity.Netcode;

namespace Unity.BossRoom.Gameplay.GameState
{
    /// <summary>
    /// 角色选择（CharSelect）阶段使用的公共数据和 RPC。
    /// </summary>
    public class NetworkCharSelection : NetworkBehaviour
    {
        public enum SeatState : byte
        {
            Inactive,
            Active,
            LockedIn,
        }

        /// <summary>
        /// 描述大厅中的某位玩家及其当前的角色选择状态。
        /// </summary>
        /// <remarks>
        /// 不建议把 FixedString 放进 INetworkSerializeByMemcpy 结构体中，因为这样会失去
        /// INetworkSerializable 所提供的带宽优化 —— 一个空的 FixedString128Bytes 在正常序列化
        /// 或通过 INetworkSerializable 序列化时只会占用 4 字节带宽，但如果放在 INetworkSerializeByMemcpy 里，
        /// 同样的空值会消耗 132 字节带宽。
        /// </remarks>
        public struct LobbyPlayerState : INetworkSerializable, IEquatable<LobbyPlayerState>
        {
            public ulong ClientId;

            private FixedPlayerName m_PlayerName; // 很遗憾没有 256 字节的定长列表 :(

            public int PlayerNumber; // 该玩家被分配的 "P#" 编号。（0=P1，1=P2，以此类推）
            public int SeatIdx; // 该玩家最近所处的座位。 -1 表示没有
            public float LastChangeTime;

            public SeatState SeatState;


            public LobbyPlayerState(ulong clientId, string name, int playerNumber, SeatState state, int seatIdx = -1, float lastChangeTime = 0)
            {
                ClientId = clientId;
                PlayerNumber = playerNumber;
                SeatState = state;
                SeatIdx = seatIdx;
                LastChangeTime = lastChangeTime;
                m_PlayerName = new FixedPlayerName();

                PlayerName = name;
            }

            public string PlayerName
            {
                get => m_PlayerName;
                private set => m_PlayerName = value;
            }

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref ClientId);
                serializer.SerializeValue(ref m_PlayerName);
                serializer.SerializeValue(ref PlayerNumber);
                serializer.SerializeValue(ref SeatState);
                serializer.SerializeValue(ref SeatIdx);
                serializer.SerializeValue(ref LastChangeTime);
            }

            public bool Equals(LobbyPlayerState other)
            {
                return ClientId == other.ClientId &&
                       m_PlayerName.Equals(other.m_PlayerName) &&
                       PlayerNumber == other.PlayerNumber &&
                       SeatIdx == other.SeatIdx &&
                       LastChangeTime.Equals(other.LastChangeTime) &&
                       SeatState == other.SeatState;
            }
        }

        private NetworkList<LobbyPlayerState> m_LobbyPlayers;

        public Avatar[] AvatarConfiguration;

        private void Awake()
        {
            m_LobbyPlayers = new NetworkList<LobbyPlayerState>();
        }

        /// <summary>
        /// 大厅中所有玩家的当前状态。
        /// </summary>
        public NetworkList<LobbyPlayerState> LobbyPlayers => m_LobbyPlayers;

        /// <summary>
        /// 当它变为 true 时，大厅已关闭，正处于结束过程中（切换到游戏场景）。
        /// </summary>
        public NetworkVariable<bool> IsLobbyClosed { get; } = new NetworkVariable<bool>(false);

        /// <summary>
        /// 当客户端请求更换大厅座位、或锁定其座位选择时，向服务器发出的通知
        /// </summary>
        public event Action<ulong, int, bool> OnClientChangedSeat;

        /// <summary>
        /// 用于通知服务器：某个客户端已选择了座位。
        /// </summary>
        [Rpc(SendTo.Server, RequireOwnership = false)]
        public void ServerChangeSeatRpc(ulong clientId, int seatIdx, bool lockedIn)
        {
            OnClientChangedSeat?.Invoke(clientId, seatIdx, lockedIn);
        }
    }
}
