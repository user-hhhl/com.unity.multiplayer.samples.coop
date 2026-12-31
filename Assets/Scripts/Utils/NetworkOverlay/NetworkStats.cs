using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Assertions;

namespace Unity.BossRoom.Utils
{
    /// 该工具用于在运行时显示网络统计信息。
    ///
    /// 该组件可以挂载到任何联网对象上。
    /// 它会生成所有需要的文本和画布（canvas）。
    ///
    /// 注意：一旦 Unity 官方提供了对这一功能的内置支持，这个类就会被移除。
    [RequireComponent(typeof(NetworkObject))]
    public class NetworkStats : NetworkBehaviour
    {
        // 对于 RTT 这样的数值，指数移动平均能更好地反映当前的 rtt，而且波动更小。
        struct ExponentialMovingAverageCalculator
        {
            readonly float m_Alpha;
            float m_Average;

            public float Average => m_Average;

            public ExponentialMovingAverageCalculator(float average)
            {
                m_Alpha = 2f / (k_MaxWindowSize + 1);
                m_Average = average;
            }

            public float NextValue(float value) => m_Average = (value - m_Average) * m_Alpha + m_Average;
        }

        // RTT
        // 客户端向服务器发送一个 ping RPC，并开始计时。
        // 服务器收到 ping 后，向客户端回发一个 pong 响应。
        // 客户端收到该 pong 响应后停止计时。
        // RPC 中的数值使用移动平均，这样得到的数值不会波动太大，同时仍能对 RTT 的变化作出反应。

        const int k_MaxWindowSizeSeconds = 3; // 该数值需要 x 秒才能对变化作出反应
        const float k_PingIntervalSeconds = 0.1f;
        const float k_MaxWindowSize = k_MaxWindowSizeSeconds / k_PingIntervalSeconds;

        // 有些游戏对延迟的敏感度比其他游戏低。对于快节奏游戏，超过 100ms 的延迟就会让玩家感到吃力，而对另一些游戏来说 500ms 也无所谓。这些阈值需要你自己来设定。
        const float k_StrugglingNetworkConditionsRTTThreshold = 130;
        const float k_BadNetworkConditionsRTTThreshold = 200;

        ExponentialMovingAverageCalculator m_BossRoomRTT = new ExponentialMovingAverageCalculator(0);
        ExponentialMovingAverageCalculator m_UtpRTT = new ExponentialMovingAverageCalculator(0);

        float m_LastPingTime;
        TextMeshProUGUI m_TextStat;
        TextMeshProUGUI m_TextHostType;
        TextMeshProUGUI m_TextBadNetworkConditions;

        // 收到 pong 客户端 RPC 时，我们需要知道发起那次 ping 的时间，才能计算单次 RTT
        int m_CurrentRTTPingId;

        Dictionary<int, float> m_PingHistoryStartTimes = new Dictionary<int, float>();

        RpcParams m_PongClientParams;

        string m_TextToDisplay;

        public override void OnNetworkSpawn()
        {
            bool isClientOnly = IsClient && !IsServer;
            if (!IsOwner && isClientOnly) // 我们不希望追踪玩家幽灵（ghost）的统计数据，只追踪自己的
            {
                enabled = false;
                return;
            }

            if (IsOwner)
            {
                CreateNetworkStatsText();
            }

            m_PongClientParams = RpcTarget.Group(new[] { OwnerClientId }, RpcTargetUse.Persistent);
        }

        // 创建一个 UI 文本对象，并将其添加到 NetworkOverlay 画布上
        void CreateNetworkStatsText()
        {
            Assert.IsNotNull(Editor.NetworkOverlay.Instance,
                "No NetworkOverlay object part of scene. Add NetworkOverlay prefab to bootstrap scene!");

            string hostType = IsHost ? "主机" : IsClient ? "客户端" : "未知";
            Editor.NetworkOverlay.Instance.AddTextToUI("UI Host Type Text", $"类型：{hostType}", out m_TextHostType);
            Editor.NetworkOverlay.Instance.AddTextToUI("UI Stat Text", "无统计数据", out m_TextStat);
            Editor.NetworkOverlay.Instance.AddTextToUI("UI Bad Conditions Text", "", out m_TextBadNetworkConditions);
        }

        void FixedUpdate()
        {
            if (!IsServer)
            {
                if (Time.realtimeSinceStartup - m_LastPingTime > k_PingIntervalSeconds)
                {
                    // 我们也可以做成 ping 发出后带回 pong、再由 pong 带回 ping 的形式。但问题在于：
                    // 延迟越高，采样频率就越低。我们需要按固定间隔发送 ping
                    ServerPingRpc(m_CurrentRTTPingId);
                    m_PingHistoryStartTimes[m_CurrentRTTPingId] = Time.realtimeSinceStartup;
                    m_CurrentRTTPingId++;
                    m_LastPingTime = Time.realtimeSinceStartup;

                    m_UtpRTT.NextValue(NetworkManager.NetworkConfig.NetworkTransport.GetCurrentRtt(NetworkManager.ServerClientId));
                }

                if (m_TextStat != null)
                {
                    m_TextToDisplay = $"RTT：{(m_BossRoomRTT.Average * 1000).ToString("0")} ms；\nUTP RTT：{m_UtpRTT.Average.ToString("0")} ms";
                    if (m_UtpRTT.Average > k_BadNetworkConditionsRTTThreshold)
                    {
                        m_TextStat.color = Color.red;
                    }
                    else if (m_UtpRTT.Average > k_StrugglingNetworkConditionsRTTThreshold)
                    {
                        m_TextStat.color = Color.yellow;
                    }
                    else
                    {
                        m_TextStat.color = Color.white;
                    }
                }

                if (m_TextBadNetworkConditions != null)
                {
                    // 目前这个警告只基于 UTP 的 RTT 指标，但将来我们也可以监测丢包或其它指标。
                    // 这里用一个简单的图标就够了，不必做繁重的字符串拼接。
                    m_TextBadNetworkConditions.text = m_UtpRTT.Average > k_BadNetworkConditionsRTTThreshold ? "检测到网络状况不佳！" : "";
                    var color = Color.red;
                    color.a = Mathf.PingPong(Time.time, 1f);
                    m_TextBadNetworkConditions.color = color;
                }
            }
            else
            {
                m_TextToDisplay = $"已连接玩家：{NetworkManager.Singleton.ConnectedClients.Count.ToString()}";
            }

            if (m_TextStat)
            {
                m_TextStat.text = m_TextToDisplay;
            }
        }

        [Rpc(SendTo.Server)]
        void ServerPingRpc(int pingId, RpcParams serverParams = default)
        {
            ClientPongRpc(pingId, m_PongClientParams);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void ClientPongRpc(int pingId, RpcParams clientParams = default)
        {
            var startTime = m_PingHistoryStartTimes[pingId];
            m_PingHistoryStartTimes.Remove(pingId);
            m_BossRoomRTT.NextValue(Time.realtimeSinceStartup - startTime);
        }

        public override void OnNetworkDespawn()
        {
            if (m_TextStat != null)
            {
                Destroy(m_TextStat.gameObject);
            }

            if (m_TextHostType != null)
            {
                Destroy(m_TextHostType.gameObject);
            }

            if (m_TextBadNetworkConditions != null)
            {
                Destroy(m_TextBadNetworkConditions.gameObject);
            }
        }
    }
}
