using System.Collections.Generic;
using UnityEngine;

namespace MeasVRe
{
    /// <summary>
    /// Interface for measurements. This interface can be used to perform operations with
    /// generic measurments.
    /// </summary>
    public interface IMeasurable
    {
        /// <summary> Id of the measurement on the logging server. </summary>
        int id { get; set; }

        /// <summary> Markers used for taking the measurement. </summary>
        List<GameObject> markers { get; }

        /// <summary> Snapshots of this measurement. </summary>
        List<Snapshot> snapshots { get; }

        /// <summary> Unit of the lengths in the measurement and of the marker coordinates. </summary>
        string lengthUnit { get; }

        /// <summary>
        /// Get the coordinates of the markers in the unit of the measurement. For markers on a scalable
        /// object these are relative to the origin of the object and at its original scale.
        /// </summary>
        /// <returns> One position for each marker, in the order of the markers. </returns>
        List<Vector3> GetMarkerCoordinates();

        /// <summary> Calculate the value of the measurement and create the visualization. </summary>
        void Measure();

        /// <summary> Get the label of the measurement. </summary>
        /// <returns>The label GameObject of the measurement.</returns>
        GameObject GetLabel();

        /// <summary> Remove all visualization objects of the measurement. </summary>
        void RemoveVisualization();

        /// <summary> Name of the measurement type, for example "Distance". </summary>
        string typeName { get; }

        /// <summary> The measured value as text, with a point as the decimal separator. </summary>
        string valueText { get; }

        /// <summary> Unit of the measured value, for example "m", "m2" or "degrees". </summary>
        string valueUnit { get; }

        /// <summary> Get a JSON representation of the measurement. </summary>
        /// <returns>A string with the JSON data.</returns>
        string ToJSON();
    }
}