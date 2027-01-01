using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LocalFormulaRacing
{
    // Baked by Tools/ArtPipeline/blender/build_apex.py. The static shell is shared
    // across the grid, but each driver keeps their own pivots, paint and damage.
    static class ApexBody
    {
        static readonly Dictionary<string, Mesh> parts = new Dictionary<string, Mesh>();
        static bool loaded;

        static void Load()
        {
            loaded = true;
            var asset = Resources.Load<TextAsset>("Presentation/ApexBody");
            if (!asset)
            {
                Debug.LogWarning("[Apex] Missing body meshes. Using fallback geometry.");
                return;
            }

            using (var input = new BinaryReader(new MemoryStream(asset.bytes)))
            {
                if (input.ReadUInt32() != 0x31585041) throw new InvalidDataException("Expected APX1");
                int count = input.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    string name = input.ReadString();
                    var vertices = new Vector3[input.ReadInt32()];
                    var triangles = new int[3 * input.ReadInt32()];
                    var uv = new Vector2[vertices.Length];
                    for (int v = 0; v < vertices.Length; v++)
                    {
                        var point = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                        vertices[v] = point;
                        uv[v] = new Vector2(point.x + point.y * .5f, point.z);
                    }
                    for (int t = 0; t < triangles.Length; t++) triangles[t] = input.ReadUInt16();
                    parts.Add(name, new Mesh { name = "Apex / " + name, vertices = vertices, uv = uv, triangles = triangles });
                }
            }
        }

        public static bool Has(string name)
        {
            if (!loaded) Load();
            return parts.ContainsKey(name);
        }

        public static bool Attach(Transform parent, string name, Vector3 pivot, Quaternion rotation, Vector3 scale, Material material)
        {
            if (!Has(name)) return false;
            Mesh mesh = parts[name];
            // Convert from the model's rest pose once. Wheel geometry is already
            // a unit cylinder in local space, including its rounded shoulders.
            if (mesh.isReadable)
            {
                if (name != "open wheel")
                {
                    var vertices = mesh.vertices;
                    Quaternion inverse = Quaternion.Inverse(rotation);
                    for (int i = 0; i < vertices.Length; i++)
                        vertices[i] = inverse * (vertices[i] - pivot);
                    mesh.vertices = vertices;
                }
                mesh.RecalculateBounds();
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.UploadMeshData(true);
            }

            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pivot;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return true;
        }
    }
}
