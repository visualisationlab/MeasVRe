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

        /// <summary>
        /// Get the marker coordinates as comma-separated values: a leading comma and x, y, z
        /// for each marker, padded with empty values up to the given number of markers.
        /// </summary>
        /// <param name="columns"> The number of markers to write columns for. </param>
        /// <returns>A string with the coordinates, for example ",1,2,3,4,5,6".</returns>
        string MarkersToCSV(int columns);

        /// <summary> Get a JSON representation of the measurement. </summary>
        /// <returns>A string with the JSON data.</returns>
        string ToJSON();

        /// <summary> Get a CSV representation of the measurement. </summary>
        /// <returns>A string with the type, value and unit of the measurement as comma-separated values.</returns>
        string ToCSV();
    }
}