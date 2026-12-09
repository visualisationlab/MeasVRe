using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace MeasVRe
{
    /// <summary>
    /// Takes, shows and deletes snapshots. Snapshots are pictures of what the user sees. They are not connected to measurements and can be taken at any time.
    /// </summary>
    public class SnapshotManager : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("The MeasurementsInventory asset that keeps track of all taken measurements.")]
        Inventory.MeasurementsInventory measurementsInv;

        [SerializeField]
        [Tooltip("The menu panel with the snapshots.")]
        GameObject snapshotPanel;

        [SerializeField]
        [Tooltip("The previous and next buttons in the snapshot panel.")]
        Button prevButton, nextButton;

        [SerializeField]
        [Tooltip("The object with a Raw Image component that displays the taken snapshots.")]
        GameObject imageObject;

        [SerializeField]
        [Tooltip("The text field on the snapshot panel for showing a timer.")]
        TextMeshProUGUI textField;

        [SerializeField]
        [Tooltip("Amount of time to wait before a snapshot is taken")]
        int snapshotTimer = 3;

        // Current time on the timer.
        int timer = 0;

        // Index of the currently displayed image.
        int currentIndex = -1;

        // Cached Raw Image component on the imageObject.
        RawImage imagePreview;

        /// <summary> Seconds until the snapshot is taken, or 0 if no snapshot is about to be taken. </summary>
        public static int countdown { get; private set; }

        void Start()
        {
            imagePreview = imageObject.GetComponentInChildren<RawImage>(true);

            // The snapshot menu is always on the carousel.
            snapshotPanel.SetActive(true);
            ShowCurrent();
        }

        // Show the image with the current index, or "None".
        void ShowCurrent()
        {
            List<Snapshot> snapshots = measurementsInv.snapshots;
            currentIndex = snapshots.Count == 0 ? -1 : Mathf.Clamp(currentIndex, 0, snapshots.Count - 1);

            if (currentIndex >= 0)
            {
                imagePreview.texture = snapshots[currentIndex].texture;
                imageObject.SetActive(true);
                textField.text = (currentIndex + 1) + " / " + snapshots.Count;
            }
            else
            {
                imageObject.SetActive(false);
                textField.text = "None";
            }

            prevButton.interactable = currentIndex > 0;
            nextButton.interactable = currentIndex >= 0 && currentIndex < snapshots.Count - 1;
        }

        /// <summary> Take a snapshot after a countdown. </summary>
        public void AddSnapshot()
        {
            if (timer == 0)
                StartCoroutine(TakeSnapshot());
        }

        /// <summary> Delete the snapshot that is currently shown in the snapshot panel. </summary>
        public void DeleteSnapshot()
        {
            if (currentIndex >= 0)
            {
                measurementsInv.RemoveSnapshot(measurementsInv.snapshots[currentIndex]);
                ShowCurrent();
            }
        }

        // Take a snapshot after waiting for a set amount of time.
        IEnumerator TakeSnapshot()
        {
            imageObject.SetActive(false);
            timer = snapshotTimer;

            while (timer != 0)
            {
                countdown = timer;
                textField.text = timer.ToString();
                yield return new WaitForSeconds(1);
                timer -= 1;
            }

            countdown = 0;
            textField.text = "";

            // Let the countdown text disappear first. The picture is rendered by the camera, so this does not have
            // to wait for the end of the frame.
            yield return null;
            Texture2D newImg = CaptureView();
            measurementsInv.AddSnapshot(newImg);
            MainManager.EnqueueMessage("Snapshot taken");

            // Show the new snapshot.
            currentIndex = measurementsInv.snapshots.Count - 1;
            ShowCurrent();
        }

        // Take a picture of what the user sees. The camera renders the scene to a texture without the menus. If that
        // does not work, for example on a headset that does not support it, a screenshot is taken.
        static Texture2D CaptureView()
        {
            bool hideUi = false;
            Camera cam = Camera.main;
            if (cam != null)
            {
                const int width = 1280, height = 720;
                RenderTexture rt = RenderTexture.GetTemporary(width, height, 24);
                RenderTexture previousActive = RenderTexture.active;
                RenderTexture previousTarget = cam.targetTexture;
                StereoTargetEyeMask previousEye = cam.stereoTargetEye;

                try
                {
                    // The menus, hints and controllers are left out unless the user wants them in the picture.
                    hideUi = HandRoles.instance == null || !HandRoles.instance.showUiInSnapshots;
                    if (hideUi)
                    {
                        PointerController.SetHintsHiddenForCapture(true);
                        PaletteCarousel.SetHiddenForCapture(true);
                        if (HandRoles.instance != null)
                            HandRoles.instance.SetControllersHidden(true);
                    }

                    cam.stereoTargetEye = StereoTargetEyeMask.None;
                    cam.targetTexture = rt;
                    cam.Render();

                    RenderTexture.active = rt;
                    Texture2D texture = new Texture2D(width, height, TextureFormat.RGB24, false);
                    texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    texture.Apply();
                    return texture;
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("Could not render a snapshot, taking a screenshot instead: " + e.Message);
                }
                finally
                {
                    if (hideUi)
                    {
                        PointerController.SetHintsHiddenForCapture(false);
                        PaletteCarousel.SetHiddenForCapture(false);
                        if (HandRoles.instance != null)
                            HandRoles.instance.SetControllersHidden(false);
                    }

                    cam.targetTexture = previousTarget;
                    cam.stereoTargetEye = previousEye;
                    cam.ResetAspect();
                    RenderTexture.active = previousActive;
                    RenderTexture.ReleaseTemporary(rt);
                }
            }

            return ScreenCapture.CaptureScreenshotAsTexture(ScreenCapture.StereoScreenCaptureMode.LeftEye);
        }

        /// <summary> Change the currently displayed image in the snapshots panel. </summary>
        /// <param name="next">
        /// True if the next image should be displayed, false for the previous image.
        /// </param>
        public void ChangeImage(bool next)
        {
            currentIndex += next ? 1 : -1;
            ShowCurrent();
        }
    }
}
