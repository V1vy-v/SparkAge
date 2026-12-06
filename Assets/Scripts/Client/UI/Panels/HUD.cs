using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SparkAge.View.UI
{
    public class HUD : BasePanel
    {
        [SerializeField] TextMeshProUGUI txtTurnNum, txtCurPlayer, txtMyInfo, txtTips;
        [SerializeField] Button btnEndTurn;
        

        protected override void Init()
        {
            txtTurnNum.text = "当前回合：1";
            txtTips.alpha = 0;

            btnEndTurn.onClick.AddListener(() =>
            {
                UI.UIInput?.RequestEndPhase();
            });
        }

        public void InitMyInfo(Core.PlayerInfo info)
        {
            if (info == null)
            {
                txtMyInfo.SetText("ID: ?\n昵称: ?\n角色: ?");
                return;
            }

            string character = info.CharacterInfo != null ? info.CharacterInfo.Name : "?";
            txtMyInfo.SetText("{0}\n" + info.Name + "\n" + character, info.Id);
        }
        public void UpdateHUD(string name, string characterName, int turnNum)
        {
            txtCurPlayer.SetText("当前玩家：\t" + name + "\t" + characterName);
            txtTurnNum.SetText("当前回合：{0}", turnNum);
        }

        Coroutine fadeOut;
        public void UpdateTips(string text)
        {
            if(fadeOut != null)
            {
                StopCoroutine(fadeOut);
            }

            txtTips.SetText(text);
            txtTips.alpha = 1.0f;

            fadeOut = StartCoroutine(FadeOut());
        }
        WaitForSeconds wait = new WaitForSeconds(3);
        IEnumerator FadeOut()
        {
            yield return wait;
            txtTips.alpha = 0;
        }
    }
}
