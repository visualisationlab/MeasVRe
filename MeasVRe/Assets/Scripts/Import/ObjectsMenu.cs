using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MeasVRe.Import
{
    /// <summary>
    /// Menu for importing 3D models and for removing objects from the scene. The menu has a list of
    /// the model files that can be imported and a list of the objects that are in the scene.
    /// </summary>
    public class ObjectsMenu : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Imports the models.")]
        ModelImporter importer;

        [SerializeField]
        [Tooltip("Removes objects from the scene.")]
        MainManager manager;

        [SerializeField]
        [Tooltip("The parent of the buttons of the list of files that can be imported.")]
        Transform fileList;

        [SerializeField]
        [Tooltip("The parent of the buttons of the list of objects in the scene.")]
        Transform objectList;

        [SerializeField]
        [Tooltip("A button that is cloned to make the buttons of the lists. This should be inactive.")]
        Button buttonTemplate;

        [SerializeField]
        [Tooltip("Buttons of the object list that are always there. They are kept below the object rows.")]
        Transform[] footerRows;

        [SerializeField]
        [Tooltip("Text field that shows where to put the model files.")]
        TextMeshProUGUI folderText;

        [SerializeField]
        [Tooltip("The maximum number of buttons in a list. More items are shown with a More button.")]
        int pageSize = 4;

        [SerializeField]
        [Tooltip("The maximum number of characters of a name on a button.")]
        int maxNameLength = 18;

        int filePage;
        int objectPage;
        readonly List<GameObject> rows = new List<GameObject>();

        void OnEnable()
        {
            importer.ModelImported += OnModelImported;
            ClippingPlane.Changed += OnModelImported;
            Refresh();
        }

        void OnDisable()
        {
            importer.ModelImported -= OnModelImported;
            ClippingPlane.Changed -= OnModelImported;
        }

        void OnModelImported()
        {
            Refresh();
        }

        /// <summary> Update the lists of files and objects. </summary>
        public void Refresh()
        {
            foreach (GameObject row in rows)
                Destroy(row);

            rows.Clear();

            if (folderText != null)
                // The path has no spaces, so allow it to wrap after each slash.
                folderText.text = "Put .obj files in:\n" + importer.folderPath.Replace("/", "/\u200B");
                FitFolderText();

            string[] files = importer.GetModelFiles();
            if (files.Length == 0)
                AddLabelRow(fileList, "No .obj files");

            ShowPage(fileList, files.Length, ref filePage, i =>
                     AddRow(fileList, Path.GetFileNameWithoutExtension(files[i]), () => importer.Import(files[i])),
                     () => { filePage++; Refresh(); });
            AddRow(fileList, "Rescan", Refresh);

            List<ScalableObject> objects = new List<ScalableObject>(ScalableObject.all);
            if (objects.Count == 0)
                AddLabelRow(objectList, "No objects");

            ShowPage(objectList, objects.Count, ref objectPage, i =>
                     AddRow(objectList, "Remove " + objects[i].name, () => RemoveObject(objects[i])),
                     () => { objectPage++; Refresh(); });

            if (footerRows != null)
            {
                foreach (Transform footer in footerRows)
                    footer.SetAsLastSibling();
            }

            // The clipping plane that cuts away a side of the objects.
            if (ClippingPlane.exists)
            {
                AddRow(objectList, "Flip plane", ClippingPlane.Flip);
                AddRow(objectList, "Remove plane", ClippingPlane.Remove);
            }
            else
            {
                AddRow(objectList, "Add clip plane", ClippingPlane.Add);
            }
        }

        // The menu layout does not make the text field as high as its text, so set the height here. The width of the
        // field is the preferred width of its layout element, so the text wraps at that width.
        void FitFolderText()
        {
            RectTransform rect = folderText.rectTransform;
            LayoutElement layout = folderText.GetComponent<LayoutElement>();
            float width = layout != null && layout.preferredWidth > 0f ? layout.preferredWidth : rect.rect.width;
            float height = folderText.GetPreferredValues(folderText.text, width, 0f).y;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }

        void ShowPage(Transform list, int count, ref int page, System.Action<int> addItem, UnityEngine.Events.UnityAction next)
        {
            int pages = Mathf.Max(1, Mathf.CeilToInt(count / (float)pageSize));
            page %= pages;

            int end = Mathf.Min(count, (page + 1) * pageSize);
            for (int i = page * pageSize; i < end; i++)
                addItem(i);

            if (pages > 1)
                AddRow(list, "More (" + (page + 1) + "/" + pages + ")", next);
        }

        void RemoveObject(ScalableObject scalable)
        {
            manager.RemoveObject(scalable);
            StartCoroutine(RefreshNextFrame());
        }

        // The removed object is only destroyed at the end of the frame.
        IEnumerator RefreshNextFrame()
        {
            yield return null;
            Refresh();
        }

        void AddRow(Transform list, string text, UnityEngine.Events.UnityAction onClick)
        {
            Button button = Instantiate(buttonTemplate, list);
            button.gameObject.SetActive(true);

            // The template is sized for the import list. Rows of the object list have the size of the buttons that
            // are always below them, because this list has a different scale.
            if (list == objectList && footerRows != null && footerRows.Length > 0 && footerRows[0] != null)
            {
                RectTransform footer = (RectTransform)footerRows[0];
                RectTransform row = (RectTransform)button.transform;
                row.sizeDelta = footer.sizeDelta;
                row.localScale = footer.localScale;

                LayoutElement footerLayout = footer.GetComponent<LayoutElement>();
                LayoutElement rowLayout = row.GetComponent<LayoutElement>();
                if (footerLayout != null && rowLayout != null)
                    rowLayout.preferredWidth = footerLayout.preferredWidth;
            }

            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(onClick);
            SetText(button.gameObject, text);
            rows.Add(button.gameObject);
        }

        // A row that looks like a button but cannot be pressed.
        void AddLabelRow(Transform list, string text)
        {
            AddRow(list, text, () => { });
            rows[rows.Count - 1].GetComponent<Button>().interactable = false;
        }

        void SetText(GameObject button, string text)
        {
            // The names are shortened here. The text overflow settings of the label are not used because
            // the label has no height of its own, which makes the Ellipsis mode hide all of the text.
            string full = text;
            if (text.Length > maxNameLength)
                text = text.Substring(0, maxNameLength - 1) + "…";

            TMP_Text label = button.GetComponentInChildren<TMP_Text>();
            label.text = text;

            // A button with a shortened name shows the whole name in a popup while it is pointed at.
            HoverTooltip tooltip = button.GetComponent<HoverTooltip>();
            if (text != full)
            {
                if (tooltip == null)
                    tooltip = button.AddComponent<HoverTooltip>();

                // The popup is in the units of the button, and the text of the button is in its own units. The
                // popup is at most 170 mm wide, so that it stays inside the menu when it starts at the button.
                RectTransform owner = (RectTransform)button.transform;
                tooltip.Text = full;
                tooltip.FontSize = label.fontSize * label.rectTransform.lossyScale.y / owner.lossyScale.y;
                tooltip.MaxWidth = 170f / (owner.lossyScale.x * 1000f);
                tooltip.AlignLeft = true;
            }
            else if (tooltip != null)
            {
                Destroy(tooltip);
            }
        }
    }
}
