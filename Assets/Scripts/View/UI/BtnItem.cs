using SparkAge.Config;
using SparkAge.Core.Cities;
using SparkAge.Core.Units;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SparkAge.View.UI
{
    public class BtnItem : BasePanel
    {
        [SerializeField] TextMeshProUGUI txtName, txtCost;
        Button btnItem;
        UnitType type;
        City city;
        protected override void Init()
        {
        }
        public void InitInfo(UnitCfg cfg)
        {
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
            if (city != null)
                UIManager.Instance.UIInput?.RequestBuildUnit(city.ID, type);
        }
    }
}
