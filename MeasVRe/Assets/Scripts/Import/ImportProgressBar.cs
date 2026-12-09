using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MeasVRe.Import
{
    /// <summary>
    /// A progress bar that shows the progress of <see cref="ModelImporter"/>. The bar is built when it is
    /// created, below the status message field, and is only visible while a model is being imported.
    /// </summary>
    public class ImportProgressBar : MonoBehaviour
    {
        Image fill;
        TextMeshProUGUI label;
        GameObject bar;

        /// <summary> Create a progress bar below a status message field. </summary>
        public static ImportProgressBar Create(TextMeshProUGUI messageField)
        {
            // The text is inside a background; the bar goes below that background.
            RectTransform field = messageField.rectTransform.parent as RectTransform ?? messageField.rectTransform;
            ImportProgressBar result = new GameObject("Import Progress", typeof(RectTransform))
                .AddComponent<ImportProgressBar>();

            RectTransform rt = (RectTransform)result.transform;
            rt.SetParent(field.parent, false);
            rt.anchorMin = rt.anchorMax = field.anchorMin;
            rt.pivot = new Vector2(0.5f, 1f);
            rt.localRotation = field.localRotation;
            rt.localScale = field.localScale;

            // Same width as the message field, directly below it.
            float width = field.rect.width;
            rt.sizeDelta = new Vector2(width, 28f);
            rt.anchoredPosition = field.anchoredPosition + new Vector2(0f, -field.rect.height * field.pivot.y - 2f);
            rt.localPosition = new Vector3(rt.localPosition.x, rt.localPosition.y, field.localPosition.z);
            result.bar = result.gameObject;

            Image back = result.gameObject.AddComponent<Image>();
            back.color = new Color(0.1f, 0.12f, 0.2f, 0.9f);
            back.raycastTarget = false;

            GameObject fillObject = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            RectTransform frt = (RectTransform)fillObject.transform;
            frt.SetParent(rt, false);
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(3f, 3f);
            frt.offsetMax = new Vector2(-3f, -3f);
            result.fill = fillObject.GetComponent<Image>();
            result.fill.color = new Color(0.25f, 0.7f, 0.95f);
            result.fill.type = Image.Type.Filled;
            result.fill.fillMethod = Image.FillMethod.Horizontal;
            result.fill.raycastTarget = false;

            GameObject labelObject = new GameObject("Label", typeof(RectTransform));
            RectTransform lrt = (RectTransform)labelObject.transform;
            lrt.SetParent(rt, false);
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            result.label = labelObject.AddComponent<TextMeshProUGUI>();
            result.label.alignment = TextAlignmentOptions.Center;
            result.label.fontSize = 14f;
            result.label.color = Color.white;
            result.label.raycastTarget = false;
            result.label.font = messageField.font;

            result.bar.SetActive(false);
            return result;
        }

        void Update()
        {
            float progress = ModelImporter.progress;
            if (bar.activeSelf != progress >= 0f)
                bar.SetActive(progress >= 0f);

            if (progress < 0f)
                return;

            fill.fillAmount = progress;
            label.text = ModelImporter.progressStep + " " + Mathf.RoundToInt(progress * 100f) + "%";
        }
    }
}
