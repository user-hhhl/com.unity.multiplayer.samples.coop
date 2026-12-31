using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Unity.BossRoom.Gameplay.GameplayObjects
{
    /// <summary>
    /// 地板开关（floor switch，亦称"压力板"）的服务器端逻辑。
    /// 此脚本应当挂载在一个物理触发器（trigger）上。
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class FloorSwitch : NetworkBehaviour
    {
        [SerializeField]
        Animator m_Animator;

        [SerializeField]
        Collider m_Collider;

        public NetworkVariable<bool> IsSwitchedOn { get; } = new NetworkVariable<bool>();

        List<Collider> m_RelevantCollidersInTrigger = new List<Collider>();

        const string k_AnimatorPressedDownBoolVarName = "IsPressed";

        [SerializeField, HideInInspector]
        int m_AnimatorPressedDownBoolVarID;

        void Awake()
        {
            m_Collider.isTrigger = true;
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                enabled = false;
            }

            FloorSwitchStateChanged(false, IsSwitchedOn.Value);

            IsSwitchedOn.OnValueChanged += FloorSwitchStateChanged;
        }

        void OnTriggerEnter(Collider other)
        {
            // 无需检查层级（layer）；层级矩阵已经配置为只允许 FloorSwitch 与 PC 之间的交互
            m_RelevantCollidersInTrigger.Add(other);
        }

        void OnTriggerExit(Collider other)
        {
            m_RelevantCollidersInTrigger.Remove(other);
        }

        void FixedUpdate()
        {
            // 有可能出现"触发器内的 Collider 已经被销毁、但仍然处于我们的触发器内"这种情况。
            // 此时它们的 OnTriggerExit() 不会被调用！我们可以判断某个 Collider 是否已被销毁，
            // 因为它对应的引用会变成 null。所以这里把所有 null 移除掉，再看看我们是否仍处于激活状态。
            m_RelevantCollidersInTrigger.RemoveAll(col => col == null);
            IsSwitchedOn.Value = m_RelevantCollidersInTrigger.Count > 0;
        }

        void FloorSwitchStateChanged(bool previousValue, bool newValue)
        {
            m_Animator.SetBool(m_AnimatorPressedDownBoolVarID, newValue);
        }

        void OnValidate()
        {
            m_AnimatorPressedDownBoolVarID = Animator.StringToHash(k_AnimatorPressedDownBoolVarName);
        }
    }
}
