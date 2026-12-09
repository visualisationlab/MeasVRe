using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace MeasVRe.Import
{
    /// <summary>
    /// Mesh data read from a Wavefront OBJ file. All objects and groups in the file are merged
    /// into one mesh. Materials and texture coordinates are ignored.
    /// </summary>
    public class ObjData
    {
        /// <summary> Vertex positions. </summary>
        public Vector3[] vertices;

        /// <summary> Vertex normals. They are calculated if the file does not contain normals. </summary>
        public Vector3[] normals;

        /// <summary> Triangle indices. </summary>
        public int[] triangles;
    }

    /// <summary>
    /// Reads OBJ files. The parser does not use the Unity API, so it can be run on another thread,
    /// which is useful for large files. It works on the bytes of the file, without creating strings, which is
    /// several times faster than reading lines of text.
    /// </summary>
    public static class ObjParser
    {
        const int bufferSize = 1 << 22;

        // Growing array, which is faster than a List for millions of elements.
        struct Buffer<T>
        {
            public T[] items;
            public int count;

            public void Add(T item)
            {
                if (items == null)
                    items = new T[1024];
                else if (count == items.Length)
                    Array.Resize(ref items, items.Length * 2);

                items[count++] = item;
            }

            public T[] ToArray()
            {
                T[] result = new T[count];
                if (count > 0)
                    Array.Copy(items, result, count);
                return result;
            }
        }

        // State while reading the file.
        class State
        {
            public Buffer<Vector3> positions;
            public Buffer<Vector3> fileNormals;
            public Buffer<Vector3> vertices;
            public Buffer<Vector3> normals;
            public Buffer<int> triangles;

            // Mesh vertex of every position, and the normal index that it was created with.
            public Buffer<int> plainVertex;
            public Buffer<int> plainNormal;

            // Maps a (position index, normal index) pair of the file to a vertex of the mesh.
            public Dictionary<long, int> lookup = new Dictionary<long, int>();

            public int[] face = new int[16];
            public int faceCount;
            public bool missingNormals;
        }

        /// <summary> Read the mesh data from an OBJ file. </summary>
        /// <param name="path"> Path to the file. </param>
        /// <param name="progress"> Optional. Called regularly from the reading thread with the fraction (0-1) of the file that has been read. </param>
        /// <returns> The vertices, normals and triangles in the file. </returns>
        /// <exception cref="InvalidDataException"> If the file does not contain any triangles. </exception>
        public static ObjData Parse(string path, Action<float> progress = null)
        {
            State s = new State();

            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16))
            {
                long length = Math.Max(1, stream.Length);
                byte[] buffer = new byte[bufferSize];
                int filled = 0;
                bool endOfFile = false;

                while (!endOfFile)
                {
                    int read = stream.Read(buffer, filled, buffer.Length - filled);
                    if (read == 0)
                        endOfFile = true;
                    filled += read;

                    // Handle all complete lines in the buffer.
                    int start = 0;
                    while (start < filled)
                    {
                        int end = Array.IndexOf(buffer, (byte)'\n', start, filled - start);
                        if (end < 0)
                        {
                            // The last line of the file does not end with a newline.
                            if (!endOfFile)
                                break;

                            end = filled;
                        }

                        ParseLine(buffer, start, end, s);
                        start = end + 1;
                    }

                    // Keep the rest of an incomplete line for the next round. A line that does not fit in the
                    // buffer is not a valid OBJ line.
                    int rest = Math.Max(0, filled - start);
                    if (rest == buffer.Length)
                        rest = 0;
                    else if (rest > 0)
                        Buffer.BlockCopy(buffer, start, buffer, 0, rest);

                    filled = rest;
                    progress?.Invoke((float)stream.Position / length);
                }
            }

            if (s.triangles.count == 0)
                throw new InvalidDataException("The file does not contain any faces.");

            ObjData data = new ObjData
            {
                vertices = s.vertices.ToArray(),
                triangles = s.triangles.ToArray()
            };

            data.normals = s.missingNormals || s.normals.count != s.vertices.count
                ? CalculateNormals(data.vertices, data.triangles)
                : s.normals.ToArray();

            return data;
        }

        // Smooth vertex normals, calculated in the same way as Mesh.RecalculateNormals does. This is done here,
        // on the reading thread, because it takes a long time for large meshes.
        static Vector3[] CalculateNormals(Vector3[] vertices, int[] triangles)
        {
            Vector3[] normals = new Vector3[vertices.Length];

            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                Vector3 normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                normals[a] += normal;
                normals[b] += normal;
                normals[c] += normal;
            }

            for (int i = 0; i < normals.Length; i++)
                normals[i].Normalize();

            return normals;
        }

        // Read one line, from start (inclusive) to end (exclusive).
        static void ParseLine(byte[] b, int start, int end, State s)
        {
            if (end - start < 2)
                return;

            // Lines that cannot be read are skipped, for example the last line of a file that
            // was not copied completely.
            byte c0 = b[start], c1 = b[start + 1];

            if (c0 == (byte)'v' && c1 == (byte)' ')
            {
                if (TryParseVector(b, start + 2, end, out Vector3 position))
                    s.positions.Add(position);
            }
            else if (c0 == (byte)'v' && c1 == (byte)'n' && end - start > 2 && b[start + 2] == (byte)' ')
            {
                if (TryParseVector(b, start + 3, end, out Vector3 normal))
                    s.fileNormals.Add(normal);
            }
            else if (c0 == (byte)'f' && c1 == (byte)' ')
            {
                if (!TryParseFace(b, start + 2, end, s))
                    return;

                // Triangulate the polygon as a fan.
                int[] face = s.face;
                for (int i = 2; i < s.faceCount; i++)
                {
                    // The x axis is flipped to convert to Unity's left-handed coordinate
                    // system, which reverses the winding order.
                    s.triangles.Add(face[0]);
                    s.triangles.Add(face[i]);
                    s.triangles.Add(face[i - 1]);
                }
            }
        }

        static bool IsSpace(byte c)
        {
            return c == (byte)' ' || c == (byte)'\t' || c == (byte)'\r';
        }

        // Parse three floats separated by spaces. The x coordinate is negated to convert to Unity's
        // left-handed coordinate system.
        static bool TryParseVector(byte[] b, int i, int end, out Vector3 result)
        {
            result = default;

            if (!TryParseFloat(b, ref i, end, out float x) || !TryParseFloat(b, ref i, end, out float y) ||
                !TryParseFloat(b, ref i, end, out float z))
                return false;

            result = new Vector3(-x, y, z);
            return true;
        }

        static readonly float[] powersOfTen =
        {
            1f, 1e1f, 1e2f, 1e3f, 1e4f, 1e5f, 1e6f, 1e7f, 1e8f, 1e9f, 1e10f
        };

        // Parse a number such as -1.5, 2e-3 or .25 after skipping spaces. Simple numbers are converted here, because
        // it is much faster than float.Parse. Others are handed to float.Parse.
        static bool TryParseFloat(byte[] b, ref int i, int end, out float value)
        {
            value = 0f;
            while (i < end && IsSpace(b[i]))
                i++;

            int start = i;
            if (i >= end)
                return false;

            bool negative = false;
            if (b[i] == (byte)'-')
            {
                negative = true;
                i++;
            }
            else if (b[i] == (byte)'+')
            {
                i++;
            }

            long mantissa = 0;
            int digits = 0, fraction = 0;
            bool simple = true;

            while (i < end && b[i] >= (byte)'0' && b[i] <= (byte)'9')
            {
                if (digits < 18)
                    mantissa = mantissa * 10 + (b[i] - '0');
                else
                    simple = false;

                digits++;
                i++;
            }

            if (i < end && b[i] == (byte)'.')
            {
                i++;
                while (i < end && b[i] >= (byte)'0' && b[i] <= (byte)'9')
                {
                    if (digits < 18)
                    {
                        mantissa = mantissa * 10 + (b[i] - '0');
                        fraction++;
                    }

                    digits++;
                    i++;
                }
            }

            if (digits == 0)
                return false;

            // An exponent or other characters: use the slow method.
            if (i < end && !IsSpace(b[i]))
                simple = false;

            if (simple && fraction < powersOfTen.Length)
            {
                value = mantissa / powersOfTen[fraction];
                if (negative)
                    value = -value;

                return true;
            }

            while (i < end && !IsSpace(b[i]))
                i++;

            return float.TryParse(System.Text.Encoding.ASCII.GetString(b, start, i - start), NumberStyles.Float,
                                  CultureInfo.InvariantCulture, out value);
        }

        // Parse an integer, which can be negative. Stops at the first character that is not a digit.
        static bool TryParseInt(byte[] b, ref int i, int end, out int value)
        {
            value = 0;
            bool negative = false;
            if (i < end && b[i] == (byte)'-')
            {
                negative = true;
                i++;
            }

            int digits = 0;
            while (i < end && b[i] >= (byte)'0' && b[i] <= (byte)'9')
            {
                value = value * 10 + (b[i] - '0');
                digits++;
                i++;
            }

            if (negative)
                value = -value;

            return digits > 0;
        }

        static int AddVertex(State s, int positionIndex, int normalIndex)
        {
            int index = s.vertices.count;
            s.vertices.Add(s.positions.items[positionIndex]);

            if (normalIndex >= 0)
            {
                s.normals.Add(s.fileNormals.items[normalIndex]);
            }
            else
            {
                s.normals.Add(Vector3.zero);
                s.missingNormals = true;
            }

            return index;
        }

        // Parse the vertices of a face and write their mesh indices to the face list of the state.
        // Format of a vertex: v, v/vt, v//vn or v/vt/vn. Indices start at 1 and can be negative to
        // count back from the last vertex that was defined.
        static bool TryParseFace(byte[] b, int i, int end, State s)
        {
            s.faceCount = 0;

            while (true)
            {
                while (i < end && IsSpace(b[i]))
                    i++;

                if (i >= end)
                    break;

                if (!TryParseInt(b, ref i, end, out int v))
                    return false;

                int vn = 0;
                if (i < end && b[i] == (byte)'/')
                {
                    i++;
                    // Skip the texture coordinate.
                    while (i < end && b[i] >= (byte)'0' && b[i] <= (byte)'9')
                        i++;

                    if (i < end && b[i] == (byte)'/')
                    {
                        i++;
                        if (!TryParseInt(b, ref i, end, out vn))
                            vn = 0;
                    }
                }

                // Skip anything else in the token.
                while (i < end && !IsSpace(b[i]))
                    i++;

                int positionIndex = v > 0 ? v - 1 : s.positions.count + v;
                if (positionIndex < 0 || positionIndex >= s.positions.count)
                    return false;

                int normalIndex = -1;
                if (vn != 0)
                {
                    normalIndex = vn > 0 ? vn - 1 : s.fileNormals.count + vn;
                    if (normalIndex < 0 || normalIndex >= s.fileNormals.count)
                        return false;
                }

                // Most files use one normal for every use of a position. The mesh vertex of such a position is
                // found in an array, which is much faster than a dictionary lookup.
                while (s.plainVertex.count <= positionIndex)
                {
                    s.plainVertex.Add(-1);
                    s.plainNormal.Add(-2);
                }

                int meshIndex = s.plainVertex.items[positionIndex];
                if (meshIndex < 0)
                {
                    meshIndex = AddVertex(s, positionIndex, normalIndex);
                    s.plainVertex.items[positionIndex] = meshIndex;
                    s.plainNormal.items[positionIndex] = normalIndex;
                }
                else if (s.plainNormal.items[positionIndex] != normalIndex)
                {
                    // The position is used with different normals.
                    long key = ((long)positionIndex << 32) | (uint)(normalIndex + 1);
                    if (!s.lookup.TryGetValue(key, out meshIndex))
                    {
                        meshIndex = AddVertex(s, positionIndex, normalIndex);
                        s.lookup.Add(key, meshIndex);
                    }
                }

                if (s.faceCount == s.face.Length)
                    Array.Resize(ref s.face, s.face.Length * 2);

                s.face[s.faceCount++] = meshIndex;
            }

            return s.faceCount >= 3;
        }
    }
}
