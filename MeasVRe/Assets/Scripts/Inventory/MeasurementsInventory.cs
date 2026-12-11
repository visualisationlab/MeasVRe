using System;
using System.IO;
using System.Globalization;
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
        /// Save the snapshots as PNG files and the measurements as CSV or JSON on the device.
        /// The data consists of a table with all markers (3D coordinates) and, for each type of
        /// measurement, a table with the measurements of that type that refer to the markers by
        /// their index (starting at 0) in the markers table.
        /// </summary>
        /// <param name="allMarkers"> All markers in the scene. </param>
        /// <returns> Path to the file, or the pattern of the files for CSV. </returns>
        public string Download(IEnumerable<GameObject> allMarkers)
        {
            string folder = Path.Combine(Application.persistentDataPath, dataPath);
            Directory.CreateDirectory(folder);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);

            // The markers table: the markers in the scene, then any marker of a measurement that is not in it.
            List<GameObject> markerTable = new List<GameObject>();
            Dictionary<GameObject, int> markerIndex = new Dictionary<GameObject, int>();
            List<GameObject> candidates = new List<GameObject>(allMarkers);
            foreach (IMeasurable m in measurements)
                candidates.AddRange(m.markers);

            foreach (GameObject marker in candidates)
            {
                if (marker != null && !markerIndex.ContainsKey(marker))
                {
                    markerIndex.Add(marker, markerTable.Count);
                    markerTable.Add(marker);
                }
            }

            // The measurements grouped by type, in order of first appearance.
            List<string> typeNames = new List<string>();
            Dictionary<string, List<IMeasurable>> byType = new Dictionary<string, List<IMeasurable>>();
            foreach (IMeasurable m in measurements)
            {
                if (!byType.ContainsKey(m.typeName))
                {
                    typeNames.Add(m.typeName);
                    byType.Add(m.typeName, new List<IMeasurable>());
                }

                byType[m.typeName].Add(m);
            }

            string unit = presets.currentUnit.ToString();
            string filePath;

            if (dataFormat == DataFormat.CSV)
            {
                WriteMarkersCSV(folder + stamp + "-markers.csv", markerTable, unit);
                foreach (string typeName in typeNames)
                    WriteTypeCSV(folder + stamp + "-" + FileSafe(typeName) + ".csv", byType[typeName], markerIndex);

                filePath = folder + stamp + "-*.csv";
            }
            else
            {
                filePath = folder + stamp + ".json";
                WriteJSON(filePath, markerTable, typeNames, byType, markerIndex, unit);
            }

            SaveSnapshots(folder + stamp);
            return filePath;
        }

        // The coordinates of a marker in the unit of the measurements. For markers on an imported
        // object these are relative to the origin of the object and at its original scale, in the
        // coordinate system of the file: the importer negates x to get Unity's left-handed system,
        // so x is negated back here.
        Vector3 Coordinates(GameObject marker)
        {
            Vector3 c = MarkerAttachment.GetModelPosition(marker) * presets.scaleFactor;

            if (marker.TryGetComponent(out MarkerAttachment attachment) && attachment.target != null)
                c.x = -c.x;

            return c;
        }

        // Numbers are always written with a point as the decimal separator.
        static string Num(float number)
        {
            return number.ToString(CultureInfo.InvariantCulture);
        }

        static string FileSafe(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');

            return name;
        }

        void WriteMarkersCSV(string filePath, List<GameObject> markerTable, string unit)
        {
            using (StreamWriter sw = File.CreateText(filePath))
            {
                sw.WriteLine("index,x,y,z,unit");

                for (int i = 0; i < markerTable.Count; i++)
                {
                    Vector3 c = Coordinates(markerTable[i]);
                    sw.WriteLine(i + "," + Num(c.x) + "," + Num(c.y) + "," + Num(c.z) + "," + unit);
                }
            }
        }

        // One table for a type of measurement. The number of marker columns is that of the
        // measurement with the most markers (a trace can have any number).
        void WriteTypeCSV(string filePath, List<IMeasurable> ofType, Dictionary<GameObject, int> markerIndex)
        {
            int columns = 0;
            foreach (IMeasurable m in ofType)
                columns = Math.Max(columns, m.markers.Count);

            using (StreamWriter sw = File.CreateText(filePath))
            {
                string header = "value,unit";
                for (int i = 1; i <= columns; i++)
                    header += ",marker" + i;

                sw.WriteLine(header);

                foreach (IMeasurable m in ofType)
                {
                    string row = m.valueText + "," + m.valueUnit;
                    for (int i = 0; i < columns; i++)
                        row += "," + (i < m.markers.Count ? markerIndex[m.markers[i]].ToString() : "");

                    sw.WriteLine(row);
                }
            }
        }

        void WriteJSON(string filePath, List<GameObject> markerTable, List<string> typeNames,
                       Dictionary<string, List<IMeasurable>> byType, Dictionary<GameObject, int> markerIndex,
                       string unit)
        {
            using (StreamWriter sw = File.CreateText(filePath))
            {
                sw.WriteLine("{");
                sw.WriteLine("\"markers\":{\"unit\":\"" + unit + "\",\"coordinates\":[");

                for (int i = 0; i < markerTable.Count; i++)
                {
                    Vector3 c = Coordinates(markerTable[i]);
                    sw.WriteLine("[" + Num(c.x) + "," + Num(c.y) + "," + Num(c.z) + "]" +
                                 (i < markerTable.Count - 1 ? "," : ""));
                }

                sw.Write("]}");

                foreach (string typeName in typeNames)
                {
                    sw.WriteLine(",");
                    sw.WriteLine("\"" + typeName + "\":[");

                    List<IMeasurable> ofType = byType[typeName];
                    for (int i = 0; i < ofType.Count; i++)
                    {
                        IMeasurable m = ofType[i];
                        List<string> indices = new List<string>();
                        foreach (GameObject marker in m.markers)
                            indices.Add(markerIndex[marker].ToString());

                        sw.WriteLine("{\"value\":" + m.valueText + ",\"unit\":\"" + m.valueUnit +
                                     "\",\"markers\":[" + string.Join(",", indices) + "]}" +
                                     (i < ofType.Count - 1 ? "," : ""));
                    }

                    sw.Write("]");
                }

                sw.WriteLine();
                sw.WriteLine("}");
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
