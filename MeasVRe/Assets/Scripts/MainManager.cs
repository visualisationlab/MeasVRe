using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using System;
using TMPro;
using UnityEngine.UI;

namespace MeasVRe
{
    /// <summary>
    /// Contains responses to user/menu input and handles calibration at the start of the application.
    /// </summary>
    public class MainManager : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Manages taking/deleting snapshots and displaying the snapshots in the snapshot panel.")]
        SnapshotManager snapshotManager;

        [Header("Markers")]
        [SerializeField]
        [Tooltip("Handles placing markers in the scene")]
        MarkerPlacer markerPlacer;

        [SerializeField]
        [Tooltip("The MarkersInventory asset that will keep track of all the markers in the scene.")]
        Inventory.MarkersInventory markersInv;

        [Header("Measurements")]
        [SerializeField]
        [Tooltip("The MeasurementsInventory asset that keeps track of all taken measurements.")]
        Inventory.MeasurementsInventory measurementsInv;

        [SerializeField]
        [Tooltip("The VisualizationPresets asset that holds prefabs and other data for measurements visualisation.")]
        VisualizationPresets visualizationPresets;

        [Header("Calibration")]
        [SerializeField]
        [Tooltip("Input field of the calibration panel.")]
        TMP_InputField calibrationInput;

        [SerializeField]
        [Tooltip("The menu for calibration.")]
        GameObject calibrationPanel;

        [SerializeField]
        [Tooltip("Panel with measurement buttons to turn on after calibration.")]
        GameObject measurementsPanel;

        [Header("Status messages")]
        [SerializeField]
        [Tooltip("Text field for displaying (error) messages.")]
        TextMeshProUGUI messageField;

        [SerializeField]
        [Tooltip("Amount of time to show the message.")]
        float displayTime;

        [SerializeField]
        [Tooltip("Amount of time for fading the message.")]
        float fadeTime;

        [SerializeField]
        [Tooltip("Skip calibration at the start and use metres (1 Unity unit = 1 metre). The user can " +
                 "still calibrate later with the Calibrate button in the menu.")]
        bool skipCalibrationAtStart = true;

        bool selectNewMarkers = true;

        bool unselectAfterMeasurement = true;

        // Variables for calibration.
        bool calibrating = true;
        GameObject calibLine;

        List<GameObject> calibMarkers = new List<GameObject>();

        // Actions that can be undone, most recent last. Each returns false if there is nothing to undo anymore.
        readonly List<Func<bool>> undoStack = new List<Func<bool>>();
        const int maxUndo = 100;

        /// <summary> The status message that is being shown, or an empty string. </summary>
        public static string currentMessage { get; private set; } = "";

        // Variables for displaying status messages in the menu panel.
        static volatile Queue<string> messageQueue = new Queue<string>();
        readonly static object queueLock = new object();
        bool displayingMessage = false;

        void Start()
        {
            // Shows the progress of importing a model below the status messages.
            if (messageField != null)
                MeasVRe.Import.ImportProgressBar.Create(messageField);

            if (skipCalibrationAtStart)
                StopCalibration(true);
        }

        // Update is called once per frame
        bool importBusy;

        void Update()
        {
            // While a model is being imported the message field shows what the importer is doing. It does not fade.
            bool busy = MeasVRe.Import.ModelImporter.progress >= 0f;
            if (busy)
            {
                messageField.text = MeasVRe.Import.ModelImporter.progressDetail;
                messageField.alpha = 1;
            }
            else if (importBusy)
            {
                messageField.text = currentMessage;
            }

            importBusy = busy;

            if (!displayingMessage)
            {
                lock (queueLock)
                {
                    if (messageQueue.Count > 0)
                    {
                        StartCoroutine(DisplayMessageCoroutine(messageQueue.Dequeue()));
                    }
                }
            }
        }

