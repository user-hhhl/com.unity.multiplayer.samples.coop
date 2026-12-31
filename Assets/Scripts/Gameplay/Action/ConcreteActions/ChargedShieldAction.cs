using System;
using Unity.BossRoom.Gameplay.GameplayObjects.Character;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Assertions;

namespace Unity.BossRoom.Gameplay.Actions
{
    /// <summary>
    /// 一个防御型动作：角色进入抗伤状态。
    /// </summary>
    /// <remarks>
    /// 玩家可以按住这个技能的按钮来“蓄力”，让它效果更强。当蓄力时间达到 Description.ExecTimeSeconds 时，
    /// 蓄力达到最大值。如果玩家在此期间被敌人攻击，蓄力也会立刻停止。
    ///
    /// 一旦蓄力停止（无论什么原因），这个 Action 会再持续 Description.EffectTimeSeconds 的时间才结束。
    /// 在这段时间里，所有受到的伤害都会按 50% 到 100% 的比例减免，具体取决于蓄力了多少。
    ///
    /// 当这个 Action 蓄满力时，会提供一项特殊的额外收益：如果 Boss 试图踩踏这个角色，Boss 会被眩晕（Stunned）。
    /// </remarks>
    [CreateAssetMenu(menuName = "BossRoom/Actions/Charged Shield Action")]
    public partial class ChargedShieldAction : Action
    {
        /// <summary>
        /// 一旦停止蓄力就设置此值（无论什么原因）：
        /// - 玩家松开了按钮，
        /// - 我们被攻击了，
        /// - 或者达到了最大蓄力值。
        /// </summary>
        private float m_StoppedChargingUpTime = 0;

        public override bool OnStart(ServerCharacter serverCharacter)
        {
            if (m_Data.TargetIds != null && m_Data.TargetIds.Length > 0)
            {
                NetworkObject initialTarget = NetworkManager.Singleton.SpawnManager.SpawnedObjects[m_Data.TargetIds[0]];
                if (initialTarget)
                {
                    // 如果我们有目标，就面向它
                    serverCharacter.physicsWrapper.Transform.LookAt(initialTarget.transform.position);
                }
            }

            // 因为这个动作可以被玩家随意、快速地反复开启和停止，所以可能同时有多个该动作的副本在播放。
            // 这会导致一种情况：好几个即将结束的副本都触发了“结束”触发器，但动画器只会把它降下一次，
            // 于是触发器一直停留在触发状态。所以我们要确保结束触发器现在还没有被触发。（总之这是个好习惯。）
            serverCharacter.serverAnimationHandler.NetworkAnimator.ResetTrigger(Config.Anim2);

            // 触发“开始”触发器，启动动画循环！
            serverCharacter.serverAnimationHandler.NetworkAnimator.SetTrigger(Config.Anim);

            serverCharacter.clientCharacter.ClientPlayActionRpc(Data);
            return true;
        }

        public override void Reset()
        {
            base.Reset();
            m_ChargeGraphics = null;
            m_ShieldGraphics = null;
            m_StoppedChargingUpTime = 0;
        }

        private bool IsChargingUp()
        {
            return m_StoppedChargingUpTime == 0;
        }

        public override bool OnUpdate(ServerCharacter clientCharacter)
        {
            if (m_StoppedChargingUpTime == 0)
            {
                // 我们还没有显式停止蓄力……但如果已经达到最大蓄力值，就会隐式地停止
                if (TimeRunning >= Config.ExecTimeSeconds)
                {
                    StopChargingUp(clientCharacter);
                }
            }

            // 当蓄力结束且效果持续时间也过去后，我们就停止
            return m_StoppedChargingUpTime == 0 || Time.time < (m_StoppedChargingUpTime + Config.EffectDurationSeconds);
        }

        public override bool ShouldBecomeNonBlocking()
        {
            return m_StoppedChargingUpTime != 0;
        }

