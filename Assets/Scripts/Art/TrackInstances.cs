using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace F1Game.Art
{
    // Unity culls an instanced draw as a unit. Limit it to one spatial cell.
    public sealed class TrackInstances : MonoBehaviour
    {
        const int Capacity = 256;
        const float CellSize = 128f;

        struct Part
        {
            public Mesh mesh;
            public Material material;
            public Matrix4x4 local;
        }

        sealed class Batch
        {
            public Mesh mesh;
            public RenderParams parameters;
            public readonly List<Matrix4x4> matrices = new List<Matrix4x4>();
        }

        readonly Dictionary<GameObject, Part[]> parts = new Dictionary<GameObject, Part[]>();
        readonly Dictionary<(Mesh, Material, int, int), Batch> cells =
            new Dictionary<(Mesh, Material, int, int), Batch>();
        readonly List<Batch> batches = new List<Batch>();

        public bool Add(GameObject template, Vector3 position, Quaternion rotation)
        {
            if (!SystemInfo.supportsInstancing) return false;
            if (!parts.TryGetValue(template, out Part[] geometry))
            {
                var filters = template.GetComponentsInChildren<MeshFilter>(true);
                geometry = new Part[filters.Length];
                for (int i = 0; i < filters.Length; i++)
                {
                    var filter = filters[i];
                    var renderer = filter.GetComponent<MeshRenderer>();
                    var mesh = filter.sharedMesh;
                    if (!renderer || !mesh || mesh.subMeshCount != 1 ||
                        !renderer.sharedMaterial || !renderer.sharedMaterial.enableInstancing) return false;
                    geometry[i] = new Part
                    {
                        mesh = mesh, material = renderer.sharedMaterial,
                        local = template.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix
                    };
                }
                parts.Add(template, geometry);
            }

            Matrix4x4 world = Matrix4x4.TRS(position, rotation, Vector3.one);
            foreach (var part in geometry)
                AddMesh(part.mesh, part.material, world * part.local);
            return geometry.Length != 0;
        }

        public void AddMesh(Mesh mesh, Material material, Matrix4x4 matrix)
        {
            int x = Mathf.FloorToInt(matrix.m03 / CellSize);
            int z = Mathf.FloorToInt(matrix.m23 / CellSize);
            var key = (mesh, material, x, z);
            if (!cells.TryGetValue(key, out Batch batch) || batch.matrices.Count == Capacity)
            {
                batch = new Batch
                {
                    mesh = mesh,
                    parameters = new RenderParams(material)
                    {
                        shadowCastingMode = ShadowCastingMode.On,
                        receiveShadows = true,
                        lightProbeUsage = LightProbeUsage.BlendProbes,
                        reflectionProbeUsage = ReflectionProbeUsage.Simple
                    }
                };
                cells[key] = batch;
                batches.Add(batch);
            }
            batch.matrices.Add(matrix);
        }

        void LateUpdate()
        {
            foreach (var batch in batches)
                Graphics.RenderMeshInstanced(batch.parameters, batch.mesh, 0, batch.matrices);
        }
    }
}