        // Display a message for a given amount of time and fade out the text
        // when the timer runs out.
        private IEnumerator DisplayMessageCoroutine(string message)
        {
            displayingMessage = true;
            currentMessage = message;
            messageField.text = message;
            messageField.alpha = 1;

            // The message stays while a model is being imported, because then the field shows the import progress.
            float shown = 0;
            while (shown < displayTime)
            {
                yield return null;
                if (!importBusy)
                    shown += Time.deltaTime;
            }

            float waitTime = 0;
            while (waitTime < 1)
            {
                if (!importBusy)
                {
                    messageField.alpha = Mathf.Lerp(1, 0, waitTime);
                    waitTime += Time.deltaTime / fadeTime;
                }

                yield return null;
            }

            displayingMessage = false;
            currentMessage = "";
        }

        /// <summary> Enqueue a status message to display in the menu panel.  </summary>
        /// <param name="message"> The message to show. </param>
        public static void EnqueueMessage(string message)
        {
            if (message != "")
            {
                lock (MainManager.queueLock)
                {
                    messageQueue.Enqueue(message);
                }
            }
        }

        /// <summary>
        /// Update the measurements that were taken on a scalable object after it was scaled.
        /// </summary>
        /// <param name="scalable"> The object that was scaled. </param>
        /// <param name="log"> Whether to register the update with the logging server. </param>
        public void UpdateMeasurementsOfScalable(ScalableObject scalable, bool log)
        {
            measurementsInv.UpdateMeasurementsOfScalable(scalable, log);
        }

        /// <summary>
        /// Take a measurement that requires a certain (minimum) amount of markers.
        /// The arguments are passed via a string type because the OnClick
        /// event in the Unity editor does not accept functions with more than one parameter.
        /// </summary>
        /// <param name="args">
        /// A comma-separated string with the class of the measurement, the required amount of
        /// markers, and whether this required amount is a minimum.
        /// <example> "MeasVRe.Distance, 2, false" </example>
        /// </param>
        public void TakeMeasurement(string args)
        {
            string[] subs = args.Split(',');
            Debug.Assert(subs.Length == 3, "TakeMeasurement() argument must be in the format: \"<measurement_class>, " +
                        "<required_markers (int)>, <required_is_minimum (bool)>\"");

            int requiredMarkers = int.Parse(subs[1]);
            bool requiredIsMinimum = bool.Parse(subs[2]);

            if (markersInv.selected.Count == requiredMarkers ||
                (requiredIsMinimum && markersInv.selected.Count > requiredMarkers))
            {
                List<GameObject> selectedMarkers = new List<GameObject>(markersInv.selected);

                try
                {
                    Type type = Type.GetType(subs[0]);
                    IMeasurable measurement = (IMeasurable)Activator.CreateInstance(type, selectedMarkers,
                                                                                    visualizationPresets);

                    measurement.Measure();
                    measurementsInv.Add(measurement);
                    PushUndo(() =>
                    {
                        if (!measurementsInv.measurements.Contains(measurement))
                            return false;

                        DeleteMeasurement(measurement.GetLabel());
                        return true;
                    });

                    if (unselectAfterMeasurement)
                        markersInv.UnselectAll();
                }
                catch (System.Exception e)
                {
                    EnqueueMessage("Something went wrong while taking the measurement");
                    Debug.LogError(e.ToString());
                }
            }
            else
            {
                EnqueueMessage("Select " + (requiredIsMinimum ? "at least " : "") +
                               requiredMarkers + " markers");
            }
        }

