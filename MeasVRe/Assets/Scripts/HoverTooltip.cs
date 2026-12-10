using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeasVRe
{
    /// <summary>
    /// Shows a small popup with a text above a UI element while the pointer hovers over it.
    /// </summary>
    public class HoverTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField]
        [Tooltip("The text of the popup.")]
        string text;

        [SerializeField]
        [Tooltip("Font size of the popup, in the units of the canvas.")]
        float fontSize = 6f;

        [SerializeField]
        [Tooltip("Distance of the popup to the front of the element, in the units of the canvas.")]
        float depth = 3f;

        GameObject popup;
        float maxWidth;
        bool alignLeft;

        /// <summary> The text of the popup. </summary>
        public string Text
        {
            get => text;
            set => text = value;
        }

        /// <summary> Font size of the popup, in the units of the canvas. </summary>
        public float FontSize
        {
            get => fontSize;
            set => fontSize = value;
        }

        /// <summary>
        /// The maximum width of the popup, in the units of the canvas. Longer text wraps. 0 means no limit.
        /// </summary>
        public float MaxWidth
        {
            get => maxWidth;
            set => maxWidth = value;
        }

        /// <summary> Align the left side of the popup with the left side of the element instead of centring it. </summary>
        public bool AlignLeft
        {
            get => alignLeft;
            set => alignLeft = value;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            Show();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Hide();
        }

        void OnDisable()
        {
            Hide();
        }

        void Show()
        {
            if (popup == null)
                popup = CreatePopup();

            popup.SetActive(true);
        }

        void Hide()
        {
            if (popup != null)
                popup.SetActive(false);
        }

        GameObject CreatePopup()
        {
            RectTransform owner = (RectTransform)transform;

            GameObject root = new GameObject("Tooltip", typeof(RectTransform), typeof(Canvas));
            RectTransform rect = (RectTransform)root.transform;
            rect.SetParent(owner, false);

            // The popup is drawn on top of everything else on the same canvas.
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 50;

            GameObject label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            label.transform.SetParent(rect, false);
            TextMeshProUGUI tmp = label.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;

            Vector2 size = tmp.GetPreferredValues(text) + new Vector2(6f, 3f);
            if (maxWidth > 0f && size.x > maxWidth)
            {
                tmp.textWrappingMode = TextWrappingModes.Normal;
                size = new Vector2(maxWidth, tmp.GetPreferredValues(text, maxWidth - 6f, 0f).y + 3f);
            }

            GameObject background = new GameObject("Background", typeof(RectTransform), typeof(Image));
            background.transform.SetParent(rect, false);
            background.transform.SetAsFirstSibling();
            Image image = background.GetComponent<Image>();
            image.color = new Color(0.05f, 0.05f, 0.08f, 0.95f);
            image.raycastTarget = false;

            foreach (RectTransform child in new[] { (RectTransform)label.transform, (RectTransform)background.transform })
            {
                child.anchorMin = Vector2.zero;
                child.anchorMax = Vector2.one;
                child.offsetMin = Vector2.zero;
                child.offsetMax = Vector2.zero;
            }

            // Centered above the element, and a little in front of it.
            float x = alignLeft ? 0f : 0.5f;
            rect.anchorMin = rect.anchorMax = new Vector2(x, 1f);
            rect.pivot = new Vector2(x, 0f);
            rect.sizeDelta = size;
            rect.anchoredPosition = new Vector2(0f, 2f);
            rect.localPosition += new Vector3(0f, 0f, -depth);
            return root;
        }
    }
}
