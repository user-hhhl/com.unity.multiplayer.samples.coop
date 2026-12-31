using System;
using Unity.Netcode;
using UnityEngine;

namespace Unity.BossRoom.Gameplay.Actions
{
    /// <summary>
    /// 一个综合性的类，包含在服务器上回放任何 Action 所需的全部信息。当 Action 被播放时，
    /// 这就是客户端→服务器发送的内容，也是服务器→客户端广播动作事件时发送的内容。注意：动作效果的“结果”
    /// 不会随这个对象一起广播给客户端；那些信息是单独同步的，通常通过 NetworkVariable 同步。
    /// </summary>
    public struct ActionRequestData : INetworkSerializable
    {
        public ActionID ActionID; // 该动作在游戏全部动作列表中的下标——用于在运行时恢复对实例的引用
        public Vector3 Position;           // 技能的中心位置，例如火球技能的“爆心”。
        public Vector3 Direction;          // 技能的方向（如果无法从角色当前朝向推断的话）。
        public ulong[] TargetIds;          // 目标的 NetworkObjectId 列表；无目标则为 null。
        public float Amount;               // 含义随 Action 不同而不同。对 ChaseAction 来说，是它试图达到的目标距离。
        public bool ShouldQueue;           // 为 true 时该动作应排队。为 false 时应清空当前所有动作并立即播放。
        public bool ShouldClose;           // 为 true 时服务器应先合成一个 ChaseAction 逼近到目标范围内再播放该 Action。对无目标动作忽略。
        public bool CancelMovement;        // 为 true 时在播放该动作前取消移动

        //O__O 嘿，你要加字段了吗？记得同步更新 ActionLogicInfo 以及下面的方法。

        [Flags]
        private enum PackFlags
        {
            None = 0,
            HasPosition = 1,
            HasDirection = 1 << 1,
            HasTargetIds = 1 << 2,
            HasAmount = 1 << 3,
            ShouldQueue = 1 << 4,
            ShouldClose = 1 << 5,
            CancelMovement = 1 << 6,
            // 目前用一个 byte 来序列化。如果增加的字段超过 8 个，需要修改 Read/Write。
        }

        public static ActionRequestData Create(Action action) =>
            new()
            {
                ActionID = action.ActionID
            };

        /// <summary>
        /// 如果两个 ActionRequestData 在“功能上等价”（不比较它们的 Queueing 或 Closing 属性），则返回 true。
        /// </summary>
        public bool Compare(ref ActionRequestData rhs)
        {
            bool scalarParamsEqual = (ActionID, Position, Direction, Amount) == (rhs.ActionID, rhs.Position, rhs.Direction, rhs.Amount);
            if (!scalarParamsEqual) { return false; }

            if (TargetIds == rhs.TargetIds) { return true; } // 涵盖两边都为 null 的情况。
            if (TargetIds == null || rhs.TargetIds == null || TargetIds.Length != rhs.TargetIds.Length) { return false; }
            for (int i = 0; i < TargetIds.Length; i++)
            {
                if (TargetIds[i] != rhs.TargetIds[i]) { return false; }
            }

            return true;
        }


        private PackFlags GetPackFlags()
        {
            PackFlags flags = PackFlags.None;
            if (Position != Vector3.zero) { flags |= PackFlags.HasPosition; }
            if (Direction != Vector3.zero) { flags |= PackFlags.HasDirection; }
            if (TargetIds != null) { flags |= PackFlags.HasTargetIds; }
            if (Amount != 0) { flags |= PackFlags.HasAmount; }
            if (ShouldQueue) { flags |= PackFlags.ShouldQueue; }
            if (ShouldClose) { flags |= PackFlags.ShouldClose; }
            if (CancelMovement) { flags |= PackFlags.CancelMovement; }


            return flags;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            PackFlags flags = PackFlags.None;
            if (!serializer.IsReader)
            {
                flags = GetPackFlags();
            }

            serializer.SerializeValue(ref ActionID);
            serializer.SerializeValue(ref flags);

            if (serializer.IsReader)
            {
                ShouldQueue = (flags & PackFlags.ShouldQueue) != 0;
                CancelMovement = (flags & PackFlags.CancelMovement) != 0;
                ShouldClose = (flags & PackFlags.ShouldClose) != 0;
            }

            if ((flags & PackFlags.HasPosition) != 0)
            {
                serializer.SerializeValue(ref Position);
            }
            if ((flags & PackFlags.HasDirection) != 0)
            {
                serializer.SerializeValue(ref Direction);
            }
            if ((flags & PackFlags.HasTargetIds) != 0)
            {
                serializer.SerializeValue(ref TargetIds);
            }
            if ((flags & PackFlags.HasAmount) != 0)
            {
                serializer.SerializeValue(ref Amount);
            }
        }
    }
}
