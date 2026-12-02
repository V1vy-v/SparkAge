using SparkAge.Client;
using SparkAge.Controller.Network;
using SparkAge.Framework;
using SparkAge.View.UI;
using UnityEngine;

public class Main : MonoBehaviour
{
    void Start()
    {
        GameSettings.Load();

        // 组合根：这里创建客户端服务，并显式注入给需要它们的对象
        PlayerProfile profile = new PlayerProfile();
        AudioMgr audio = FindObjectOfType<AudioMgr>();

        if (audio == null)
            Debug.LogError("Main: 场景里没有 AudioMgr，音量设置不会生效");

        UIManager ui = new UIManager(profile, audio);

        if (NetworkMgr.Instance != null)
            NetworkMgr.Instance.SetUI(ui);
        else
            Debug.LogError("Main: 场景里没有 NetworkMgr，UI 无法注入");

        ui.ShowPanel<LoginPanel>();
    }
}
