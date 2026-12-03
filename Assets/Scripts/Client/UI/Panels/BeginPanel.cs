using Mirror;
using SparkAge.Controller.Network;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SparkAge.View.UI
{
    public class BeginPanel : BasePanel
    {
        [SerializeField] TextMeshProUGUI txtNickName;
        public Button btnSetUp, btnJoin, btnSetting, btnQuit;
        [SerializeField] Button btnLoadGame;

        protected override void Init()
        {
            btnSetUp.onClick.AddListener(() =>
            {
                //创建房间
                NetworkMgr.Instance.StartHost();
            });
            btnJoin.onClick.AddListener(() =>
            {
                //加入房间->输入服务器地址（连接界面）
                UI.ShowPanel<ConnectPanel>();
            });
            btnSetting.onClick.AddListener(() =>
            {
                UI.ShowPanel<SettingPanel>();
            });
            btnQuit.onClick.AddListener(() =>
            {
                Application.Quit();
            });

            if (btnLoadGame == null)
                btnLoadGame = FindDeep(transform, "btnLoadGame")?.GetComponent<Button>();

            if (btnLoadGame != null)
                btnLoadGame.onClick.AddListener(() => UI.ShowPanel<SaveGamePanel>());
            else
                Debug.LogError("BeginPanel: 找不到 btnLoadGame，加载存档按钮不可用");
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
                return root;

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null)
                    return found;
            }

            return null;
        }
        public override void ShowMe()
        {
            base.ShowMe();
            txtNickName.SetText(UI.Profile.NickName);
        }
    }
}
