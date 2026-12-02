using UnityEngine;

namespace SparkAge.View.UI
{
    /// <summary>
    /// 所有面板的基类。
    /// 面板由 <see cref="UIManager"/> 创建并注入自身，面板内部不再访问全局单例。
    /// 初始化时机由 UIManager 控制（创建即 Init），不依赖 Start，避免"创建后被隐藏 → Start 永远不跑"。
    /// </summary>
    public abstract class BasePanel : MonoBehaviour
    {
        /// <summary>所属的面板管理器，由 UIManager 在创建时注入</summary>
        protected internal UIManager UI { get; private set; }

        bool initialized;

        public void Bind(UIManager ui) => UI = ui;

        protected abstract void Init();

        /// <summary>幂等初始化：UIManager 创建面板时调用，Start 只作兜底</summary>
        public void EnsureInit()
        {
            if (initialized)
                return;

            initialized = true;
            Init();
        }

        protected virtual void Start()
        {
            EnsureInit();
        }

        public virtual void ShowMe()
        {
            gameObject.SetActive(true);
        }
        public virtual void HideMe()
        {
            gameObject.SetActive(false);
        }
    }
}
