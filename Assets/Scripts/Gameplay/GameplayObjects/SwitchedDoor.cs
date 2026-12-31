using System;
using Unity.BossRoom.Gameplay.Messages;
using Unity.BossRoom.Infrastructure;
using Unity.Netcode;
using UnityEngine;
using VContainer;

namespace Unity.BossRoom.Gameplay.GameplayObjects
{
    /// <summary>
    /// 这个类包含了"当玩家站在地板开关上时打开的门"的客户端与服务器端逻辑。
    /// （请在编辑器中为该门指定它所对应的地板开关。）
    /// 在客户端上它代表一扇门。门的视觉表现会以"打开"和"关闭"的动画播放，
    /// 但从物理层面看这只是一种假象：
    /// 只要门在服务器上是打开的，门的物理就会被禁用，反之亦然。
    /// </summary>
    public class SwitchedDoor : NetworkBehaviour
    {
        [SerializeField]
        FloorSwitch[] m_SwitchesThatOpenThisDoor;

        [SerializeField]
        Animator m_Animator;

        public NetworkVariable<bool> IsOpen { get; } = new NetworkVariable<bool>();

        const string k_AnimatorDoorOpenBoolVarName = "IsOpen";

        [SerializeField, HideInInspector]
        int m_AnimatorDoorOpenBoolID;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool ForceOpen;
#endif

        [SerializeField]
        [Tooltip("This physics and navmesh obstacle is enabled when the door is closed.")]
        GameObject m_PhysicsObject;

        [Inject]
        IPublisher<DoorStateChangedEventMessage> m_Publisher;

        void Awake()
        {
            if (m_SwitchesThatOpenThisDoor.Length == 0)
                Debug.LogError("Door has no switches and can never be opened!", gameObject);
        }

        public override void OnNetworkSpawn()
        {
            IsOpen.OnValueChanged += OnDoorStateChanged;

            if (IsClient)
            {
                // 根据服务器当前的开关状态初始化视觉效果（否则默认就是"关闭"）
                m_PhysicsObject.SetActive(!IsOpen.Value);
            }

            if (IsServer)
            {
                OnDoorStateChanged(false, IsOpen.Value);
            }
        }

        public override void OnNetworkDespawn()
        {
            IsOpen.OnValueChanged -= OnDoorStateChanged;
        }

        void Update()
        {
            if (IsServer && IsSpawned)
            {
                var isAnySwitchOn = false;
                foreach (var floorSwitch in m_SwitchesThatOpenThisDoor)
                {
                    if (floorSwitch && floorSwitch.IsSwitchedOn.Value)
                    {
                        isAnySwitchOn = true;
                        break;
                    }
                }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
                isAnySwitchOn |= ForceOpen;
#endif

                IsOpen.Value = isAnySwitchOn;
            }
        }

        void OnDoorStateChanged(bool wasDoorOpen, bool isDoorOpen)
        {
            if (IsServer)
            {
                m_Animator.SetBool(m_AnimatorDoorOpenBoolID, isDoorOpen);
            }

            if (IsClient)
            {
                m_PhysicsObject.SetActive(!isDoorOpen);
                if (m_Publisher != null)
                {
                    m_Publisher.Publish(new DoorStateChangedEventMessage() { IsDoorOpen = isDoorOpen });
                }
            }
        }

        void OnValidate()
        {
            m_AnimatorDoorOpenBoolID = Animator.StringToHash(k_AnimatorDoorOpenBoolVarName);
        }
    }
}
