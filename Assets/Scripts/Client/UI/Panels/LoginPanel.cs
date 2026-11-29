using SparkAge.Controller.Network;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SparkAge.View.UI
{
    public class LoginPanel : BasePanel
    {
        [SerializeField] TMP_InputField inputName;
        [SerializeField] Button btnCompleted;
        protected override void Init()
        {
            btnCompleted.onClick.AddListener(() =>
            {
                //保存客户端信息
                LocalPlayerProfile.Save(inputName.text);
                UI.GetPanel<BeginPanel>().ShowMe();
                HideMe();
            });
        }

        public override void ShowMe()
        {
            base.ShowMe();

            // 带出上次用的昵称，直接回车即可
            inputName.text = LocalPlayerProfile.NickName;
            inputName.ActivateInputField();
        }
    }
}
