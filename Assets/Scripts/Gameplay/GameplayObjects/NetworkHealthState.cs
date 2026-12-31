using System;
using Unity.Netcode;
using UnityEngine;

namespace Unity.BossRoom.Gameplay.GameplayObjects
{
    /// <summary>
    /// 只包含一个 NetworkVariableInt 的 MonoBehaviour，它表示该对象的生命值。
    /// </summary>
    public class NetworkHealthState : NetworkBehaviour
    {
        [HideInInspector]
        public NetworkVariable<int> HitPoints = new NetworkVariable<int>();

        // 可公开订阅的事件，在生命值被完全耗尽时触发
        public event Action HitPointsDepleted;

        // 可公开订阅的事件，在生命值被恢复时触发
        public event Action HitPointsReplenished;

        void OnEnable()
        {
            HitPoints.OnValueChanged += HitPointsChanged;
        }

        void OnDisable()
        {
            HitPoints.OnValueChanged -= HitPointsChanged;
        }

        void HitPointsChanged(int previousValue, int newValue)
        {
            if (previousValue > 0 && newValue <= 0)
            {
                // 刚刚降到 0 生命值
                HitPointsDepleted?.Invoke();
            }
            else if (previousValue <= 0 && newValue > 0)
            {
                // 刚刚复活
                HitPointsReplenished?.Invoke();
            }
        }
    }
}
