using System;
using UnityEngine;
using VContainer.Unity;

namespace Unity.BossRoom.Gameplay.GameState
{
    public enum GameState
    {
        MainMenu,
        CharSelect,
        BossRoom,
        PostGame
    }

    /// <summary>
    /// 一个特殊的组件，表示一个离散的游戏状态（GameState）及其依赖项。它提供的特殊能力是：
    /// 保证同一时刻只会有一个这样的 GameState 在运行。
    /// </summary>
    /// <remarks>
    /// 问：GameState 与场景（Scene）之间是什么关系？
    /// 答：状态与场景之间是一对多的关系。也就是说，每个场景都恰好对应一个状态，
    ///     但同一个状态可以存在于多个场景中。
    /// 问：状态转换是如何发生的？
    /// 答：它们是由服务器代码中调用 NetworkManager.SceneManager.LoadScene 隐式驱动的。这一点
    ///     很重要，因为如果状态转换与场景转换是分开驱动的，那么关心自己在哪个场景中运行的状态，
    ///     就需要小心地把自身逻辑与场景加载同步起来。
    /// 问：一共有多少个 GameStateBehaviour？
    /// 答：服务器上恰好一个，客户端上恰好一个（在主机（host）上，服务器端与客户端的 GameStateBehaviour 会
    ///     同时运行，与其他联网预制体（prefab）相同）。
    /// 问：如果这些都是 MonoBehaviour，那如何做到让单个状态跨多个场景持续存在？
    /// 答：把你的 Persists 属性设为 true。如果你切换到另一个具有相同游戏状态的场景，那么
    ///     当前的 GameState 对象会继续存活，而新场景中的那个实例会自动销毁，为它腾出位置。
    ///
    /// 重要提示：我们假定每个场景都有一个 GameState 对象。如果没有，那么某个持久化的游戏状态
    /// 可能会超出它的生命周期（因为没有后继状态来清理它）。
    /// </remarks>
    public abstract class GameStateBehaviour : LifetimeScope
    {
        /// <summary>
        /// 该 GameState 是否会跨多个场景持续存在？
        /// </summary>
        public virtual bool Persists
        {
            get { return false; }
        }

        /// <summary>
        /// 它表示哪个 GameState。某个状态的服务器端与客户端实现应始终返回相同的枚举值。
        /// </summary>
        public abstract GameState ActiveState { get; }

        /// <summary>
        /// 这是唯一的当前激活的 GameState 对象。只能有一个。
        /// </summary>
        private static GameObject s_ActiveStateGO;

        protected override void Awake()
        {
            base.Awake();

            if (Parent != null)
            {
                Parent.Container.Inject(this);
            }
        }

        // Start 会在第一帧更新之前被调用
        protected virtual void Start()
        {
            if (s_ActiveStateGO != null)
            {
                if (s_ActiveStateGO == gameObject)
                {
                    //这里无事可做，如果我们已经是当前激活的状态对象。
                    return;
                }

                //在主机（host）上，这里可能返回客户端版本或服务器版本，但具体是哪个并不重要；
                //我们只关心它的类型以及它的持久化状态。
                var previousState = s_ActiveStateGO.GetComponent<GameStateBehaviour>();

                if (previousState.Persists && previousState.ActiveState == ActiveState)
                {
                    //我们需要为那个已存在的 DontDestroyOnLoad 状态腾出位置。
                    Destroy(gameObject);
                    return;
                }

                //否则，旧状态即将离去。要么它本来就不是持久化状态，要么它是持久化状态，
                //但我们属于另一种状态。两种情况下，我们都会替换掉它。
                Destroy(s_ActiveStateGO);
            }

            s_ActiveStateGO = gameObject;
            if (Persists)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        protected override void OnDestroy()
        {
            if (!Persists)
            {
                s_ActiveStateGO = null;
            }
        }
    }
}
