using UnityEngine;

namespace SparkAge.Controller
{
    /// <summary>
    /// 动画看门狗：Animating 阶段正常由动画完成事件解开，
    /// 但协程一旦被打断（目标对象被销毁、场景切换、异常）完成事件就不会来，
    /// 此时输入会被永久锁住。这里给一个上限，超时强制回到正常阶段。
    /// </summary>
    public partial class GameController
    {
        /// <summary>单个演出的最长等待时间（秒），超过就认为动画没播完</summary>
        [SerializeField] float maxAnimationSeconds = 6f;

        private float animatingTimer;

        private void TickAnimationWatchdog()
        {
            if (flow.Phase != GamePhase.Animating)
            {
                animatingTimer = 0f;
                return;
            }

            animatingTimer += Time.deltaTime;

            if (animatingTimer < Mathf.Max(0.5f, maxAnimationSeconds))
                return;

            animatingTimer = 0f;
            Debug.LogWarning($"[Anim] 动画超过 {maxAnimationSeconds} 秒未结束，强制解锁输入");

            RecoverPhase();
        }
    }
}
