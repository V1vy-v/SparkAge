using SparkAge.Config;
using SparkAge.Core.Cities;
using SparkAge.Core.Units;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SparkAge.View.UI
{
    /// <summary>
    /// 城市面板里的一个"造兵"按钮。
    /// 注意：它不是由 UIManager 创建的面板，所以继承 MonoBehaviour，
    /// 由父面板在初始化时把 UIManager 传进来。
    /// </summary>
    public class BtnItem : MonoBehaviour
    {
        [SerializeField] TextMeshProUGUI txtName, txtCost;

        Button btnItem;
        UnitType type;
        City city;
        UIManager ui;

        public void InitInfo(UnitCfg cfg, UIManager ui)
        {
            this.ui = ui;

            btnItem = GetComponent<Button>();
            txtName.SetText(cfg.Name);
            txtCost.SetText(cfg.Cost.ToString());
            type = cfg.Type;

            btnItem.onClick.AddListener(OnClick);
        }

        public void UpdatePanelCity(City city)
        {
            this.city = city;
        }

        private void OnClick()
        {
            if (city == null)
                return;

            ui?.UIInput?.RequestBuildUnit(city.ID, type);
        }
    }
}
