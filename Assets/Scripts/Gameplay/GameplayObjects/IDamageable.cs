using System;
using Unity.BossRoom.Gameplay.GameplayObjects.Character;
using UnityEngine;

namespace Unity.BossRoom.Gameplay.GameplayObjects
{
    /// <summary>
    /// 游戏中可受伤对象的通用接口。包括 ServerCharacter，以及像
    /// ServerBreakableLogic 之类的其他对象。
    /// </summary>
    public interface IDamageable
    {
        /// <summary>
        /// 接收生命值伤害或治疗。
        /// </summary>
        /// <param name="inflicter">造成这次伤害的角色（Character），可能为 null。</param>
        /// <param name="HP">造成的伤害量。负值表示伤害，正值表示治疗。</param>
        void ReceiveHP(ServerCharacter inflicter, int HP);

        /// <summary>
        /// 此对象的 NetworkId。
        /// </summary>
        ulong NetworkObjectId { get; }

        /// <summary>
        /// 此对象的 Transform。
        /// </summary>
        Transform transform { get; }

        [Flags]
        public enum SpecialDamageFlags
        {
            None = 0,
            UnusedFlag = 1 << 0, // 不产生任何效果；参见下方注释
            StunOnTrample = 1 << 1,
            NotDamagedByPlayers = 1 << 2,

            // "UnusedFlag" 标志本身不做任何事。它的存在是为了绕开 Unity 编辑器在 [Flags] 枚举上的一处怪癖：
            // 如果你把所有标志都勾选上，Unity 会把该值存成 0xffffffff（显示为 "Everything"），这意味着
            // 不仅当前存在的所有标志都被启用，而且你以后新增的任何标志也会一并被启用！
            // 这种做法并不面向未来，还可能导致难以排查的问题：预制体（prefab）会莫名其妙地继承你刚添加的新标志。
            // 所以我们有 Unused 标志，它不应产生任何作用，也不应在预制体上勾选。
            // 它只是让我们可以勾选所有"真正的"标志，而不会在编辑器里被变成 "Everything"。
        }
        SpecialDamageFlags GetSpecialDamageFlags();

        /// <summary>
        /// 我们是否仍能承受伤害？如果已被破坏或已死亡，应返回 false！
        /// </summary>
        bool IsDamageable();
    }
}

