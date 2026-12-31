using System;
using System.Collections.Generic;
using Unity.BossRoom.Gameplay.GameplayObjects;
using Unity.BossRoom.Gameplay.GameplayObjects.Character;
using Unity.BossRoom.VisualEffects;
using Unity.Netcode;
using UnityEngine;
using BlockingMode = Unity.BossRoom.Gameplay.Actions.BlockingModeType;

namespace Unity.BossRoom.Gameplay.Actions
{
    /// <summary>
    /// 所有 Action（动作 / 技能）都继承自这个抽象父类。
    /// </summary>
    /// <remarks>
    /// Action 系统是一个通用机制，让角色能够以“联网同步”的方式“做事情”。Action 包括从最基础的普通攻击，
    /// 到弓箭手“齐射”这种花哨技能，甚至包括拉杆这类普通交互。
    /// 每个 ActionLogic 枚举值都对应本类的一个具体子类。
    /// 一个角色同一时间只会有一个激活的 Action（也叫“阻塞中”的 Action），但可以同时存在多个 Action：
    /// 后续的 Action 排在当前 Action 后面等待，另外还可能有“非阻塞”的 Action 在后台运行。详见 ActionPlayer.cs。
    ///
    /// Action 的生命周期流程：
    /// 初始：Start()
    /// 每帧：ShouldBecomeNonBlocking()（仅当 Action 处于阻塞状态时调用），然后 Update()
    /// 结束时：End() 或 Cancel()
    /// 结束之后：ChainIntoNewAction()（仅当 Action 是阻塞的，且是调用 End() 结束而不是 Cancel() 时才调用）
    ///
    /// 注意：如果 Start() 返回 false，则不会再对这个 Action 调用任何其他函数，连 End() 都不会调用。
    ///
    /// 这套 Action 系统并没有设计成通用、可提取给其他项目复用的形式——阅读代码时请记住这一点。
    /// 一个更好的 Action 系统应该对游戏策划更友好、更易定制，并允许更多玩法“涌现”；它应该能定义更小的原子化步骤、
    /// 有通用方式读写角色数据，性能也应该更好（因为 Action 数量会随角色数和同时进行的动作数增长）。
    /// </remarks>
    public abstract class Action : ScriptableObject
    {
        /// <summary>
        /// GameDataSource 中动作原型数组的下标。由 GameDataSource 类在运行时设置。
        /// 如果当前 Action 本身不是原型，则保存它引用的原型的动作 ID。
        /// 这个字段用于以一种能通过网络发送的方式标识 Action。
        /// </summary>
        [NonSerialized]
        public ActionID ActionID;

        /// <summary>
        /// 默认的受击反应动画；多个不同的 ActionFX 都会用到它。
        /// </summary>
        public const string k_DefaultHitReact = "HitReact1";


        protected ActionRequestData m_Data;

        /// <summary>
        /// 该 Action 启动的时间（取自 Time.time，单位秒）。由 ActionPlayer 或 ActionVisualization 设置。
        /// </summary>
        public float TimeStarted { get; set; }

        /// <summary>
        /// 该 Action 已经运行了多久（从 Start 被调用算起）——单位秒，通过 Time.time 计算。
        /// </summary>
        public float TimeRunning { get { return (Time.time - TimeStarted); } }

        /// <summary>
        /// 创建本 Action 时传入的请求数据。应当把它视为只读。
        /// </summary>
        public ref ActionRequestData Data => ref m_Data;

        /// <summary>
        /// 该动作的数据描述（配置）。
        /// </summary>
        public ActionConfig Config;

        public bool IsChaseAction => ActionID == GameDataSource.Instance.GeneralChaseActionPrototype.ActionID;
        public bool IsStunAction => ActionID == GameDataSource.Instance.StunnedActionPrototype.ActionID;
        public bool IsGeneralTargetAction => ActionID == GameDataSource.Instance.GeneralTargetActionPrototype.ActionID;

