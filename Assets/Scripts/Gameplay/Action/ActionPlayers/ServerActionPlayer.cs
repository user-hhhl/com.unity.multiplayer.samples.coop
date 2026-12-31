using System.Collections.Generic;
using Unity.BossRoom.Gameplay.GameplayObjects;
using Unity.BossRoom.Gameplay.GameplayObjects.Character;
using UnityEngine;
using UnityEngine.Pool;

namespace Unity.BossRoom.Gameplay.Actions
{
    /// <summary>
    /// 负责回放来自用户的动作输入的类。
    /// </summary>
    public class ServerActionPlayer
    {
        private ServerCharacter m_ServerCharacter;

        private ServerCharacterMovement m_Movement;

        private List<Action> m_Queue;

        private List<Action> m_NonBlockingActions;

        private Dictionary<ActionID, float> m_LastUsedTimestamps;

        /// <summary>
        /// 为了防止动作队列无限增长，我们把队列的播放时间上限限制为这个秒数。我们只能估算
        /// 队列的时间长度，因为动作可以无限期地阻塞。但这仍然是一个有用的估算，能防止
        /// 我们堆积大量的小动作。
        /// </summary>
        private const float k_MaxQueueTimeDepth = 1.6f;

        private ActionRequestData m_PendingSynthesizedAction = new ActionRequestData();
        private bool m_HasPendingSynthesizedAction;

        public ServerActionPlayer(ServerCharacter serverCharacter)
        {
            m_ServerCharacter = serverCharacter;
            m_Movement = serverCharacter.Movement;
            m_Queue = new List<Action>();
            m_NonBlockingActions = new List<Action>();
            m_LastUsedTimestamps = new Dictionary<ActionID, float>();
        }

        /// <summary>
        /// 执行一系列动作。
        /// </summary>
        public void PlayAction(ref ActionRequestData action)
        {
            if (!action.ShouldQueue && m_Queue.Count > 0 &&
                (m_Queue[0].Config.ActionInterruptible ||
                    m_Queue[0].Config.CanBeInterruptedBy(action.ActionID)))
            {
                ClearActions(false);
            }

            if (GetQueueTimeDepth() >= k_MaxQueueTimeDepth)
            {
                // 队列（按执行时间计算）已经太长了，放不下更多动作，所以必须丢弃这个动作。
                return;
            }

            var newAction = ActionFactory.CreateActionFromData(ref action);
            m_Queue.Add(newAction);
            if (m_Queue.Count == 1) { StartAction(); }
        }

        public void ClearActions(bool cancelNonBlocking)
        {
            if (m_Queue.Count > 0)
            {
                // 因为这个动作被取消了，我们不希望玩家还要等 Description.ReuseTimeSeconds
                // 才能重新开始它。它应该能立刻重新施放！
                m_LastUsedTimestamps.Remove(m_Queue[0].ActionID);
                m_Queue[0].Cancel(m_ServerCharacter);
            }

            // 清空动作队列
            {
                var removedActions = ListPool<Action>.Get();

                foreach (var action in m_Queue)
                {
                    removedActions.Add(action);
                }

                m_Queue.Clear();

                foreach (var action in removedActions)
                {
                    TryReturnAction(action);
                }

                ListPool<Action>.Release(removedActions);
            }


            if (cancelNonBlocking)
            {
                var removedActions = ListPool<Action>.Get();

                foreach (var action in m_NonBlockingActions)
                {
                    action.Cancel(m_ServerCharacter);
                    removedActions.Add(action);
                }
                m_NonBlockingActions.Clear();

                foreach (var action in removedActions)
                {
                    TryReturnAction(action);
                }

                ListPool<Action>.Release(removedActions);
            }
        }

        /// <summary>
        /// 如果有动作正在激活，则填充 data 参数并返回 true；如果没有激活的动作，则返回 false。
        /// 这里只指阻塞中的动作！（后台可能同时运行着多个非阻塞动作，此时仍会返回 false）。
        /// </summary>
        public bool GetActiveActionInfo(out ActionRequestData data)
        {
            if (m_Queue.Count > 0)
            {
                data = m_Queue[0].Data;
                return true;
            }
            else
            {
                data = new ActionRequestData();
                return false;
            }
        }

