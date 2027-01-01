using UnityEngine;
using UnityEngine.UI;

namespace F1Game.UI
{
    // A single UI mesh, including the start marker. Keep the original circuit aspect ratio.
    public sealed class CircuitTrace : MaskableGraphic
    {
        Vector2[] points;
        Vector2 centre;
        float extent;

        public void SetLoop(Vector2[] loop)
        {
            points = loop;
            SetVerticesDirty();
            if (loop == null || loop.Length < 3) return;
            Vector2 low = loop[0], high = low;
            foreach (Vector2 p in loop)
            {
                low = Vector2.Min(low, p);
                high = Vector2.Max(high, p);
            }
            centre = (low + high) * .5f;
            extent = Mathf.Max(.01f, high.x - low.x, high.y - low.y);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (points == null || points.Length < 3) return;
            Rect r = rectTransform.rect;
            float scale = .86f * Mathf.Min(r.width, r.height) / extent;
            Vector2 start = r.center + (points[0] - centre) * scale;
            Vector2 a = start;
            // Limit extremely dense splines to keep the canvas vertex budget bounded.
            int stride = Mathf.Max(1, Mathf.CeilToInt(points.Length / 512f));
            for (int i = stride; i < points.Length + stride; i += stride)
            {
                Vector2 b = i >= points.Length ? start : r.center + (points[i] - centre) * scale;
                Vector2 dir = (b - a).normalized;
                Vector2 n = new Vector2(-dir.y, dir.x) * 1.45f;
                Quad(mesh, a - dir, b + dir, n, new Color32(99, 223, 234, 255));
                a = b;
            }
            Quad(mesh, start - Vector2.right * 4, start + Vector2.right * 4,
                Vector2.up * 4, new Color32(255, 84, 59, 255));
        }

        static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 normal, Color32 tint)
        {
            int first = mesh.currentVertCount;
            mesh.AddVert(a - normal, tint, Vector2.zero);
            mesh.AddVert(a + normal, tint, Vector2.zero);
            mesh.AddVert(b + normal, tint, Vector2.zero);
            mesh.AddVert(b - normal, tint, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