        /// <summary>
        /// 初始化。传入的 data 参数在此方法之后不应再被保留，因为本方法会接管它内部的内存。
        /// 必须由 ActionFactory 调用。
        /// </summary>
        public void Initialize(ref ActionRequestData data)
        {
            m_Data = data;
            ActionID = data.ActionID;
        }

        /// <summary>
        /// 在把 Action 归还对象池之前重置它。
        /// </summary>
        public virtual void Reset()
        {
            m_Data = default;
            ActionID = default;
            TimeStarted = 0;
        }

        /// <summary>
        /// 当 Action 真正开始播放时调用（可能由于排队，实际开始时间晚于创建时间）。
        /// </summary>
        /// <returns>如果 Action 最终决定不运行则返回 false，否则返回 true。</returns>
        public abstract bool OnStart(ServerCharacter serverCharacter);


        /// <summary>
        /// Action 运行期间每帧调用。
        /// </summary>
        /// <returns>返回 true 继续运行，返回 false 停止。如果配置了持续时间，Action 默认会在持续时间到期时停止。</returns>
        public abstract bool OnUpdate(ServerCharacter clientCharacter);

        /// <summary>
        /// 每帧（在 OnUpdate() 之前）对当前激活（“阻塞中”）的 Action 调用，询问它是否应该转为后台 Action。
        /// </summary>
        /// <returns>返回 true 转为非阻塞 Action，返回 false 保持阻塞状态。</returns>
        public virtual bool ShouldBecomeNonBlocking()
        {
            return Config.BlockingMode == BlockingModeType.OnlyDuringExecTime ? TimeRunning >= Config.ExecTimeSeconds : false;
        }

        /// <summary>
        /// 当 Action 自然结束时调用。默认只是调用 Cancel()。
        /// </summary>
        public virtual void End(ServerCharacter serverCharacter)
        {
            Cancel(serverCharacter);
        }

        /// <summary>
        /// 当 Action 被取消时调用。Action 应在此处清理所有仍在进行中的效果
        /// （例如：一个涉及移动的 Action 应当取消当前正在生效的移动）。
        /// </summary>
        public virtual void Cancel(ServerCharacter serverCharacter) { }

        /// <summary>
        /// 在 End() *之后* 调用。此时 Action 已经结束，意味着它的 Update() 等函数不会再被调用。
        /// 如果该 Action 想立刻衔接另一个 Action，可以在这里完成。新的 Action 将在下一次 Update() 时生效。
        ///
        /// 注意：被提前取消（Cancel）的 Action 不会调用此方法，只有正常调用 End() 的才会。
        /// </summary>
        /// <param name="newAction">要立刻切换过去的新 Action</param>
        /// <returns>如果有新 Action 则返回 true，否则返回 false</returns>
        public virtual bool ChainIntoNewAction(ref ActionRequestData newAction) { return false; }

        /// <summary>
        /// 当前激活（“阻塞中”）的 Action 在角色发生碰撞时调用。
        /// </summary>
        /// <param name="serverCharacter"></param>
        /// <param name="collision"></param>
        public virtual void CollisionEntered(ServerCharacter serverCharacter, Collision collision) { }

        public enum BuffableValue
        {
            PercentHealingReceived, // 未受增益时的值为 1.0。降到 0 表示“不受到治疗”，2 表示“治疗量翻倍”
            PercentDamageReceived,  // 未受增益时的值为 1.0。降到 0 表示“不受伤害”，2 表示“伤害翻倍”
            ChanceToStunTramplers,  // 未受增益时的值为 0。若大于 0，表示踩踏该角色的人被眩晕的概率
        }

        /// <summary>
        /// 对所有激活中的 Action 调用，让它们有机会修改某项玩法计算的结果。
        /// 注意：这个机制同时用于“增益（buff）”和“减益（debuff）”。
        /// </summary>
        /// <remarks>
        /// 在更复杂的、有大量增益/减益的游戏中，这个函数可能会被一个独立的 BuffRegistry 组件取代，
        /// 这样可以支持更花哨的特性（比如定义哪些效果可以“叠加”），还能提供一个 UI 列出当前影响角色的效果及其剩余时间。
        /// </remarks>
        /// <param name="buffType">正在计算的是哪种玩法变量</param>
        /// <param name="orgValue">原始（未受增益影响）的值</param>
        /// <param name="buffedValue">最终（受增益影响后）的值</param>
        public virtual void BuffValue(BuffableValue buffType, ref float buffedValue) { }

