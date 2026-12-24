using UnityEngine;
using UnityEngine.UI;

namespace WrongWay
{
    public sealed class LobbyIcon : MaskableGraphic
    {
        internal bool gear;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!gear)
            {
                Stroke(mesh, new Vector2(-24, 0), new Vector2(26, 2), 3);
                Stroke(mesh, new Vector2(-24, -2), new Vector2(-5, 17), 3);
                Stroke(mesh, new Vector2(-24, 2), new Vector2(-5, -16), 3);
                return;
            }
            const int steps = 64;
            for (int i = 0; i <= steps; i++)
            {
                float angle = 2 * Mathf.PI * i / steps;
                var radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float radius = (i % 8) switch { 0 or 1 or 7 => 25f, 2 or 6 => 20f, _ => 18f };
                mesh.AddVert(radial * 8, color, Vector2.zero);
                mesh.AddVert(radial * radius, color, Vector2.zero);
                if (i > 0) Join(mesh);
            }
        }

        void Stroke(VertexHelper mesh, Vector2 start, Vector2 end, float width)
        {
            var normal = Vector2.Perpendicular(end - start).normalized * width;
            mesh.AddVert(start + normal, color, Vector2.zero);
            mesh.AddVert(start - normal, color, Vector2.zero);
            mesh.AddVert(end + normal, color, Vector2.zero);
            mesh.AddVert(end - normal, color, Vector2.zero);
            Join(mesh);
        }

        static void Join(VertexHelper mesh)
        {
            int n = mesh.currentVertCount - 4;
            mesh.AddTriangle(n, n + 1, n + 2);
            mesh.AddTriangle(n + 2, n + 1, n + 3);
        }
    }
}
