using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SparkAge.View.UI
{
    /// <summary>
    /// 暂停面板：继续 / 保存 / 返回大厅。
    /// 只负责界面与事件，真正的暂停与存档由 GameController 处理。
    /// </summary>
    public class PausePanel : BasePanel
    {
        [SerializeField] Button btnResume;
        [SerializeField] Button btnSave;
        [SerializeField] Button btnReturn;
        [SerializeField] TMP_Text txtStatus;

        public event Action ResumeRequested;
        public event Action SaveRequested;
        public event Action ReturnRequested;

        protected override void Init()
        {
            // 字段没拖时按节点名自动找，省掉编辑器里的赋值步骤
            if (btnResume == null) btnResume = FindButton("btnResume");
            if (btnSave == null) btnSave = FindButton("btnSave");
            if (btnReturn == null) btnReturn = FindButton("btnReturn");
            if (txtStatus == null)
            {
                Transform node = FindDeep(transform, "txtStatus");
                if (node != null)
                    txtStatus = node.GetComponent<TMP_Text>() ?? node.GetComponentInChildren<TMP_Text>(true);
            }

            if (btnResume != null)
                btnResume.onClick.AddListener(() => ResumeRequested?.Invoke());

            if (btnSave != null)
                btnSave.onClick.AddListener(() => SaveRequested?.Invoke());

            if (btnReturn != null)
                btnReturn.onClick.AddListener(() => ReturnRequested?.Invoke());

            SetStatus("");
        }

        private Button FindButton(string name)
        {
            Transform node = FindDeep(transform, name);
            return node != null ? node.GetComponent<Button>() : null;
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

        public void SetStatus(string text)
        {
            if (txtStatus == null)
                return;

            bool hasText = !string.IsNullOrEmpty(text);

            // prefab 里这个节点默认是隐藏的：有内容才显示，避免空白文字挡着
            if (txtStatus.gameObject.activeSelf != hasText)
                txtStatus.gameObject.SetActive(hasText);

            if (hasText)
                txtStatus.text = text;
        }

        /// <summary>非房主进入时禁用保存与继续，并说明原因</summary>
        public void SetCanSave(bool canSave, string reason)
        {
            if (btnSave != null)
                btnSave.interactable = canSave;

            if (!canSave && !string.IsNullOrEmpty(reason))
                SetStatus(reason);
        }

        /// <summary>主机能继续与保存；客户端只能等待</summary>
        public void SetHostMode(bool isHost)
        {
            SetCanSave(isHost, "只有房主可以保存存档");

            if (btnResume != null)
                btnResume.interactable = isHost;
        }
    }
}
