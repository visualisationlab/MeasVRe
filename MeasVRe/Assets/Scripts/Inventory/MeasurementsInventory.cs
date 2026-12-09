using System;
using System.IO;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;


namespace MeasVRe.Inventory
{
    /// <summary>
    /// Manages all taken measurements and takes care of saving data locally and submitting changes
    /// to the log manager.
    /// </summary>
    [CreateAssetMenu(fileName = "MeasurementsInventory", menuName = "MeasVRe/MeasurementsInventory", order = 0)]
    public class MeasurementsInventory : ScriptableObject
    {
        [SerializeField]
        [Tooltip("Manages uploading changes to a logging server.")]

        Log.LogManager logManager;

        [SerializeField]
        [Tooltip("The VisualizationPresets asset that holds prefabs and other data for measurements visualisation.")]
        VisualizationPresets presets;

        // Available formats for downloading the data.
        enum DataFormat { CSV, JSON };

        DataFormat dataFormat = DataFormat.CSV;

        List<IMeasurable> m_measurements = new List<IMeasurable>();

        /// <summary>  List of all taken measurements. </summary>
        public ReadOnlyCollection<IMeasurable> measurements { get; private set; }

        /// <summary>  Currently selected measurement. </summary>
        public IMeasurable selected { get; private set; }

        /// <summary>  Label of the selected measurement. </summary>
        public GameObject selectedLabel { get; private set; }

        /// <summary>  Path to the folder of the downloads. </summary>
        public string dataPath { get; set; } = "Data/";

        private void OnEnable()
        {
            measurements = m_measurements.AsReadOnly();
        }

        // This is called to find the measurement we need to select/delete
        // when a label is selected/deleted.
        IMeasurable GetMeasurementOfLabel(GameObject label)
        {
            // Iterate backwards because it is likely that user
            // will select/remove recent measurements.
            for (int i = measurements.Count - 1; i >= 0; i--)
            {
                if (measurements[i].GetLabel() == label)
                    return measurements[i];
            }

            return null;
        }

        /// <summary>  Add a measurement to the inventory </summary>
        /// <param name="measurement">  The new measurement. </param>
        public void Add(IMeasurable measurement)
        {
            if (!m_measurements.Contains(measurement))
            {
                m_measurements.Add(measurement);
                logManager.RegisterChange(Log.Changes.ChangeType.Added, measurement);
            }
        }

        /// <summary>  Remove a measurement from the inventory </summary>
        /// <param name="measurement">  The measurement to remove. </param>
        public void Remove(IMeasurable measurement)
        {
            if (m_measurements.Remove(measurement))
            {
                measurement.RemoveVisualization();
                logManager.RegisterChange(Log.Changes.ChangeType.Deleted, measurement);

                if (selected == measurement)
                    selected = null;
            }
        }

        /// <summary>
        /// Select the measurement given by a label.
        /// The currently selected measurement will be unselected.
        /// </summary>
        /// <param name="label">  Label of the measurement to select. </param>
        public void Select(GameObject label)
        {
            if (selected != null)
                Unselect();

            label.GetComponentInChildren<Image>().color = presets.selectedLabelColor;
            selectedLabel = label;
            selected = GetMeasurementOfLabel(label);
        }

        /// <summary>  Unselect the currently selected measurement. </summary>
        public void Unselect()
        {
            selectedLabel.GetComponentInChildren<Image>().color = presets.baseLabelColor;
            selected = null;
            selectedLabel = null;
        }

        /// <summary> The snapshots that were taken. They are not connected to measurements. </summary>
        public List<Snapshot> snapshots { get; } = new List<Snapshot>();

        /// <summary> Add a snapshot. </summary>
        /// <param name="texture"> The picture. </param>
        /// <returns> The new snapshot. </returns>
        public Snapshot AddSnapshot(Texture2D texture)
        {
            Snapshot newSnapshot = new Snapshot(texture);
            snapshots.Add(newSnapshot);
            return newSnapshot;
        }

        /// <summary> Remove a snapshot. </summary>
        /// <param name="snapshot"> The snapshot to remove. </param>
        public void RemoveSnapshot(Snapshot snapshot)
        {
            if (snapshots.Remove(snapshot))
                Destroy(snapshot.texture);
        }

        /// <summary> Remove all measurements attached to a given marker. </summary>
        /// <param name="marker"> The marker to remove the measurements of. </param>
        public void RemoveMeasurementsOfMarker(GameObject marker)
        {
            // Iterate backwards because to remove elements while iterating.
            for (int i = measurements.Count - 1; i >= 0; i--)
            {
                if (measurements[i].markers.Contains(marker))
                    Remove(measurements[i]);
            }
        }

        /// <summary> Delete the measurement given by a label. </summary>
        /// <param name="label"> The label of the measurement. </param>
        public void RemoveMeasurementOfLabel(GameObject label)
        {
            Remove(GetMeasurementOfLabel(label));
        }

