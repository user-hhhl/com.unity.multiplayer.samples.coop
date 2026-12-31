using System;
using Unity.BossRoom.Gameplay.GameplayObjects;
using Unity.BossRoom.Gameplay.GameplayObjects.Character;
using UnityEngine;

namespace Unity.BossRoom.Gameplay.Actions
{
    /// <summary>
    /// 表示“挥动近战武器”的 Action。它不是显式指定目标的，而是通过物理检测来发现被击中的敌人。
    /// </summary>
    /// <remarks>
    /// 问：为什么我们要做两次 DetectFoe，一次在 Start，一次在真正命中的时候？
    /// 答：武器挥砍不是瞬间发生的。我们希望尽快把这个动作广播给其他客户端，以尽量降低延迟，
    ///    但这带来了一个难题：在挥砍开始的那一刻，你还不确定到底有没有打中任何人。有几种可能的解决方式：
    ///      1. 只做一次 DetectFoe——在 Start 里做。
    ///         优点：简单！每次挥砍只做一次物理检测——省性能。
    ///         缺点：不公平。你可以走出攻击范围，但无论走多远，仍然会被打中。反过来也一样——你可以
    ///               “走进攻击范围”，却不会受到影响。这会让攻击者觉得手感很糟。
    ///      2. 只做一次 DetectFoe——在 Update 里做。单独发一个 RPC 给被命中的实体，让它播放受击反应。
    ///         优点：始终表现正确。被击中的实体播放它自己的受击反应（如果有）。
    ///         缺点：需要额外的 RPC，增加代码复杂度和带宽。而且在客户端开始播放挥砍表现时，你掌握的信息
    ///               不足以做智能的动画衔接。只要服务器→客户端的延迟稍微有点不均匀，你的“攻击”动画就
    ///               无法和受击反应正确对齐，战斗看起来会飘、会脱节。
    ///      3. 做两次 DetectFoe，一次在 Start，一次在 Update。
    ///         优点：公平——在挥砍真正命中的那一刻做命中检测。而且通常能在正确的目标身上播放受击反应。
    ///         缺点：表现层逻辑更复杂。最初广播的目标只能当作“提示”。表现层逻辑需要自己做距离检查，
    ///               来挑出最合适的候选目标播放受击反应。
    ///
    /// 正如联网游戏（以及一般游戏）中常见的那样，没有完美的方案——只有一组组取舍。在我们的示例里，我们展示的是方案 3。
    /// </remarks>
    [CreateAssetMenu(menuName = "BossRoom/Actions/Melee Action")]
    public partial class MeleeAction : Action
    {
        private bool m_ExecutionFired;
        private ulong m_ProvisionalTarget;

        public override bool OnStart(ServerCharacter serverCharacter)
        {
            ulong target = (Data.TargetIds != null && Data.TargetIds.Length > 0) ? Data.TargetIds[0] : serverCharacter.TargetId.Value;
            IDamageable foe = DetectFoe(serverCharacter, target);
            if (foe != null)
            {
                m_ProvisionalTarget = foe.NetworkObjectId;
                Data.TargetIds = new ulong[] { foe.NetworkObjectId };
            }

            // 立刻转向正确的方向
            if (Data.Direction != Vector3.zero)
            {
                serverCharacter.physicsWrapper.Transform.forward = Data.Direction;
            }

            serverCharacter.serverAnimationHandler.NetworkAnimator.SetTrigger(Config.Anim);
            serverCharacter.clientCharacter.ClientPlayActionRpc(Data);
            return true;
        }

        public override void Reset()
        {
            base.Reset();
            m_ExecutionFired = false;
            m_ProvisionalTarget = 0;
            m_ImpactPlayed = false;
            m_SpawnedGraphics = null;
        }

        public override bool OnUpdate(ServerCharacter clientCharacter)
        {
            if (!m_ExecutionFired && (Time.time - TimeStarted) >= Config.ExecTimeSeconds)
            {
                m_ExecutionFired = true;
                var foe = DetectFoe(clientCharacter, m_ProvisionalTarget);
                if (foe != null)
                {
                    foe.ReceiveHP(clientCharacter, -Config.Amount);
                }
            }

            return true;
        }

        /// <summary>
        /// 返回我们击中的敌人的 ServerCharacter；如果没找到则返回 null。
        /// </summary>
        /// <returns></returns>
        private IDamageable DetectFoe(ServerCharacter parent, ulong foeHint = 0)
        {
            return GetIdealMeleeFoe(Config.IsFriendly ^ parent.IsNpc, parent.physicsWrapper.DamageCollider, Config.Range, foeHint);
        }

        /// <summary>
        /// 供 Action 执行近战攻击时使用的工具函数。做一次近战命中检测，
        /// 然后遍历结果找出存活的目标，优先选择传入的“提示敌人”。
        /// </summary>
        /// <param name="isNPC">攻击者是 NPC 时为 true（因此应该打玩家）。反过来则为 false。</param>
        /// <param name="ourCollider">发起攻击的 GameObject 的碰撞体。</param>
        /// <param name="meleeRange">检测敌人的范围，单位米。</param>
        /// <param name="preferredTargetNetworkId">我们优先选择的目标的 NetworkObjectId；没有偏好则传 0。</param>
        /// <returns>理想目标的 IDamageable；如果没有找到有效目标则返回 null。</returns>
        public static IDamageable GetIdealMeleeFoe(bool isNPC, Collider ourCollider, float meleeRange, ulong preferredTargetNetworkId)
        {
            RaycastHit[] results;
            int numResults = ActionUtils.DetectMeleeFoe(isNPC, ourCollider, meleeRange, out results);

            IDamageable foundFoe = null;

            // 被射线检测击中的物体都应该带有 IDamageable 组件，所以我们可以取到它，判断是否是合适的目标。
            // 我们总是优先选择被提示的敌人。如果它还在范围内，就应该由它承受伤害，因为客户端表现系统
            // 会在它身上播放受击反应（以免产生歧义）。
            for (int i = 0; i < numResults; i++)
            {
                var damageable = results[i].collider.GetComponent<IDamageable>();
                if (damageable != null && damageable.IsDamageable() &&
                    (damageable.NetworkObjectId == preferredTargetNetworkId || foundFoe == null))
                {
                    foundFoe = damageable;
                }
            }

            return foundFoe;
        }
    }
}
