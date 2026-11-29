using SparkAge.Controller.Network;
using SparkAge.Framework;
using SparkAge.View.UI;
using UnityEngine;

public class Main : MonoBehaviour
{
    void Start()
    {
        LocalPlayerProfile.Reset();
        LocalPlayerProfile.DeleteLegacySave();
        GameSettings.Load();

        // 组合根：UI 管理器在这里创建，并显式交给需要它的对象
        UIManager ui = new UIManager();

        if (NetworkMgr.Instance != null)
            NetworkMgr.Instance.SetUI(ui);
        else
            Debug.LogError("Main: 场景里没有 NetworkMgr，UI 无法注入");

        ui.ShowPanel<LoginPanel>();
    }
}
