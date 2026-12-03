using SparkAge.Config;
using SparkAge.Core.Cities;
using SparkAge.View.UI;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SelCityPanel : BasePanel
{
    [SerializeField] TextMeshProUGUI txtName, txtProduction;
    [SerializeField] Button btnClose;
    [SerializeField] Transform Content;
    City city;
    GameObject itemObj;
    List<BtnItem> items = new();
    protected override void Init()
    {
        btnClose.onClick.AddListener(() =>
        {
            HideMe();
        });
    }
    public void InitBtnItems(IReadOnlyList<UnitCfg> unitCfg)
    {
        itemObj = Resources.Load<GameObject>("Prefabs/UI/btnItem");
        foreach (var cfg in unitCfg)
        {
            BtnItem btnItem = Instantiate(itemObj, Content).GetComponent<BtnItem>();
            items.Add(btnItem);
            btnItem.InitInfo(cfg, UI);
        }
    }
    public void UpdatePanel(City city)
    {
        this.city = city;
        txtName.SetText(city.Name);
        txtProduction.SetText("当前生产力：" + city.Production.ToString());
        foreach(var btnItem in items)
        {
            btnItem.UpdatePanelCity(city);
        }
    }
}