        /// <summary>
        /// Stop calibrating the scale and unit of measurements if the user has drawn a line and
        /// inserted a value as the known distance of this line or if the user pressed the
        /// Default button to set 1 Unity unit = 1 metre.
        /// </summary>
        /// <param name="defaultVal">
        /// True if the the world space should be in metres, False if the scale and unit is based
        /// on user input.
        /// </param>
        public void StopCalibration(bool defaultVal)
        {
            if (defaultVal)
            {
                visualizationPresets.scaleFactor = 1;
                visualizationPresets.SetCurrentUnit(0); // Metres.
            }
            else if (calibLine != null && float.TryParse(calibrationInput.text, out float input))
            {
                // The line may have been drawn on a scaled object, so convert the distance to the
                // original size of the object.
                float factor = input * MarkerAttachment.GetModelScale(calibMarkers) /
                               Vector3.Distance(calibMarkers[0].transform.position,
                                                calibMarkers[1].transform.position);
                visualizationPresets.scaleFactor = factor;
                // The current unit is set via OnValueChanged() in the dropdown.
            }
            else
            {
                return;
            }

            if (calibLine)
                Destroy(calibLine);

            for (int i = calibMarkers.Count - 1; i >= 0; i--)
            {
                Destroy(calibMarkers[i]);
                calibMarkers.Remove(calibMarkers[i]);
            }

            Button[] buttons = measurementsPanel.GetComponentsInChildren<Button>();
            foreach (Button b in buttons)
                b.interactable = true;

            calibrating = false;
            calibrationPanel.SetActive(false);
        }

        /// <summary>
        /// Start calibrating the scale and unit of the measurements. The user draws a line of a
        /// known length with two markers and enters its length in the calibration panel.
        /// Measuring is disabled until the calibration is finished.
        /// </summary>
        public void StartCalibration()
        {
            if (calibrating)
                return;

            calibrating = true;

            foreach (Button b in measurementsPanel.GetComponentsInChildren<Button>())
                b.interactable = false;

            calibrationPanel.SetActive(true);
        }

        /// <summary>
        /// Turn on/off whether the markers should be unselected after a measurement has been
        /// taken with these markers.
        /// </summary>
        /// <param name="val"> True for on, false for off. </param>
        public void SetUnselectAfterMeasurement(bool val)
        {
            unselectAfterMeasurement = val;
        }

        /// <summary> Turn on/off selecting the marker when it is created. </summary>
        /// <param name="val"> True for on, false for off. </param>
        public void SetSelectNewMarkers(bool val)
        {
            selectNewMarkers = val;
        }

        /// <summary>
        /// Select the marker or unselect the marker if it was already selected.
        /// </summary>
        /// <param name="marker"> The marker to select/unselect. </param>
        public void SelectUnselectMarker(GameObject marker)
        {
            if (!calibrating)
            {
                if (markersInv.selected.Contains(marker))
                    markersInv.Unselect(marker);
                else
                    markersInv.Select(marker);
            }
        }

        /// <summary> Select or unselect all markers in the scene. </summary>
        /// <param name="select"> True for select, false for unselect. </param>
        public void SelectUnselectAllMarkers(bool select)
        {
            if (select)
                markersInv.SelectAll();
            else
                markersInv.UnselectAll();

            ReportMarkerSelection();
        }

        /// <summary> Select the markers that are not selected and unselect the selected ones. </summary>
        public void InvertMarkerSelection()
        {
            markersInv.InvertSelection();
            ReportMarkerSelection();
        }

        /// <summary>
        /// Delete the selected markers and the measurements that use them.
        /// </summary>
        public void DeleteSelectedMarkers()
        {
            List<GameObject> selectedMarkers = new List<GameObject>(markersInv.selected);

            if (selectedMarkers.Count == 0)
            {
                EnqueueMessage("No markers selected");
                return;
            }

            foreach (GameObject marker in selectedMarkers)
                DeleteMarker(marker);

            EnqueueMessage(selectedMarkers.Count + (selectedMarkers.Count == 1 ? " marker deleted" : " markers deleted"));
        }

        // Tell the user how many markers are selected.
        void ReportMarkerSelection()
        {
            EnqueueMessage(markersInv.selected.Count + " of " + markersInv.markers.Count + " markers selected");
        }

        /// <summary>
        /// Select a measurement or unselect the measurement if it was already selected.
        /// </summary>
        /// <param name="label"> The label of the measurement to select. </param>
        public void SelectUnselectMeasurement(GameObject label)
        {
            if (measurementsInv.selectedLabel == label)
            {
                measurementsInv.Unselect();
            }
            else
            {
                measurementsInv.Select(label);
            }
        }

