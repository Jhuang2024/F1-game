using UnityEngine;
using UnityEngine.UI;

namespace F1Game.UI
{
    // Shared by the TMP and classic frontends. Keep the car in frame at 16:10
    // and on ultra-wide screens without stretching it or tinting the controls.
    public sealed class StudioBackdrop : RawImage
    {
        public static void Mount(RectTransform screen)
        {
            var art = Resources.Load<Texture2D>("Presentation/GridStudio");
            if (!art) return;
            var go = new GameObject("Apex studio", typeof(RectTransform));
            go.transform.SetParent(screen, false);
            var image = go.AddComponent<StudioBackdrop>();
            image.texture = art;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.anchorMin = new Vector2(.292f, .09f);
            rect.anchorMax = new Vector2(1, .96f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        static readonly float[] X = { 0, .115f, .946f, 1 };
        static readonly float[] Y = { 0, .215f, .692f, .86f };

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            if (!texture) return;
            Rect r = rectTransform.rect;
            float w = Mathf.Min(r.width, r.height * texture.width / texture.height);
            float h = w * texture.height / texture.width;
            for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
            {
                var uv = new Vector2(X[x], Y[y]);
                var point = r.center + new Vector2((uv.x - .5f) * w, (uv.y - .47f) * h);
                Color tint = color;
                if (x == 0 || x == 3 || y == 0 || y == 3) tint.a = 0;
                helper.AddVert(point, tint, uv);
                if (x == 0 || y == 0) continue;
                int i = y * 4 + x;
                helper.AddTriangle(i - 5, i - 1, i);
                helper.AddTriangle(i - 5, i, i - 4);
            }
        }
    }
}
