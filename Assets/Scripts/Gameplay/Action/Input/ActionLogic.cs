using System;

namespace Unity.BossRoom.Gameplay.Actions
{
    /// <summary>
    /// 所有 Action 类型的列表。Action 与 ActionLogic 之间是多对一的映射关系。
    /// </summary>
    public enum ActionLogic
    {
        Melee,
        RangedTargeted,
        Chase,
        Revive,
        LaunchProjectile,
        Emote,
        RangedFXTargeted,
        AoE,
        Trample,
        ChargedShield,
        Stunned,
        Target,
        ChargedLaunchProjectile,
        StealthMode,
        DashAttack,
        ImpToss,
        PickUp,
        Drop
    }
}
