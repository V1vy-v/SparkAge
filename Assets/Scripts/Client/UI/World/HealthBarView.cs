using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SparkAge.View.UI.World
{
    /// <summary>
    /// 跟随世界物体的血条（Canvas 下的一个 UI 元素）。
    /// 只负责显示，位置由 <see cref="WorldHealthBarLayer"/> 每帧写入。
    /// </summary>
    public class HealthBarView : MonoBehaviour
    {
        [SerializeField] Image fill;
        [SerializeField] TextMeshProUGUI txtValue;

        RectTransform fillRect;

        public RectTransform Rect { get; private set; }

        private void Awake()
        {
            Rect = GetComponent<RectTransform>();

            if (fill != null)
                fillRect = fill.rectTransform;
        }

        public void SetValue(int current, int max)
        {
            if (fillRect != null)
            {
                float ratio = max <= 0 ? 0f : Mathf.Clamp01((float)current / max);

                fillRect.anchorMin = new Vector2(0, 0.05f);
                fillRect.anchorMax = new Vector2(ratio, 0.95f);
                fillRect.offsetMin = Vector2.zero;
                fillRect.offsetMax = Vector2.zero;
            }

            if (txtValue != null)
                txtValue.SetText("{0}/{1}", Mathf.Max(0, current), max);
        }

        public void SetColor(Color color)
        {
            if (fill != null)
                fill.color = color;
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
        }
    }
}
