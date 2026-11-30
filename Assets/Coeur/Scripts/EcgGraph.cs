using UnityEngine;
using UnityEngine.UI;

namespace BrainVR.Coeur
{
    /// <summary>
    /// Tracé d'ECG pour l'UI : une ligne qui s'écrit de gauche à droite comme sur un moniteur d'hôpital,
    /// avec un petit trou devant le point d'écriture. Les valeurs (-1 → 1) sont poussées par HeartMonitor.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class EcgGraph : MaskableGraphic
    {
        [Min(16)] public int samples = 240;
        [Min(0)] public int gap = 10;
        public float thickness = 5f;
        [Range(0.1f, 1f)] public float amplitude = 0.42f;

        float[] values;
        int head;

        protected override void Awake()
        {
            base.Awake();
            values = new float[samples];
            raycastTarget = false;
        }

        /// <summary>Écrit la valeur suivante (-1 → 1).</summary>
        public void Push(float v)
        {
            if (values == null || values.Length != samples) values = new float[samples];
            values[head] = v;
            head = (head + 1) % samples;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (values == null || values.Length < 2) return;
            var r = rectTransform.rect;
            float dx = r.width / (samples - 1);
            for (int i = 0; i < samples - 1; i++)
            {
                // Pas de segment dans le trou juste devant le point d'écriture
                int ahead = (i - head + samples) % samples;
                if (ahead < gap || (i + 1) == head) continue;
                var a = new Vector2(r.xMin + i * dx, r.center.y + values[i] * r.height * amplitude);
                var b = new Vector2(r.xMin + (i + 1) * dx, r.center.y + values[i + 1] * r.height * amplitude);
                AddSegment(vh, a, b);
            }
        }

        void AddSegment(VertexHelper vh, Vector2 a, Vector2 b)
        {
            var d = b - a;
            if (d.sqrMagnitude < 1e-6f) d = Vector2.right;
            var n = new Vector2(-d.y, d.x).normalized * (thickness * 0.5f);
            int i = vh.currentVertCount;
            var v = UIVertex.simpleVert;
            v.color = color;
            v.position = a - n; vh.AddVert(v);
            v.position = a + n; vh.AddVert(v);
            v.position = b + n; vh.AddVert(v);
            v.position = b - n; vh.AddVert(v);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