        /// <summary>
        /// 静态工具函数：返回某个 BuffableValue 的默认（“未受增益”）值。
        /// （这样做只是为了把所有常量集中在一个地方。）
        /// </summary>
        public static float GetUnbuffedValue(Action.BuffableValue buffType)
        {
            switch (buffType)
            {
                case BuffableValue.PercentDamageReceived: return 1;
                case BuffableValue.PercentHealingReceived: return 1;
                case BuffableValue.ChanceToStunTramplers: return 0;
                default: throw new System.Exception($"Unknown buff type {buffType}");
            }
        }

        public enum GameplayActivity
        {
            AttackedByEnemy,
            Healed,
            StoppedChargingUp,
            UsingAttackAction, // 在执行攻击 Action 之前的一瞬间调用
        }

        /// <summary>
        /// 对激活中的 Action 调用，通知它们发生了某个值得注意的玩法事件。
        /// </summary>
        /// <remarks>
        /// 当发生 AttackedByEnemy 或 Healed 这类 GameplayActivity 时，OnGameplayAction() 会在 BuffValue() 之前调用。
        /// </remarks>
        /// <param name="serverCharacter"></param>
        /// <param name="activityType"></param>
        public virtual void OnGameplayActivity(ServerCharacter serverCharacter, GameplayActivity activityType) { }



        /// <summary>
        /// 如果该 ActionFX 是在收到服务器确认之前就立刻开始运行的，则为 true。
        /// </summary>
        public bool AnticipatedClient { get; protected set; }

        /// <summary>
        /// 启动 ActionFX（客户端表现）。派生类如果希望立即结束且不调用自己的 Update，可以返回 false。
        /// </summary>
        /// <remarks>
        /// 派生类在自己的实现中一定要调用 base.OnStart()，但注意这会把 “Anticipated” 重置为 false。
        /// </remarks>
        /// <returns>返回 true 表示播放，返回 false 表示立刻清理掉。</returns>
        public virtual bool OnStartClient(ClientCharacter clientCharacter)
        {
            AnticipatedClient = false; // 一旦真正开始（收到服务器确认），就不再是“预演”的 Action 了
            TimeStarted = UnityEngine.Time.time;
            return true;
        }

        public virtual bool OnUpdateClient(ClientCharacter clientCharacter)
        {
            return ActionConclusion.Continue;
        }
        /// <summary>
        /// 当 ActionFX 播放结束时一定会调用 End。这里适合派生类放置收尾逻辑
        /// （比如一个持续存在的火焰 AOE 消失时播放“一阵烟”）。派生类不强制调用 base.End()；
        /// 默认实现只是调用 'Cancel'，用来处理 Cancel 和 End 行为相同的常见情况。
        /// </summary>
        public virtual void EndClient(ClientCharacter clientCharacter)
        {
            CancelClient(clientCharacter);
        }

        /// <summary>
        /// 当 ActionFX 被提前打断时调用 Cancel。它和 End 在逻辑上保持区分，是为了允许 Action 在被中断时
        /// 播放与正常完成时不同的表现。例如一个“蓄力射击”Action 可能在 End 里发射投射物，
        /// 而在 Cancel 里改为播放“踉跄”动画。
        /// </summary>
        public virtual void CancelClient(ClientCharacter clientCharacter) { }