        /// <summary>
        /// Recalculate and revisualize all measurements attached to the given marker.
        /// This is called when a marker is moved.
        /// </summary>
        /// <param name="marker"> The moved marker. </param>
        public void UpdateMeasurementsOfMarker(GameObject marker)
        {
            for (int i = measurements.Count - 1; i >= 0; i--)
            {
                if (measurements[i].markers.Contains(marker))
                    Revisualize(measurements[i], true);
            }
        }

        /// <summary>
        /// Recalculate and revisualize all measurements taken with markers on the given scalable
        /// object. This is called when the object is grown or shrunk, so that the lines and
        /// labels follow the markers and the values use the new scale.
        /// </summary>
        /// <param name="scalable"> The object that was scaled. </param>
        /// <param name="log">
        /// Whether to register the change with the log manager. This is false while the object is
        /// still being scaled to avoid flooding the logging server.
        /// </param>
        public void UpdateMeasurementsOfScalable(ScalableObject scalable, bool log)
        {
            for (int i = measurements.Count - 1; i >= 0; i--)
            {
                if (MarkerAttachment.GetTarget(measurements[i].markers) == scalable)
                    Revisualize(measurements[i], log);
            }
        }

        // Destroying and reinstantiating a large amount of visualization objects can become
        // costly. Should consider updating the visualization objects instead.
        void Revisualize(IMeasurable measurement, bool log)
        {
            measurement.RemoveVisualization();
            measurement.Measure();

            if (selected == measurement)
            {
                GameObject label = measurement.GetLabel();
                label.GetComponentInChildren<Image>().color = presets.selectedLabelColor;
                selectedLabel = label;
            }

            if (log)
                logManager.RegisterChange(Log.Changes.ChangeType.Modified, measurement);
        }

        /// <summary>
        /// Create a new project on the logging server and set all current measurements
        /// and snapshots as new changes.
        /// </summary>
        public void CreateProject()
        {
            List<Snapshot> allSnapshots = new List<Snapshot>();
            foreach (IMeasurable measurement in measurements)
                allSnapshots.AddRange(measurement.snapshots);

            logManager.CreateProject(m_measurements, allSnapshots);
        }

        /// <summary> Set the data format for saving data locally. </summary>
        /// <param name="format"></param>
        public void SetDataFormat(string format)
        {
            dataFormat = (DataFormat)Enum.Parse(typeof(DataFormat), format);
        }

        /// <summary>
        /// Save the snapshots as PNG files and the measurements as a JSON
        /// or CSV file on the device.
        /// </summary>
        /// <returns> Path to the file. </returns>
        public string Download()
        {
            string folder = Path.Combine(Application.persistentDataPath, dataPath);
            Directory.CreateDirectory(folder);
            string filePath;

            string stamp = DateTime.Now.ToString("yyyy-dd-M-HHmmss");

            if (dataFormat == DataFormat.CSV)
            {
                filePath = folder + stamp + ".csv";
                WriteToCSV(folder, filePath);
            }
            else
            {
                filePath = folder + stamp + ".json";
                WriteToJSON(folder, filePath);
            }

            SaveSnapshots(folder + stamp);
            return filePath;
        }

        void WriteToJSON(string folder, string filePath)
        {
            using (StreamWriter sw = File.CreateText(filePath))
            {
                sw.WriteLine("\"measurements\":[");

                for (int i = 0; i < measurements.Count; i++)
                {
                    sw.Write(measurements[i].ToJSON());

                    if (i != measurements.Count - 1)
                        sw.WriteLine(",");
                }

                sw.WriteLine("]");
            }
        }

        void WriteToCSV(string folder, string filePath)
        {
            using (StreamWriter sw = File.CreateText(filePath))
            {
                // Each measurement gets columns for the coordinates of its markers. The number of
                // columns is that of the measurement with the most markers.
                int maxMarkers = 0;
                foreach (IMeasurable m in measurements)
                    maxMarkers = Math.Max(maxMarkers, m.markers.Count);

                string header = "type,value,unit";
                for (int i = 1; i <= maxMarkers; i++)
                    header += ",marker" + i + "_x,marker" + i + "_y,marker" + i + "_z";

                sw.WriteLine(header);

                foreach (IMeasurable m in measurements)
                {
                    sw.Write(m.ToCSV() + m.MarkersToCSV(maxMarkers));

                    sw.Write("\n");
                }
            }
        }

        // Save the snapshots as PNG files next to the data file. Their names start with the name of the data file.
        void SaveSnapshots(string pathWithoutExtension)
        {
            for (int i = 0; i < snapshots.Count; i++)
            {
                byte[] image = snapshots[i].encoded;
                string imagePath = pathWithoutExtension + "-snapshot-" + i + ".png";
                new System.Threading.Thread(() => File.WriteAllBytes(imagePath, image)).Start();
            }
        }
    }
}
