using UnityEngine;

namespace BrainVR.Coeur
{
    /// <summary>
    /// Ce qu'on voit quand on entre dans le cœur (et qui marche aussi de l'extérieur) :
    /// à chaque battement, la lumière intérieure flambe en rouge et un jet de sang traverse le cœur.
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

        float flash;

        void Start()
        {
            if (beat == null) beat = FindFirstObjectByType<HeartBeat>();
            if (beat != null) beat.Beaten += OnBeat;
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
    }
}
