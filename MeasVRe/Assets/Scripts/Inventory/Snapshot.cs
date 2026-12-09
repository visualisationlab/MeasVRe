using UnityEngine;

namespace MeasVRe
{
    /// <summary>
    /// Class for storing a snapshot.
    /// </summary>
    public class Snapshot
    {
        /// <summary>
        /// The measurement of this snapshot. Snapshots are not connected to measurements, so this is null. It
        /// remains for the logging server, which only accepts snapshots of a measurement.
        /// </summary>
        public IMeasurable measurement;

        /// <summary> The file name id of the snapshot on the logging server. </summary>
        public string id = "";

        /// <summary> The snapshot encoded as PNG. </summary>
        public byte[] encoded;

        /// <summary> The snapshot as a texture. </summary>
        public Texture2D texture;

        public Snapshot(Texture2D texture)
        {
            this.texture = texture;
            encoded = this.texture.EncodeToPNG();
        }
    }
}
