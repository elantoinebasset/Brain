using System.Collections.Generic;
using UnityEngine;

namespace BrainVR.Coeur
{
    /// <summary>
    /// Ce qu'on voit quand on entre dans le cœur (et qui marche aussi de l'extérieur) :
    /// - à chaque battement, la lumière intérieure flambe en rouge et un jet de sang traverse le cœur ;
    /// - des récepteurs cannabinoïdes (CB1, verts) sont posés sur la paroi du cœur :
    ///   ils deviennent violets quand une molécule de THC s'y fixe.
    /// Les parois qui se contractent viennent de HeartBeat (le cœur entier bat).
    /// </summary>
    public class HeartInterior : MonoBehaviour
    {
        public HeartBeat beat;

        [Header("Lumière intérieure (flash rouge à chaque battement)")]
        public Light[] insideLights = new Light[0];
        public float baseIntensity = 3f;
        public float flashIntensity = 30f;
        [Tooltip("Vitesse à laquelle le flash s'éteint")]
        public float flashDecay = 5f;

        [Header("Jet de sang à chaque battement")]
        public ParticleSystem bloodBurst;
        public int burstCount = 45;

        [Header("Récepteurs cannabinoïdes (CB1)")]
        public Renderer[] receptors = new Renderer[0];
        public Color receptorFree = new Color(0.46f, 0.81f, 0.07f);   // #76CE12
        public Color receptorBound = new Color(0.35f, 0.24f, 0.56f);  // #593C8F

        float flash;
        readonly HashSet<Renderer> bound = new HashSet<Renderer>();
        MaterialPropertyBlock mpb;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        void Start()
        {
            if (beat == null) beat = FindFirstObjectByType<HeartBeat>();
            if (beat != null) beat.Beaten += OnBeat;
            mpb = new MaterialPropertyBlock();
            foreach (var r in receptors) SetReceptor(r, receptorFree);
        }

        void OnDestroy()
        {
            if (beat != null) beat.Beaten -= OnBeat;
        }

        void OnBeat()
        {
            bool fib = beat != null && beat.Fibrillating;
            flash = fib ? 0.25f : 1f;
            if (bloodBurst) bloodBurst.Emit(fib ? burstCount / 6 : burstCount);
        }

        void Update()
        {
            flash = Mathf.Max(0f, flash - flashDecay * Time.deltaTime);
            bool stopped = beat != null && beat.Stopped;
            foreach (var l in insideLights)
            {
                if (l == null) continue;
                float target = stopped ? baseIntensity * 0.3f : baseIntensity + flashIntensity * flash * flash;
                l.intensity = stopped ? Mathf.Lerp(l.intensity, target, 1f - Mathf.Exp(-1.2f * Time.deltaTime)) : target;
            }
        }

        /// <summary>Un récepteur libre au hasard (null s'ils sont tous pris).</summary>
        public Renderer PickFreeReceptor()
        {
            var free = new List<Renderer>();
            foreach (var r in receptors) if (r && !bound.Contains(r)) free.Add(r);
            return free.Count > 0 ? free[Random.Range(0, free.Count)] : null;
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
