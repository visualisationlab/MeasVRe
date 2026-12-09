using UnityEngine;
using System.Collections.Generic;
using System;
using System.Globalization;

namespace MeasVRe
{
    /// <summary>
    /// Class for implementing a measurement type.
    /// </summary>
    /// <typeparam name="T"> The type of the measured value. </typeparam>
    public abstract class Measurement<T> : IMeasurable
    {
        /// <summary> Value of the measurement. </summary>
        protected T value;

        /// <summary> String representation of the measurement type. </summary>
        protected string type;

        /// <summary>
        /// Objects used for visualizing the measurement. The values are objects to allow for
        /// GameObjects or a list of GameObjects.
        /// </summary>
        protected Dictionary<string, object> visualizationObjects = new Dictionary<string, object>();

        /// <summary>
        /// The VisualizationPresets asset that holds prefabs and other data
        /// for measurements visualisation.
        /// </summary>
        protected VisualizationPresets presets;

        /// <summary>
        /// Factor to convert a length in Unity units to the measured unit. This combines the
        /// calibrated scale factor with the current scale of the object that the markers are
        /// placed on, so the measured value stays the same when the object is grown or shrunk.
        /// </summary>
        protected float lengthFactor => presets.scaleFactor / MarkerAttachment.GetModelScale(markers);

        /// <inheritdoc/>
        public int id { get; set; } = -1;

        /// <inheritdoc/>
        public List<GameObject> markers { get; protected set; }

        /// <inheritdoc/>
        public List<Snapshot> snapshots { get; protected set; } = new List<Snapshot>();

        protected Measurement(string type, List<GameObject> markers, VisualizationPresets visualizationPresets)
        {
            this.type = type;
            this.markers = markers;
            presets = visualizationPresets;
        }

        /// <summary> Calculate the measurement. </summary>
        /// <returns> The calculated value. </returns>
        public abstract T CalculateMeasurement();

        /// <summary>
        /// Spawn objects in the scene to visualize the measured value. All instantiated
        /// visualization objects shoudl be added to visualizationObjects to be able to destroy them
        /// when the measurement is deleted. The label must be stored in
        /// visualizationObjects["label"] or GetLabel() should be overriden to be able to find
        /// the measurement with a label.
        /// </summary>
        public abstract void VisualizeMeasurement();

        /// <inheritdoc/>
        public void Measure()
        {
            this.value = CalculateMeasurement();
            VisualizeMeasurement();
        }

        /// <inheritdoc />
        public virtual GameObject GetLabel()
        {
            return visualizationObjects["label"] as GameObject;
        }

        /// <inheritdoc />
        public virtual void RemoveVisualization()
        {
            foreach (var item in visualizationObjects.Values)
            {
                Debug.Log(item);

                if (item is GameObject)
                {
                    UnityEngine.Object.Destroy((GameObject)item);
                }
                else if (item is List<GameObject>)
                {
                    List<GameObject> objectList = (List<GameObject>)item;
                    foreach (GameObject obj in objectList)
                    {
                        UnityEngine.Object.Destroy(obj);
                    }
                }
            }

            visualizationObjects.Clear();
        }

        /// <inheritdoc />
        public string lengthUnit => presets.currentUnit.ToString();

        /// <inheritdoc />
        public List<Vector3> GetMarkerCoordinates()
        {
            List<Vector3> coordinates = new List<Vector3>();

            foreach (GameObject marker in markers)
                coordinates.Add(MarkerAttachment.GetModelPosition(marker) * presets.scaleFactor);

            return coordinates;
        }

        // Numbers are always written with a point as the decimal separator.
        static string Format(float number)
        {
            return number.ToString(CultureInfo.InvariantCulture);
        }

        /// <inheritdoc />
        public virtual string ToJSON()
        {
            string valueText = Convert.ToString(value, CultureInfo.InvariantCulture);
            string json = String.Format(CultureInfo.InvariantCulture,
                                        "{{\"id\":{0},\"type\":\"{1}\",\"value\":{2},\"unit\":\"{3}\",\"markers\":[",
                                        id, type, valueText, lengthUnit);

            foreach (GameObject marker in markers)
            {
                Vector3 pos = marker.transform.position;
                json += String.Format(CultureInfo.InvariantCulture, "[{0},{1},{2}],", pos.x, pos.y, pos.z);
            }

            // The coordinates of the markers in the unit of the measurement.
            json = json.Trim(',') + "],\"coordinates\":[";
            foreach (Vector3 c in GetMarkerCoordinates())
                json += String.Format(CultureInfo.InvariantCulture, "[{0},{1},{2}],", c.x, c.y, c.z);

            return json.Trim(',') + "]}";
        }

        /// <inheritdoc />
        public virtual string ToCSV()
        {
            return type + "," + Convert.ToString(value, CultureInfo.InvariantCulture) + "," + lengthUnit;
        }

        /// <inheritdoc />
        public string MarkersToCSV(int columns)
        {
            string csv = "";
            List<Vector3> coordinates = GetMarkerCoordinates();

            for (int i = 0; i < columns; i++)
            {
                csv += i < coordinates.Count
                       ? "," + Format(coordinates[i].x) + "," + Format(coordinates[i].y) + "," + Format(coordinates[i].z)
                       : ",,,";
            }

            return csv;
        }
    }
}
