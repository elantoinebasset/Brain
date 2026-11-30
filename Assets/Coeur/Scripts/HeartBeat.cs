using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace BrainVR.Coeur
{
    /// <summary>
    /// Battement du cœur : le modèle se contracte en « lub-dub », les lumières pulsent,
    /// le son du battement (BrainAudio) et une vibration des manettes suivent le même rythme.
    /// Le rythme dépend de la quantité de THC active (CannabisState d'Antoine) :
    /// ~70 bpm au repos, ~110 bpm avec un joint, jusqu'à ~150 bpm avec plusieurs joints.
    /// HeartScenario peut encore l'accélérer (tachycardie) et le rendre irrégulier (arythmie).
    /// </summary>
    public class HeartBeat : MonoBehaviour
    {
        [Header("Références")]
        [Tooltip("Objet qui se contracte (le modèle du cœur)")]
        public Transform heart;
        public Renderer heartRenderer;
        [Tooltip("Paroi intérieure du cœur (même teinte que l'extérieur)")]
        public Renderer innerRenderer;
        public CannabisState state;
        [Tooltip("Lumières qui pulsent avec le cœur")]
        public Light[] lights = new Light[0];

        [Header("Rythme (battements par minute)")]
        public float restBpm = 70f;
        [Tooltip("Accélération avec le premier joint (+20 à 100 % selon les études)")]
        public float firstJointBpm = 40f;
        [Tooltip("Rythme maximum avec plusieurs joints, sans la séquence 490 mg")]
        public float maxBpm = 150f;
        [Tooltip("Accélération supplémentaire imposée par le scénario (tachycardie)")]
        public float extraBpm;
        [Tooltip("Rythme minimum imposé par le scénario (tachycardie de la séquence 490 mg) : 0 = aucun")]
        public float floorBpm;
        [Range(0f, 1f), Tooltip("Arythmie : 0 = régulier, 1 = très irrégulier (battements sautés ou en avance)")]
        public float irregularity;
        [Tooltip("Vitesse à laquelle le rythme rejoint sa cible")]
        public float bpmResponse = 0.6f;

        [Header("Animation")]
        [Tooltip("Contraction du cœur à chaque battement (proportion de sa taille)")]
        public float pulseScale = 0.05f;
        public float lightPulse = 0.7f;
        [Tooltip("Teinte du cœur (le scénario l'assombrit quand l'oxygène manque)")]
        public Color tint = Color.white;

        [Header("Intérieur du cœur et sang")]
        [Tooltip("Autres objets qui se contractent avec le cœur (ex. parois de la cavité intérieure)")]
        public Transform[] alsoPulse = new Transform[0];
        public float alsoPulseScale = 0.04f;
        [Tooltip("Flux sanguins : ils ralentissent puis s'arrêtent si le cœur s'arrête")]
        public ParticleSystem[] bloodFlows = new ParticleSystem[0];

        [Header("Son et vibration")]
        public bool playSound = true;
        [Range(0f, 2f)] public float soundVolume = 1f;
        public bool haptics = true;
        [Range(0f, 1f)] public float hapticAmplitude = 0.3f;

        public float CurrentBpm { get; private set; }
        public int BeatCount { get; private set; }
        /// <summary>Contraction en cours (0 = relâché, ~1 = pic du battement). Lu par le moniteur et l'intérieur.</summary>
        public float Pulse { get; private set; }
        /// <summary>Le cœur est en fibrillation (battements chaotiques et faibles).</summary>
        public bool Fibrillating { get; private set; }
        /// <summary>Le cœur s'est arrêté.</summary>
        public bool Stopped { get; private set; }
        /// <summary>Appelé à chaque battement (moniteur : bip et tracé).</summary>
        public event Action Beaten;

        Vector3 baseScale;
        Vector3[] alsoBase;
        float[] lightBase;
        float timer, nextInterval, lastBeat = -10f, dubOffset = 0.28f;
        MaterialPropertyBlock mpb;
        Color baseColor = Color.white, innerBaseColor = Color.white, currentTint = Color.white;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        readonly List<InputDevice> devices = new List<InputDevice>();

        void Start()
        {
            if (state == null) state = CannabisState.Instance ?? FindFirstObjectByType<CannabisState>();
            if (heart == null) heart = transform;
            baseScale = heart.localScale;
            alsoBase = new Vector3[alsoPulse.Length];
            for (int i = 0; i < alsoPulse.Length; i++) alsoBase[i] = alsoPulse[i] ? alsoPulse[i].localScale : Vector3.one;
            lightBase = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) lightBase[i] = lights[i] ? lights[i].intensity : 0f;
            if (heartRenderer && heartRenderer.sharedMaterial && heartRenderer.sharedMaterial.HasProperty(BaseColorId))
                baseColor = heartRenderer.sharedMaterial.GetColor(BaseColorId);
            if (innerRenderer && innerRenderer.sharedMaterial && innerRenderer.sharedMaterial.HasProperty(BaseColorId))
                innerBaseColor = innerRenderer.sharedMaterial.GetColor(BaseColorId);
            mpb = new MaterialPropertyBlock();
            CurrentBpm = restBpm;
            nextInterval = 60f / CurrentBpm;
        }

        /// <summary>Rythme visé, sans l'arythmie.</summary>
        public float TargetBpm
        {
            get
            {
                float bpm = restBpm;
                if (state != null)
                {
                    float step = Mathf.Max(1f, state.doseStepMg);
                    float active = state.ActiveMg;
                    bpm += firstJointBpm * Mathf.Clamp01(active / step);
                    float rest = Mathf.Max(0f, maxBpm - restBpm - firstJointBpm);
                    bpm += rest * Mathf.Clamp01((active - step) / Mathf.Max(1f, state.maxDoseMg - step));
                }
                return Mathf.Max(bpm + extraBpm, floorBpm);
            }
        }

        /// <summary>
        /// Fibrillation : le cœur tremble au lieu de battre (contractions rapides, faibles et chaotiques).
        /// </summary>
        public void StartFibrillation()
        {
            if (Stopped) return;
            Fibrillating = true;
        }

        /// <summary>Arrêt cardiaque : plus aucun battement, le sang s'arrête, les lumières baissent.</summary>
        public void StopHeart()
        {
            Fibrillating = false;
            Stopped = true;
            CurrentBpm = 0f;
        }

        void Update()
        {
            float pulse;
            if (Stopped)
            {
                pulse = 0f;
                for (int i = 0; i < lights.Length; i++)
                    if (lights[i]) lights[i].intensity = Mathf.Lerp(lights[i].intensity, lightBase[i] * 0.25f, 1f - Mathf.Exp(-1.2f * Time.deltaTime));
                SetBloodSpeed(0f);
            }
            else if (Fibrillating)
            {
                // Tremblement chaotique : petites contractions très rapides et désordonnées
                CurrentBpm = Mathf.Lerp(CurrentBpm, UnityEngine.Random.Range(250f, 350f), 0.2f);
                timer += Time.deltaTime;
                if (timer >= nextInterval)
                {
                    timer = 0f;
                    nextInterval = UnityEngine.Random.Range(0.1f, 0.3f);
                    lastBeat = Time.time;
                    BeatCount++;
                    Beaten?.Invoke();
                    if (haptics && UnityEngine.Random.value < 0.5f) HapticPulse(hapticAmplitude * 0.4f, 0.03f);
                }
                pulse = 0.25f * Bump(Time.time - lastBeat, 0.03f) + 0.05f * Mathf.Sin(Time.time * 37f);
                SetBloodSpeed(0.25f);
                ApplyLights(pulse);
            }
            else
            {
                CurrentBpm = Mathf.Lerp(CurrentBpm, TargetBpm, 1f - Mathf.Exp(-bpmResponse * Time.deltaTime));
                timer += Time.deltaTime;
                if (timer >= nextInterval)
                {
                    timer -= nextInterval;
                    Beat();
                    float interval = 60f / Mathf.Max(30f, CurrentBpm);
                    // Arythmie : de temps en temps un battement en avance ou un battement « sauté »
                    if (irregularity > 0f && UnityEngine.Random.value < irregularity * 0.4f)
                        interval *= UnityEngine.Random.value < 0.5f ? UnityEngine.Random.Range(0.45f, 0.65f) : UnityEngine.Random.Range(1.4f, 1.8f);
                    nextInterval = interval;
                    dubOffset = Mathf.Min(0.28f, interval * 0.35f);
                }
                float t = Time.time - lastBeat;
                pulse = Bump(t, 0.06f) + 0.6f * Bump(t, 0.06f + dubOffset);
                SetBloodSpeed(0.6f + 0.9f * pulse * Mathf.Lerp(1f, 1.6f, Mathf.InverseLerp(restBpm, maxBpm, CurrentBpm)));
                ApplyLights(pulse);
            }

            Pulse = pulse;
            heart.localScale = baseScale * (1f + pulseScale * pulse);
            for (int i = 0; i < alsoPulse.Length; i++)
                if (alsoPulse[i]) alsoPulse[i].localScale = alsoBase[i] * (1f + alsoPulseScale * pulse);

            if (heartRenderer)
            {
                currentTint = Color.Lerp(currentTint, tint, 1f - Mathf.Exp(-1.5f * Time.deltaTime));
                heartRenderer.GetPropertyBlock(mpb);
                mpb.SetColor(BaseColorId, baseColor * currentTint);
                heartRenderer.SetPropertyBlock(mpb);
                if (innerRenderer)
                {
                    innerRenderer.GetPropertyBlock(mpb);
                    mpb.SetColor(BaseColorId, innerBaseColor * currentTint);
                    innerRenderer.SetPropertyBlock(mpb);
                }
            }
        }

        static float Bump(float t, float center) { float x = (t - center) / 0.06f; return Mathf.Exp(-x * x); }

        void ApplyLights(float pulse)
        {
            for (int i = 0; i < lights.Length; i++)
                if (lights[i]) lights[i].intensity = lightBase[i] * (1f + lightPulse * pulse);
        }

        void SetBloodSpeed(float speed)
        {
            foreach (var ps in bloodFlows)
            {
                if (ps == null) continue;
                var main = ps.main;
                main.simulationSpeed = Mathf.Lerp(main.simulationSpeed, speed, 1f - Mathf.Exp(-3f * Time.deltaTime));
                var em = ps.emission;
                em.enabled = speed > 0.01f || main.simulationSpeed > 0.05f;
            }
        }

        void Beat()
        {
            lastBeat = Time.time;
            BeatCount++;
            Beaten?.Invoke();
            if (playSound) BrainAudio.PlayAt(BrainSfx.Heartbeat, heart.position, soundVolume);
            if (haptics) StartCoroutine(Haptics());
        }

        IEnumerator Haptics()
        {
            // Plus fort quand le cœur s'emballe
            float k = Mathf.InverseLerp(restBpm, maxBpm + 30f, CurrentBpm);
            float amp = hapticAmplitude * Mathf.Lerp(0.6f, 1.3f, k);
            HapticPulse(Mathf.Clamp01(amp), 0.07f);
            yield return new WaitForSeconds(dubOffset);
            if (!Stopped) HapticPulse(Mathf.Clamp01(amp * 0.6f), 0.05f);
        }

        void HapticPulse(float amplitude, float duration)
        {
            devices.Clear();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.HeldInHand, devices);
            foreach (var d in devices)
                if (d.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                    d.SendHapticImpulse(0u, amplitude, duration);
        }
    }
}
