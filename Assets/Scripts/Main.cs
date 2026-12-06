using SparkAge.Client;
using SparkAge.Controller.Network;
using SparkAge.Framework;
using SparkAge.View.UI;
using UnityEngine;

public class Main : MonoBehaviour
{
    /// <summary>
    /// 跨场景复用的 UI 管理器。UIManager 的 Canvas 是 DontDestroyOnLoad 的，
    /// 每次回大厅重载 BeginScene 都新建一个会留下多份 Canvas（旧的全屏底色会盖住 3D 世界）。
    /// </summary>
    private static UIManager sharedUI;

    void Start()
    {
        GameSettings.Load();

        // 组合根：客户端服务在这里创建，并显式注入给需要它的对象
        PlayerProfile profile = new PlayerProfile();
        AudioMgr audio = FindObjectOfType<AudioMgr>();

        if (audio == null)
            Debug.LogError("Main: 场景里没有 AudioMgr，音量设置不会生效");

        if (sharedUI == null)
            sharedUI = new UIManager(profile, audio);

        UIManager ui = sharedUI;

        if (NetworkMgr.Instance != null)
            NetworkMgr.Instance.SetUI(ui);
        else
            Debug.LogError("Main: 场景里没有 NetworkMgr，UI 无法注入");

        ui.ShowPanel<LoginPanel>();
    }
}
