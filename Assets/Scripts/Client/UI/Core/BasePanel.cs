using UnityEngine;

namespace SparkAge.View.UI
{
    /// <summary>
    /// 所有面板的基类。
    /// 面板由 <see cref="UIManager"/> 创建并注入自身，面板内部不再访问全局单例。
    /// </summary>
    public abstract class BasePanel : MonoBehaviour
    {
        /// <summary>所属的面板管理器，由 UIManager 在创建时注入</summary>
        protected internal UIManager UI { get; private set; }

        public void Bind(UIManager ui) => UI = ui;

        protected abstract void Init();

        protected virtual void Start()
        {
            Init();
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