        private float GetPercentChargedUp()
        {
            return ActionUtils.GetPercentChargedUp(m_StoppedChargingUpTime, TimeRunning, TimeStarted, Config.ExecTimeSeconds);
        }

        public override void BuffValue(BuffableValue buffType, ref float buffedValue)
        {
            if (buffType == BuffableValue.PercentDamageReceived)
            {
                float percentChargedUp = GetPercentChargedUp();

                // 减伤比例初始为 50%（未蓄力时），然后根据蓄力程度逐渐提升到 100%
                float percentDamageReduction = 0.5f + ((percentChargedUp * percentChargedUp) / 2);

                // 既然已经知道要减免多少伤害，我们需要把 buffedValue 设成它的补数（因为这里要的是“造成多少伤害”，
                // 而不是“减免多少伤害”）。另外注意，我们不是直接 SET buffedValue……而是把我们的增益乘进当前值里。
                // 这样我们的 Action 就能和其他同样修改这个变量的 Action “叠加”。
                buffedValue *= 1 - percentDamageReduction;
            }
            else if (buffType == BuffableValue.ChanceToStunTramplers)
            {
                // 如果我们处于“满蓄力”状态，就眩晕试图踩踏我们的敌人！
                if (GetPercentChargedUp() >= 1)
                {
                    buffedValue = 1;
                }
            }
        }

        public override void OnGameplayActivity(ServerCharacter serverCharacter, GameplayActivity activityType)
        {
            // 对于这种特定类型的 Action，被攻击会立刻让你停止蓄力
            if (activityType == GameplayActivity.AttackedByEnemy || activityType == GameplayActivity.StoppedChargingUp)
            {
                StopChargingUp(serverCharacter);
            }
        }

        public override void Cancel(ServerCharacter serverCharacter)
        {
            StopChargingUp(serverCharacter);

            // 如果进入了无敌状态，就把无敌计数器减一
            if (Mathf.Approximately(GetPercentChargedUp(), 1f))
            {
                serverCharacter.serverAnimationHandler.NetworkAnimator.Animator.SetInteger(Config.OtherAnimatorVariable,
                    serverCharacter.serverAnimationHandler.NetworkAnimator.Animator.GetInteger(Config.OtherAnimatorVariable) - 1);
            }
        }

        private void StopChargingUp(ServerCharacter parent)
        {
            if (IsChargingUp())
            {
                m_StoppedChargingUpTime = Time.time;
                parent.clientCharacter.ClientStopChargingUpRpc(GetPercentChargedUp());

                parent.serverAnimationHandler.NetworkAnimator.SetTrigger(Config.Anim2);

                parent.serverAnimationHandler.NetworkAnimator.ResetTrigger(Config.Anim);

                // 告诉动画器控制器进入“无敌模式”（在此模式下我们不会因受击而畏缩）
                if (Mathf.Approximately(GetPercentChargedUp(), 1f))
                {
                    // 增加“无敌计数器”。我们用整数计数而不是布尔值，因为玩家可以在第一个护盾结束前
                    // 重新开启护盾，从而获得两层无敌。所以每个激活中的蓄力副本都会增加无敌计数器，
                    // 动画器控制器知道只要该值大于零，就不应该显示受击反应。
                    parent.serverAnimationHandler.NetworkAnimator.Animator.SetInteger(Config.OtherAnimatorVariable,
                        parent.serverAnimationHandler.NetworkAnimator.Animator.GetInteger(Config.OtherAnimatorVariable) + 1);
                }
            }
        }

        public override bool OnStartClient(ClientCharacter clientCharacter)
        {
            Assert.IsTrue(Config.Spawns.Length == 2, $"Found {Config.Spawns.Length} spawns for action {name}. Should be exactly 2: a charge-up particle and a fully-charged particle");

            base.OnStartClient(clientCharacter);
            m_ChargeGraphics = InstantiateSpecialFXGraphic(Config.Spawns[0], clientCharacter.transform, true);
            return true;
        }
    }
}