        /// <summary>
        /// Add a marker to the scene. If calibration is on, the marker is used to draw the
        /// calibration line. Otherwise the marker can be used for taking measurements.
        ///  </summary>
        public void AddMarker()
        {
            GameObject newMarker = markerPlacer.PlaceMarker();

            if (calibrating)
            {
                calibMarkers.Add(newMarker);

                if (calibMarkers.Count < 2)
                {
                    return;
                }
                else if (calibMarkers.Count > 2)
                {
                    GameObject overflow = calibMarkers[0];
                    calibMarkers.Remove(overflow);
                    Destroy(overflow);
                }

                if (calibLine != null)
                    Destroy(calibLine);

                Vector3 p1 = calibMarkers[0].transform.position;
                Vector3 p2 = calibMarkers[1].transform.position;
                calibLine = VisualizationUtils.DrawLine(visualizationPresets.linePrefab, p1, p2);
            }
            else
            {
                markersInv.Add(newMarker);

                if (selectNewMarkers)
                    markersInv.Select(newMarker);

                PushUndo(() =>
                {
                    if (newMarker == null)
                        return false;

                    DeleteMarker(newMarker);
                    return true;
                });
            }
        }

        /// <summary>
        /// Remove a given marker and all the measurements attached to it from the scene.
        /// </summary>
        /// <param name="marker"> The marker to remove. </param>
        public void DeleteMarker(GameObject marker)
        {
            if (calibrating)
            {
                Destroy(marker);
            }
            else
            {
                measurementsInv.RemoveMeasurementsOfMarker(marker);
                markersInv.Remove(marker);
            }
        }

        void PushUndo(Func<bool> undo)
        {
            undoStack.Add(undo);

            if (undoStack.Count > maxUndo)
                undoStack.RemoveAt(0);
        }

        /// <summary>
        /// Undo the last thing the user added: a marker or a measurement. Things that were already
        /// deleted are skipped.
        /// </summary>
        public void Undo()
        {
            while (undoStack.Count > 0)
            {
                Func<bool> undo = undoStack[undoStack.Count - 1];
                undoStack.RemoveAt(undoStack.Count - 1);

                if (undo())
                {
                    EnqueueMessage("Undone");
                    return;
                }
            }

            EnqueueMessage("Nothing to undo");
        }

        /// <summary> Take a snapshot of what the user sees, after a countdown. </summary>
        public void TakeSnapshot()
        {
            snapshotManager.AddSnapshot();
        }

        /// <summary>
        /// Remove an object from the scene, together with the markers that were placed on it and
        /// the measurements that use these markers.
        /// </summary>
        /// <param name="scalable"> The object to remove. </param>
        public void RemoveObject(ScalableObject scalable)
        {
            if (scalable == null)
                return;

            foreach (GameObject marker in new List<GameObject>(markersInv.markers))
            {
                if (MarkerAttachment.GetTarget(new[] { marker }) == scalable)
                    DeleteMarker(marker);
            }

            // Calibration markers are not in the inventory.
            foreach (GameObject marker in new List<GameObject>(calibMarkers))
            {
                if (MarkerAttachment.GetTarget(new[] { marker }) == scalable)
                {
                    calibMarkers.Remove(marker);
                    Destroy(marker);
                }
            }

            Destroy(scalable.gameObject);
        }

        /// <summary> Delete the measurement attached to the given label. </summary>
        /// <param name="label"> The label of the measurement that needs to be deleted. </param>
        public void DeleteMeasurement(GameObject label)
        {
            measurementsInv.RemoveMeasurementOfLabel(label);
        }

        /// <summary>
        /// Save the measurement data locally.
        /// </summary>
        public void Download()
        {
            if (measurementsInv.measurements.Count > 0)
            {
                string path = measurementsInv.Download(markersInv.markers);
                EnqueueMessage("Data saved to " + path);
            }
            else
            {
                EnqueueMessage("Nothing to save");
            }
        }
    }
}
