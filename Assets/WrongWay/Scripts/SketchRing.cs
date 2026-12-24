using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WrongWay
{
    // A red pencil stroke with a small overlap and varying pressure.
    public sealed class SketchRing : MaskableGraphic
    {
        Button selected;
        TMP_Text currentLabel;

        internal void Highlight(Button button, TMP_Text label)
        {
            if (selected == button) return;
            if (currentLabel)
            {
                currentLabel.color = SketchMenu.Ink;
                currentLabel.rectTransform.localScale = Vector3.one;
            }
            selected = button;
            currentLabel = label;
            label.color = new Color32(181, 35, 18, 255);
            label.rectTransform.localScale = Vector3.one * 1.1f;
            rectTransform.anchoredPosition = button.GetComponent<RectTransform>().anchoredPosition;
            float width = label.GetPreferredValues(label.text).x * 1.1f + 48;
            rectTransform.sizeDelta = new Vector2(Mathf.Min(width, 296), 62);
        }

        void LateUpdate()
        {
            // Clicking the paper clears Unity's focus. Keep keyboard navigation on the marked row.
            if (selected && EventSystem.current && !EventSystem.current.currentSelectedGameObject)
                selected.Select();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Vector2 radius = rectTransform.rect.size * .5f;
            for (int i = 0; i <= 108; i++)
            {
                float t = i * Mathf.PI / 50 + .45f;
                float x = Mathf.Cos(t);
                float y = Mathf.Sin(t);
                float wobble = .9f * Mathf.Sin(5*t) + .5f * Mathf.Sin(11*t);
                var point = new Vector2(radius.x*x + wobble, radius.y*y + wobble - 4*x);
                if (i > 100) point.y += (i - 100) * .55f;
                var normal = new Vector2(x / radius.x, y / radius.y).normalized;
                float width = 2.4f + .42f * Mathf.Sin(3*t) + .18f * Mathf.Cos(17*t);
                mesh.AddVert(point - normal * width, color, Vector2.zero);
                mesh.AddVert(point + normal * width, color, Vector2.zero);
                if (i == 0) continue;
                int n = i * 2;
                mesh.AddTriangle(n-2, n-1, n);
                mesh.AddTriangle(n, n-1, n+1);
            }
        }
    }
}
