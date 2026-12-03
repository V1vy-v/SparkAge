using SparkAge.Controller.Network;
using SparkAge.Core.Save;
using SparkAge.Server;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.IO;

namespace SparkAge.View.UI
{
    /// <summary>
    /// 存档列表：读目录里的存档，选中一个后由房主带着这份存档进房间。
    /// 字段留空时会按节点名自动查找（Content / BtnLoad / BtnClose / Title / GameInfo）。
    /// </summary>
    public class SaveGamePanel : BasePanel
    {
        private const string CellPrefabPath = "Prefabs/UI/SaveGameCell";

        [SerializeField] TMP_Text txtTitle;
        [SerializeField] TMP_Text txtInfo;
        [SerializeField] Transform content;
        [SerializeField] Button btnLoad;
        [SerializeField] Button btnClose;

        private SaveService saveService;
        private SaveGameCell selected;
        private readonly List<SaveGameCell> cells = new List<SaveGameCell>();
        private GameObject cellPrefab;

        protected override void Init()
        {
            if (content == null) content = FindDeep(transform, "Content");
            if (btnLoad == null) btnLoad = FindButton("BtnLoad");
            if (btnClose == null) btnClose = FindButton("BtnClose");
            if (txtTitle == null) txtTitle = FindText("Title");
            if (txtInfo == null) txtInfo = FindText("GameInfo");

            saveService = new SaveService(Path.Combine(Application.persistentDataPath, "Saves"));
            cellPrefab = Resources.Load<GameObject>(CellPrefabPath);

            if (txtTitle != null)
                txtTitle.text = "读取存档";

            if (btnLoad != null)
                btnLoad.onClick.AddListener(OnLoadClicked);

            if (btnClose != null)
                btnClose.onClick.AddListener(() => HideMe());

            if (cellPrefab == null)
                Debug.LogError($"SaveGamePanel: 找不到格子预制体 {CellPrefabPath}");
        }

        public override void ShowMe()
        {
            base.ShowMe();
            Refresh();
        }

        private void Refresh()
        {
            ClearCells();
            selected = null;

            List<SaveSlotInfo> slots = saveService != null ? saveService.List() : new List<SaveSlotInfo>();

            if (txtInfo != null)
                txtInfo.text = slots.Count == 0 ? "还没有存档" : $"共 {slots.Count} 个存档";

            if (btnLoad != null)
                btnLoad.interactable = false;

            if (content == null || cellPrefab == null)
                return;

            foreach (SaveSlotInfo slot in slots)
            {
                GameObject obj = Instantiate(cellPrefab, content);
                SaveGameCell cell = obj.GetComponent<SaveGameCell>();

                if (cell == null)
                    cell = obj.AddComponent<SaveGameCell>();

                cell.Bind(slot, OnCellSelected);
                cells.Add(cell);
            }
        }

        private void OnCellSelected(SaveGameCell cell)
        {
            foreach (SaveGameCell c in cells)
                c.SetSelected(c == cell);

            selected = cell;

            if (btnLoad != null)
                btnLoad.interactable = true;
        }

        private void OnLoadClicked()
        {
            if (selected == null || saveService == null)
                return;

            if (!saveService.TryLoad(selected.Slot.Slot, out GameSnapshot snapshot, out string error))
            {
                if (txtInfo != null)
                    txtInfo.text = "读取失败：" + error;

                return;
            }

            // 房主带着存档进房间：槽位按存档填好并锁定，等人齐了一起准备
            NetworkMgr.Instance?.HostWithSave(snapshot);
            HideMe();
        }

        private void ClearCells()
        {
            foreach (SaveGameCell cell in cells)
            {
                if (cell != null)
                    Destroy(cell.gameObject);
            }

            cells.Clear();
        }

        //================ 免拖字段的小工具 =================

        private Button FindButton(string name)
        {
            Transform node = FindDeep(transform, name);
            return node != null ? node.GetComponent<Button>() : null;
        }

        private TMP_Text FindText(string name)
        {
            Transform node = FindDeep(transform, name);
            if (node == null)
                return null;

            // 有的预制体把 TMP 挂在子节点上
            return node.GetComponent<TMP_Text>() ?? node.GetComponentInChildren<TMP_Text>(true);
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
    }
}
