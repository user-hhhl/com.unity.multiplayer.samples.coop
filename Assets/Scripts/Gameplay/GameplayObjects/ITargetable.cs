using System;

namespace Unity.BossRoom.Gameplay.GameplayObjects
{
    /// <summary>
    /// 可被技能（Skill）作为目标选中的实体，其共享的 NetworkState 组件应实现此接口。
    /// </summary>
    public interface ITargetable
    {
        /// <summary>
        /// 这个可被选为目标的目标实体是 Npc 还是 Pc？
        /// </summary>
        bool IsNpc { get; }

        /// <summary>
        /// 这个目标当前是否有效。
        /// </summary>
        bool IsValidTarget { get; }
    }

}

