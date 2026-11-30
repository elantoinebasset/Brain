using System.Collections.Generic;
using UnityEngine;

namespace BrainVR.Coeur
{
    /// <summary>
    /// Intérieur du cœur (une cavité) : les valves s'ouvrent et se ferment à chaque battement,
    /// le signal électrique (jaune) parcourt la paroi, et les récepteurs cannabinoïdes (verts)
    /// deviennent violets quand une molécule de THC s'y fixe.
    /// </summary>
    public class HeartInterior : MonoBehaviour
    {
        public HeartBeat beat;

        [Header("Valves")]
        [Tooltip("Feuillets des valves : ils pivotent sur leur axe X local")]
        public Transform[] valveLeaflets = new Transform[0];
        public float openAngle = 65f;

        [Header("Signal électrique")]
        public LineRenderer[] conduction = new LineRenderer[0];
        public Color signalColor = new Color(0.89f, 0.94f, 0.18f);   // #E2EF2E
        [Tooltip("Durée du trajet du signal le long de la paroi (s)")]
        public float signalTravel = 0.3f;

        [Header("Récepteurs cannabinoïdes (CB1)")]
        public Renderer[] receptors = new Renderer[0];
        public Color receptorFree = new Color(0.46f, 0.81f, 0.07f);   // #76CE12
        public Color receptorBound = new Color(0.35f, 0.24f, 0.56f);  // #593C8F

        Quaternion[] leafletBase;
        float signalStart = -10f;
        float open;
        readonly HashSet<Renderer> bound = new HashSet<Renderer>();
        MaterialPropertyBlock mpb;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        void Start()
        {
            if (beat == null) beat = FindFirstObjectByType<HeartBeat>();
            if (beat != null) beat.Beaten += OnBeat;
            leafletBase = new Quaternion[valveLeaflets.Length];
            for (int i = 0; i < valveLeaflets.Length; i++) leafletBase[i] = valveLeaflets[i] ? valveLeaflets[i].localRotation : Quaternion.identity;
            mpb = new MaterialPropertyBlock();
            foreach (var r in receptors) SetReceptor(r, receptorFree);
        }

        void OnDestroy()
        {
            if (beat != null) beat.Beaten -= OnBeat;
        }

        void OnBeat() => signalStart = Time.time;

        void Update()
        {
            // Valves : ouvertes pendant la contraction, fermées sinon (immobiles si le cœur s'arrête)
            float target = beat != null && !beat.Stopped ? Mathf.Clamp01(beat.Pulse * 1.4f) : 0f;
            open = Mathf.Lerp(open, target, 1f - Mathf.Exp(-14f * Time.deltaTime));
            for (int i = 0; i < valveLeaflets.Length; i++)
                if (valveLeaflets[i]) valveLeaflets[i].localRotation = leafletBase[i] * Quaternion.Euler(openAngle * open, 0f, 0f);

            // Signal électrique : un point lumineux qui court le long de chaque ligne
            float u = (Time.time - signalStart) / Mathf.Max(0.05f, signalTravel);
            bool chaotic = beat != null && beat.Fibrillating;
            bool off = beat != null && beat.Stopped;
            for (int i = 0; i < conduction.Length; i++)
            {
                var lr = conduction[i];
                if (lr == null) continue;
                float p = chaotic ? Mathf.Repeat(Time.time * Random.Range(2f, 6f) + i * 0.37f, 1f) : u - i * 0.05f;
                lr.colorGradient = SignalGradient(off ? -1f : p, off ? 0.05f : 0.18f);
            }
        }

        Gradient SignalGradient(float p, float baseAlpha)
        {
            var g = new Gradient();
            var c = signalColor;
            if (p < 0f || p > 1.15f)
            {
                g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                          new[] { new GradientAlphaKey(baseAlpha, 0f), new GradientAlphaKey(baseAlpha, 1f) });
                return g;
            }
            float a = Mathf.Clamp01(p - 0.08f), b = Mathf.Clamp01(p), e = Mathf.Clamp01(p + 0.08f);
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(Color.white, b), new GradientColorKey(c, 1f) },
                      new[] { new GradientAlphaKey(baseAlpha, 0f), new GradientAlphaKey(baseAlpha, a),
                              new GradientAlphaKey(1f, b), new GradientAlphaKey(baseAlpha, Mathf.Max(e, b + 0.001f)),
                              new GradientAlphaKey(baseAlpha, 1f) });
            return g;
        }

        /// <summary>Un récepteur libre au hasard (sinon n'importe lequel), pour une molécule de THC.</summary>
        public Renderer PickReceptor()
        {
            if (receptors.Length == 0) return null;
            var free = new List<Renderer>();
            foreach (var r in receptors) if (r && !bound.Contains(r)) free.Add(r);
            var list = free.Count > 0 ? free : new List<Renderer>(receptors);
            return list[Random.Range(0, list.Count)];
        }

        /// <summary>Le THC s'est fixé sur ce récepteur : il devient violet.</summary>
        public void Bind(Renderer receptor)
        {
            if (receptor == null) return;
            bound.Add(receptor);
            SetReceptor(receptor, receptorBound);
        }

        void SetReceptor(Renderer r, Color c)
        {
            if (r == null) return;
            r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, c);
            mpb.SetColor(EmissionId, c * 1.2f);
            r.SetPropertyBlock(mpb);
        }
    }
}
