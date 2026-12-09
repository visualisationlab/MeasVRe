using UnityEngine;

namespace MeasVRe
{
    /// <summary>
    /// Shows one of two groups of menu items at a time. This is used to keep the Save menu short:
    /// by default only the options for saving locally are shown and the logging server options
    /// are available by pressing a button.
    /// </summary>
    public class MenuPages : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Items that are shown by default.")]
        GameObject[] mainItems;

        [SerializeField]
        [Tooltip("Items that are shown instead of the main items after pressing the switch button.")]
        GameObject[] otherItems;

        void Start()
        {
            ShowOther(false);
        }

        /// <summary> Show the other items instead of the main items, or the other way around. </summary>
        /// <param name="other"> True to show the other items, false to show the main items. </param>
        public void ShowOther(bool other)
        {
            foreach (GameObject item in mainItems)
                item.SetActive(!other);

            foreach (GameObject item in otherItems)
                item.SetActive(other);
        }
    }
}
