using SparkAge.Client;
using SparkAge.Controller;
using SparkAge.View.UI.World;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SparkAge.View.UI
{
    /// <summary>
    /// 面板管理器：负责创建、显示、隐藏面板。
    /// 实例由 <see cref="Main"/> 创建，并显式注入给需要它的对象；这里不再提供全局单例。
    /// </summary>
    public class UIManager
    {
        readonly Transform canvas;
        readonly Dictionary<string, BasePanel> panelDic = new();

        public Transform CanvasRect => canvas;

        /// <summary>世界血条层（挂在 Canvas/HealthBarRoot 上，由本类创建）</summary>
        public WorldHealthBarLayer WorldBars { get; private set; }

        /// <summary>音频总控（由 Main 注入）</summary>
        public AudioMgr Audio { get; }
        /// <summary>本机玩家资料（由 Main 注入）</summary>
        public PlayerProfile Profile { get; }

        public IUIInput UIInput { get; private set; }
        public void SetUIInput(IUIInput uiInput) => UIInput = uiInput;

        public bool IsPointerOverUI =>
            EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        public UIManager(PlayerProfile profile, AudioMgr audio)
        {
            Profile = profile;
            Audio = audio;

            GameObject canvasObj = Object.Instantiate(Resources.Load<GameObject>("Prefabs/UI/Canvas"));
            canvas = canvasObj.transform;
            Object.DontDestroyOnLoad(canvasObj);

            // 世界血条统一归 UI 管：挂到 Canvas 的 HealthBarRoot 上
            Transform barRoot = canvas.Find("HealthBarRoot");
            if (barRoot != null)
                WorldBars = barRoot.gameObject.AddComponent<WorldHealthBarLayer>();
            else
                Debug.LogError("UIManager: Canvas 下找不到 HealthBarRoot，血条不会显示");
        }

        /// <summary>取面板并显示（不存在则创建；预制体缺失时返回 null）</summary>
        public T ShowPanel<T>() where T : BasePanel
        {
            T panel = GetOrCreate<T>(out _);
            if (panel == null)
                return null;

            panel.ShowMe();
            return panel;
        }

        /// <summary>取面板但不改变显示状态（不存在则创建并隐藏；预制体缺失时返回 null）</summary>
        public T GetPanel<T>() where T : BasePanel
        {
            T panel = GetOrCreate<T>(out bool created);
            if (panel == null)
                return null;

            if (created)
                panel.HideMe();
            return panel;
        }

        public void HidePanel<T>() where T : BasePanel
        {
            if (panelDic.TryGetValue(typeof(T).Name, out BasePanel panel))
                panel.HideMe();
        }

        public void CloseAllPanel()
        {
            foreach (var panel in panelDic.Values)
                panel.HideMe();
        }

        T GetOrCreate<T>(out bool created) where T : BasePanel
        {
            string panelName = typeof(T).Name;

            if (panelDic.TryGetValue(panelName, out BasePanel cached))
            {
                created = false;
                return (T)cached;
            }

            GameObject prefab = Resources.Load<GameObject>("Prefabs/UI/" + panelName);
            if (prefab == null)
            {
                Debug.LogError($"UIManager: 缺少面板预制体 Prefabs/UI/{panelName}");
                created = false;
                return null;
            }

            GameObject obj = Object.Instantiate(prefab);
            obj.transform.SetParent(canvas, false);

            T panel = obj.GetComponent<T>();
            if (panel == null)
                panel = obj.AddComponent<T>();

            panel.Bind(this);
            panel.EnsureInit();
            panelDic[panelName] = panel;

            created = true;
            return panel;
        }
    }
}