        /// <summary>
        /// 这个 ActionFX 是否应该在拥有它的客户端上“预演”创建？
        /// </summary>
        /// <param name="clientCharacter">将播放该 ActionFX 的 ActionVisualization。</param>
        /// <param name="data">正发往服务器的请求数据</param>
        /// <returns>返回 true 表示 ActionVisualization 应在收到服务器回应之前，先在拥有者客户端上抢先创建 ActionFX。</returns>
        public static bool ShouldClientAnticipate(ClientCharacter clientCharacter, ref ActionRequestData data)
        {
            if (!clientCharacter.CanPerformActions) { return false; }

            var actionDescription = GameDataSource.Instance.GetActionPrototypeByID(data.ActionID).Config;

            // 对于设置了 ShouldClose 的动作，我们在本地检查距离。如果超出距离，就不应该预演，
            // 因为真正播放技能之前，需要先执行一个（由服务器合成的）ChaseAction（追击动作）。
            bool isTargetEligible = true;
            if (data.ShouldClose == true)
            {
                ulong targetId = (data.TargetIds != null && data.TargetIds.Length > 0) ? data.TargetIds[0] : 0;
                if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(targetId, out NetworkObject networkObject))
                {
                    float rangeSquared = actionDescription.Range * actionDescription.Range;
                    isTargetEligible = (networkObject.transform.position - clientCharacter.transform.position).sqrMagnitude < rangeSquared;
                }
            }

            // 目前除了 Target 动作外，所有 Action 都会预演；Target 动作在客户端只运行一个实例，
            // 由它自己负责动作预演。
            return isTargetEligible && actionDescription.Logic != ActionLogic.Target;
        }

        /// <summary>
        /// 当表现层收到动画事件时调用。
        /// </summary>
        public virtual void OnAnimEventClient(ClientCharacter clientCharacter, string id) { }

        /// <summary>
        /// 当该动作“蓄力”完成时调用。（只有少数几类动作有意义——其他动作不会调用。）
        /// </summary>
        /// <param name="finalChargeUpPercentage"></param>
        public virtual void OnStoppedChargingUpClient(ClientCharacter clientCharacter, float finalChargeUpPercentage) { }

        /// <summary>
        /// 工具函数：实例化 Spawns 列表中的所有特效图形。
        /// 如果 parentToOrigin 为 true，新图形会挂在 origin Transform 下作为子物体。
        /// 如果为 false，它们的位置/朝向相同，但不建立父子关系。
        /// </summary>
        protected List<SpecialFXGraphic> InstantiateSpecialFXGraphics(Transform origin, bool parentToOrigin)
        {
            var returnList = new List<SpecialFXGraphic>();
            foreach (var prefab in Config.Spawns)
            {
                if (!prefab) { continue; } // 跳过 prefab 列表中的空项
                returnList.Add(InstantiateSpecialFXGraphic(prefab, origin, parentToOrigin));
            }
            return returnList;
        }

        /// <summary>
        /// 工具函数：实例化 Spawns 列表中的某一个特效图形。
        /// 如果 parentToOrigin 为 true，新图形会挂在 origin Transform 下作为子物体。
        /// 如果为 false，它们的位置/朝向相同，但不建立父子关系。
        /// </summary>
        protected SpecialFXGraphic InstantiateSpecialFXGraphic(GameObject prefab, Transform origin, bool parentToOrigin)
        {
            if (prefab.GetComponent<SpecialFXGraphic>() == null)
            {
                throw new System.Exception($"One of the Spawns on action {this.name} does not have a SpecialFXGraphic component and can't be instantiated!");
            }
            var graphicsGO = GameObject.Instantiate(prefab, origin.transform.position, origin.transform.rotation, (parentToOrigin ? origin.transform : null));
            return graphicsGO.GetComponent<SpecialFXGraphic>();
        }

        /// <summary>
        /// 当该 Action 在客户端被“预演（anticipated）”时调用。例如：你是坦克的拥有者，你挥动锤子，
        /// 客户端会立刻收到这个调用（在等待服务器往返之前）。
        /// 重写此方法的子类一定要调用基类实现！
        /// </summary>
        public virtual void AnticipateActionClient(ClientCharacter clientCharacter)
        {
            AnticipatedClient = true;
            TimeStarted = UnityEngine.Time.time;

            if (!string.IsNullOrEmpty(Config.AnimAnticipation))
            {
                clientCharacter.OurAnimator.SetTrigger(Config.AnimAnticipation);
            }
        }

    }
}
