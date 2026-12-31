using System;

namespace Unity.BossRoom.Gameplay.GameplayObjects.Character.AI
{

    /// <summary>
    /// 所有 AIState 的基类
    /// </summary>
    public abstract class AIState
    {
        /// <summary>
        /// 表示该状态是否认为自己可以成为、或继续作为当前激活状态。
        /// </summary>
        /// <returns></returns>
        public abstract bool IsEligible();

        /// <summary>
        /// 每当该状态成为当前激活状态时被调用一次。
        /// （只有当 IsEligible() 对该状态返回过 true 时才会发生）
        /// </summary>
        public abstract void Initialize();

        /// <summary>
        /// 在该状态处于激活状态期间，每帧调用一次。在调用 Update() 之前，
        /// Initialize() 已经先被调用过
        /// </summary>
        public abstract void Update();

    }
}