        /// <summary>
        /// 判断某个动作现在能否播放，或者它会因为最近刚用过而自动失败。
        /// （也就是说：距离上次使用还没过完它的 ReuseTimeSeconds。）
        /// </summary>
        /// <param name="actionID">我们想执行的动作</param>
        /// <returns>如果动作现在可以执行则返回 true；如果必须再等一段时间才能执行则返回 false</returns>
        public bool IsReuseTimeElapsed(ActionID actionID)
        {
            if (m_LastUsedTimestamps.TryGetValue(actionID, out float lastTimeUsed))
            {
                var abilityConfig = GameDataSource.Instance.GetActionPrototypeByID(actionID).Config;

                float reuseTime = abilityConfig.ReuseTimeSeconds;
                if (reuseTime > 0 && Time.time - lastTimeUsed < reuseTime)
                {
                    // 还需要更多时间！
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 返回当前正在运行的 Action 数量。包括所有非阻塞 Action，
        /// 以及队列头部那一个阻塞中的 Action（如果存在）。
        /// </summary>
        public int RunningActionCount
        {
            get
            {
                return m_NonBlockingActions.Count + (m_Queue.Count > 0 ? 1 : 0);
            }
        }

        /// <summary>
        /// 启动队列头部的动作（如果有的话）。
        /// </summary>
        private void StartAction()
        {
            if (m_Queue.Count > 0)
            {
                float reuseTime = m_Queue[0].Config.ReuseTimeSeconds;
                if (reuseTime > 0
                    && m_LastUsedTimestamps.TryGetValue(m_Queue[0].ActionID, out float lastTimeUsed)
                    && Time.time - lastTimeUsed < reuseTime)
                {
                    // 我们最近已经启动过这个动作了
                    AdvanceQueue(false); // 注意：如果队列里还有内容，这会递归调用 StartAction()……
                    return;              // ……所以这里不要再做任何其他事情
                }

                int index = SynthesizeTargetIfNecessary(0);
                SynthesizeChaseIfNecessary(index);

                m_Queue[0].TimeStarted = Time.time;
                bool play = m_Queue[0].OnStart(m_ServerCharacter);
                if (!play)
                {
                    // 在 "Start" 方法里就退出的动作，按设计不会调用它们的 End 方法。
                    AdvanceQueue(false); // 注意：如果队列里还有内容，这会递归调用 StartAction()……
                    return;              // ……所以这里不要再做任何其他事情
                }

                // 如果这个 Action 可被中断，意味着移动会打断它……所以角色必须站着不动！
                // 因此在开始之前，先停止当前正在进行的任何移动
                if (m_Queue[0].Config.ActionInterruptible && !m_Movement.IsPerformingForcedMovement())
                {
                    m_Movement.CancelMove();
                }

                // 记录我们成功使用这个 Action 的时刻！
                m_LastUsedTimestamps[m_Queue[0].ActionID] = Time.time;

                if (m_Queue[0].Config.ExecTimeSeconds == 0 && m_Queue[0].Config.BlockingMode == BlockingModeType.OnlyDuringExecTime)
                {
                    // 这是一个没有执行时间的非阻塞动作。它不应该停留在队列头部（哪怕一帧都不行），
                    // 因为如果在这期间有新的 Action 进来，它可能会被清掉。
                    m_NonBlockingActions.Add(m_Queue[0]);
                    AdvanceQueue(false); // 注意：如果队列里还有内容，这会递归调用 StartAction()……
                    return;              // ……所以这里不要再做任何其他事情
                }
            }
        }

        /// <summary>
        /// 如有必要，为队列头部的动作合成一个 Chase（追击）Action（基础动作必须有目标，
        /// 并且设置了 ShouldClose 标志）。队列为空时不能调用此方法。
        /// </summary>
        /// <returns>正在处理的 Action 的新索引。</returns>
        private int SynthesizeChaseIfNecessary(int baseIndex)
        {
            Action baseAction = m_Queue[baseIndex];

            if (baseAction.Data.ShouldClose && baseAction.Data.TargetIds != null)
            {
                ActionRequestData data = new ActionRequestData
                {
                    ActionID = GameDataSource.Instance.GeneralChaseActionPrototype.ActionID,
                    TargetIds = baseAction.Data.TargetIds,
                    Amount = baseAction.Config.Range
                };
                baseAction.Data.ShouldClose = false; // 这个只能做一次！
                Action chaseAction = ActionFactory.CreateActionFromData(ref data);
                m_Queue.Insert(baseIndex, chaseAction);
                return baseIndex + 1;
            }
            return baseIndex;
        }

        /// <summary>
        /// 指向性技能应当隐式地设置角色当前的目标（如果还没设置的话）。
        /// </summary>
        /// <param name="baseIndex">基础动作在 m_Queue 中的新索引</param>
        /// <returns></returns>
        private int SynthesizeTargetIfNecessary(int baseIndex)
        {
            Action baseAction = m_Queue[baseIndex];
            var targets = baseAction.Data.TargetIds;

            if (targets != null &&
                targets.Length == 1 &&
                targets[0] != m_ServerCharacter.TargetId.Value)
            {
                // 如果这是一个指向性技能（只请求了一个目标），并且它与我们当前的目标不同，
                // 那么我们就合成一个 TargetAction 来切换目标。

                ActionRequestData data = new ActionRequestData
                {
                    ActionID = GameDataSource.Instance.GeneralTargetActionPrototype.ActionID,
                    TargetIds = baseAction.Data.TargetIds
                };

                // 这不应该重复执行，因为下次基础 Action 轮到播放时，它的 Target
                // 和 NetState 中的当前目标应该已经一致了。
                Action targetAction = ActionFactory.CreateActionFromData(ref data);
                m_Queue.Insert(baseIndex, targetAction);
                return baseIndex + 1;
            }

            return baseIndex;
        }

        /// <summary>
        /// 可选地结束当前正在播放的动作，并前进到下一个要播放的 Action。
        /// </summary>
        /// <param name="endRemoved">如果为 true，对移除的元素调用 End。</param>
        private void AdvanceQueue(bool endRemoved)
        {
            if (m_Queue.Count > 0)
            {
                if (endRemoved)
                {
                    m_Queue[0].End(m_ServerCharacter);
                    if (m_Queue[0].ChainIntoNewAction(ref m_PendingSynthesizedAction))
                    {
                        m_HasPendingSynthesizedAction = true;
                    }
                }
                var action = m_Queue[0];
                m_Queue.RemoveAt(0);
                TryReturnAction(action);
            }

            // 现在启动新的 Action！……除非我们有一个待处理的 Action 会取代它
            if (!m_HasPendingSynthesizedAction || m_PendingSynthesizedAction.ShouldQueue)
            {
                StartAction();
            }
        }

        private void TryReturnAction(Action action)
        {
            if (m_Queue.Contains(action))
            {
                return;
            }

            if (m_NonBlockingActions.Contains(action))
            {
                return;
            }

            ActionFactory.ReturnAction(action);
        }

        public void OnUpdate()
        {
            if (m_HasPendingSynthesizedAction)
            {
                m_HasPendingSynthesizedAction = false;
                PlayAction(ref m_PendingSynthesizedAction);
            }

            if (m_Queue.Count > 0 && m_Queue[0].ShouldBecomeNonBlocking())
            {
                // 当前激活的动作不再阻塞，意味着它应该从阻塞队列移到非阻塞队列。
                // （例如我们用它来处理投射物攻击：投射物可以继续飞行，同时玩家可以在此期间排入其他动作。）
                m_NonBlockingActions.Add(m_Queue[0]);
                AdvanceQueue(false);
            }

            // 如果存在阻塞动作，就更新它
            if (m_Queue.Count > 0)
            {
                if (!UpdateAction(m_Queue[0]))
                {
                    AdvanceQueue(true);
                }
            }

            // 如果存在非阻塞动作，也更新它们！我们按逆序遍历，方便移除已到期的动作。
            for (int i = m_NonBlockingActions.Count - 1; i >= 0; --i)
            {
                Action runningAction = m_NonBlockingActions[i];
                if (!UpdateAction(runningAction))
                {
                    // 它已经结束了！
                    runningAction.End(m_ServerCharacter);
                    m_NonBlockingActions.RemoveAt(i);
                    TryReturnAction(runningAction);
                }
            }
        }

        /// <summary>
        /// 调用指定 Action 的 Update()，并判断该动作是否还存活。
        /// </summary>
        /// <returns>如果动作仍然活跃返回 true，如果已经结束返回 false</returns>
        private bool UpdateAction(Action action)
        {
            bool keepGoing = action.OnUpdate(m_ServerCharacter);
            bool expirable = action.Config.DurationSeconds > 0f; // 非正值是一个哨兵值，表示持续时间无限。
            var timeElapsed = Time.time - action.TimeStarted;
            bool timeExpired = expirable && timeElapsed >= action.Config.DurationSeconds;
            return keepGoing && !timeExpired;
        }

        /// <summary>
        /// 队列中剩余的所有 Action 播放完需要多少时间？这里累加的是每个 Action 阻塞的时间，
        /// 与每个 Action 的持续时间不同。注意这是一个估算值。Action 如果愿意，可以无限期地阻塞队列。
        /// </summary>
        /// <returns>队列的总“时间深度”，即如果不再添加新动作，播放完需要多少秒。</returns>
        private float GetQueueTimeDepth()
        {
            if (m_Queue.Count == 0) { return 0; }

            float totalTime = 0;
            foreach (var action in m_Queue)
            {
                var info = action.Config;
                float actionTime = info.BlockingMode == BlockingModeType.OnlyDuringExecTime ? info.ExecTimeSeconds :
                                    info.BlockingMode == BlockingModeType.EntireDuration ? info.DurationSeconds :
                                    throw new System.Exception($"Unrecognized blocking mode: {info.BlockingMode}");
                totalTime += actionTime;
            }

            return totalTime - m_Queue[0].TimeRunning;
        }

        public void CollisionEntered(Collision collision)
        {
            if (m_Queue.Count > 0)
            {
                m_Queue[0].CollisionEntered(m_ServerCharacter, collision);
            }
        }

        /// <summary>
        /// 让所有激活中的 Action 有机会修改某项玩法变量。
        /// </summary>
        /// <remarks>
        /// 注意：它同时处理正向修改（通常叫“增益 / buffs”）和负向修改（“减益 / debuffs”）。
        /// </remarks>
        /// <param name="buffType">正在计算的是哪种玩法变量</param>
        /// <returns>该变量的最终（“受增益影响后”）值</returns>
        public float GetBuffedValue(Action.BuffableValue buffType)
        {
            float buffedValue = Action.GetUnbuffedValue(buffType);
            if (m_Queue.Count > 0)
            {
                m_Queue[0].BuffValue(buffType, ref buffedValue);
            }
            foreach (var action in m_NonBlockingActions)
            {
                action.BuffValue(buffType, ref buffedValue);
            }
            return buffedValue;
        }

        /// <summary>
        /// 通知所有激活中的 Action：某个特定的玩法事件发生了（比如被击中、受到治疗、死亡等）。
        /// Action 可以据此改变自己的行为。
        /// </summary>
        /// <param name="activityThatOccurred">发生的事件类型</param>
        public virtual void OnGameplayActivity(Action.GameplayActivity activityThatOccurred)
        {
            if (m_Queue.Count > 0)
            {
                m_Queue[0].OnGameplayActivity(m_ServerCharacter, activityThatOccurred);
            }
            foreach (var action in m_NonBlockingActions)
            {
                action.OnGameplayActivity(m_ServerCharacter, activityThatOccurred);
            }
        }


        /// <summary>
        /// 取消当前正在运行的、指定 ActionLogic 的第一个实例；如果 cancelAll 为 true，则取消全部实例。
        /// 先搜索正在运行的非阻塞动作，再看队列头部的动作。
        /// </summary>
        /// <param name="logic">要取消的 ActionLogic</param>
        /// <param name="cancelAll">为 true 取消所有实例；为 false 只取消第一个正在运行的实例。</param>
        /// <param name="exceptThis">如果设置了，会跳过这个 Action（用于动作取消自身其他实例的情况）。</param>
        public void CancelRunningActionsByLogic(ActionLogic logic, bool cancelAll, Action exceptThis = null)
        {
            for (int i = m_NonBlockingActions.Count - 1; i >= 0; --i)
            {
                var action = m_NonBlockingActions[i];
                if (action.Config.Logic == logic && action != exceptThis)
                {
                    action.Cancel(m_ServerCharacter);
                    m_NonBlockingActions.RemoveAt(i);
                    TryReturnAction(action);
                    if (!cancelAll) { return; }
                }
            }

            if (m_Queue.Count > 0)
            {
                var action = m_Queue[0];
                if (action.Config.Logic == logic && action != exceptThis)
                {
                    action.Cancel(m_ServerCharacter);
                    m_Queue.RemoveAt(0);
                    TryReturnAction(action);
                }
            }
        }
    }
}
