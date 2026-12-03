using SparkAge.Server;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SparkAge.View.UI
{
    /// <summary>
    /// 存档列表里的单个存档格子：显示摘要，选中后由父面板读取。
    /// 预制体上挂一个 Button + 一个 TMP_Text 即可，不需要手动拖字段。
    /// </summary>
    public class SaveGameCell : MonoBehaviour
    {
        [SerializeField] Button button;
        [SerializeField] TMP_Text txtInfo;

        public SaveSlotInfo Slot { get; private set; }

        private static readonly Color NormalColor = new Color(1f, 1f, 1f, 0.12f);
        private static readonly Color SelectedColor = new Color(0.25f, 0.65f, 1f, 0.55f);

        private Image background;
        private System.Action<SaveGameCell> onClick;

        private void Awake()
        {
            if (button == null)
                button = GetComponent<Button>();

            if (txtInfo == null)
                txtInfo = GetComponentInChildren<TMP_Text>();

            background = GetComponent<Image>();

            if (button != null)
                button.onClick.AddListener(() => onClick?.Invoke(this));
        }

        public void Bind(SaveSlotInfo slot, System.Action<SaveGameCell> onSelected)
        {
            Slot = slot;
            onClick = onSelected;

            if (txtInfo != null)
                txtInfo.text = Describe(slot);

            SetSelected(false);
        }

        public void SetSelected(bool selected)
        {
            if (background == null)
                return;

            background.color = selected ? SelectedColor : NormalColor;
        }

        private static string Describe(SaveSlotInfo slot)
        {
            string time = System.DateTimeOffset
                .FromUnixTimeSeconds(slot.SavedAtUnix)
                .ToLocalTime()
                .ToString("MM-dd HH:mm");

            return $"{slot.Slot}   回合 {slot.TurnNumber}   {slot.PlayerCount} 人   {time}";
        }
    }
}
