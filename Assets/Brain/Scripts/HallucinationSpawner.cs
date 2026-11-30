using System.Collections.Generic;
using UnityEngine;

namespace BrainVR
{

    public class HallucinationSpawner : MonoBehaviour
    {
        public CannabisState state;

        [Header("Modèles 3D (à remplir)")]
        [Tooltip("Glisse ici tes modèles / prefabs d'hallucination")]
        public List<GameObject> models = new List<GameObject>();
        [Tooltip("Échelle appliquée aux modèles")]
        public float scale = 1f;
        [Tooltip("Correction de rotation (degrés) si le modèle n'est pas dans le bon sens. Ex. Y = 180 s'il tourne le dos, X = -90 s'il est couché")]
        public Vector3 rotationOffset = Vector3.zero;

        [Header("Déclenchement")]
        [Tooltip("Nombre de prises (joints) à partir duquel les hallucinations commencent")]
        public int startAtJoints = 5;
        [Tooltip("Temps entre deux apparitions au début (s, min-max)")]
        public Vector2 intervalAtStart = new Vector2(14f, 22f);
        [Tooltip("Temps entre deux apparitions à la dose max (s, min-max)")]
        public Vector2 intervalAtMax = new Vector2(6f, 11f);

        [Header("Apparition")]
        [Tooltip("Temps pendant lequel elle reste visible (s, min-max)")]
        public Vector2 visibleDuration = new Vector2(2f, 3.5f);
        [Tooltip("Durée du fondu d'apparition / disparition (s)")]
        public float appearTime = 0.6f;
        [Tooltip("Distance au joueur (m, min-max)")]
        public Vector2 distanceRange = new Vector2(3f, 6f);
        [Tooltip("Marge par rapport aux bords du champ de vision (0.15 = 15 % de chaque côté), pour que le modèle reste entièrement visible")]
        [Range(0f, 0.45f)] public float viewportMargin = 0.15f;
        [Tooltip("Zone centrale du regard à éviter (0 = peut apparaître n'importe où, 0.2 = jamais pile au centre)")]
        [Range(0f, 0.4f)] public float avoidCenter = 0f;

        [Header("Brouillard à l'apparition / disparition")]
        public bool fogOnAppear = true;
        public bool fogOnVanish = true;
        [Tooltip("Laisser vide = matériau « Brouillard_Hallucination » (Resources) avec une texture de fumée générée")]
        public Material fogMaterial;
        [Tooltip("Couleur et opacité du brouillard")]
        public Color fogColor = new Color(0.85f, 0.72f, 1f, 0.4f);
        [Tooltip("Nombre de nappes de brouillard")]
        public int fogParticles = 22;
        [Tooltip("Durée de vie du brouillard (s, min-max)")]
        public Vector2 fogLifetime = new Vector2(1.4f, 2.2f);
        [Tooltip("Taille du brouillard par rapport à la taille du modèle")]
        public float fogSize = 1f;

        static Texture2D fogTexture;
        static Material fogDefaultMaterial;

        GameObject current;
        Vector3 currentScale;
        float timer = 3f, age, life;
        bool stopped;

        void Start()
        {
            if (state == null) state = CannabisState.Instance ?? FindFirstObjectByType<CannabisState>();
        }

        /// <summary>Arrête les hallucinations (ex. fin de simulation).</summary>
        public void Stop()
        {
            stopped = true;
            if (current) Destroy(current);
        }

        void Update()
        {
            if (stopped || state == null) return;
            if (current != null)
            {
                Animate();
                return;
            }
            float step = state.doseStepMg > 0f ? state.doseStepMg : 49f;
            float joints = state.DoseMg / step;
            if (joints < startAtJoints - 0.01f) return;

            timer -= Time.deltaTime;
            if (timer > 0f) return;
            Spawn();
            float maxJoints = state.maxDoseMg / step;
            float k = Mathf.InverseLerp(startAtJoints, maxJoints, joints);
            Vector2 range = Vector2.Lerp(intervalAtStart, intervalAtMax, k);
            timer = Random.Range(range.x, range.y);
        }

        [ContextMenu("Faire apparaître (test)")]
        public void Spawn()
        {
            var candidates = models.FindAll(m => m != null);
            if (candidates.Count == 0) return;
            var cam = Camera.main;
            if (cam == null) return;

            var prefab = candidates[Random.Range(0, candidates.Count)];
            Vector3 eye = cam.transform.position;
            // Point au hasard dans tout le champ de vision (pas forcément au centre du regard)
            float margin = Mathf.Clamp(viewportMargin, 0f, 0.45f);
            Vector2 vp = new Vector2(0.5f, 0.5f);
            for (int tries = 0; tries < 10; tries++)
            {
                vp = new Vector2(Random.Range(margin, 1f - margin), Random.Range(margin, 1f - margin));
                if ((vp - new Vector2(0.5f, 0.5f)).magnitude >= avoidCenter) break;
            }
            float dist = Random.Range(distanceRange.x, distanceRange.y);
            Vector3 pos = cam.ViewportToWorldPoint(new Vector3(vp.x, vp.y, dist));
            Vector3 toPlayer = Vector3.ProjectOnPlane(eye - pos, Vector3.up);
            var facing = toPlayer.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toPlayer.normalized) : Quaternion.identity;
            // Face au joueur + correction réglable + rotation propre du modèle (celle que tu lui donnes dans le prefab)
            var rot = facing * Quaternion.Euler(rotationOffset) * prefab.transform.localRotation;

            current = Instantiate(prefab, pos, rot, transform);
            current.name = "Hallucination";
            foreach (var c in current.GetComponentsInChildren<Collider>()) c.enabled = false; // ne gêne pas les interactions
            currentScale = prefab.transform.localScale * scale;
            // Taille réelle du modèle (à pleine échelle) pour adapter le brouillard
            current.transform.localScale = currentScale;
            var bounds = new Bounds(pos, Vector3.zero);
            bool any = false;
            foreach (var r in current.GetComponentsInChildren<Renderer>())
            {
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            fogRadius = Mathf.Clamp(any ? bounds.extents.magnitude : 0.6f, 0.25f, 3f);
            fogOffset = (any ? bounds.center : pos) - pos;
            if (fogOnAppear) SpawnFog(pos + fogOffset, fogRadius);
            current.transform.localScale = Vector3.zero;
            age = 0f;
            life = Random.Range(visibleDuration.x, visibleDuration.y);
            vanishing = false;
            BrainAudio.PlayAt(BrainSfx.HallucinationAppear, pos);
        }

        bool vanishing;
        float fogRadius = 0.6f;
        Vector3 fogOffset;

        // ---------------------------------------------------------------------
        // Brouillard : courte bouffée de fumée autour de l'hallucination qui apparaît

        void SpawnFog(Vector3 center, float radius)
        {
            var mat = FogMaterial();
            if (mat == null) return;
            float size = radius * fogSize;

            var go = new GameObject("Brouillard hallucination");
            go.transform.SetParent(transform, false);
            go.transform.position = center;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 0.4f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(fogLifetime.x, fogLifetime.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f * size, 0.45f * size);
            main.startSize = new ParticleSystem.MinMaxCurve(1.1f * size, 2f * size);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = fogColor;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(1, fogParticles);
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, (short)Mathf.CeilToInt(fogParticles * 0.6f)),
                new ParticleSystem.Burst(0.2f, (short)Mathf.FloorToInt(fogParticles * 0.4f)),
            });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius * 0.7f;

            // Apparition douce, puis dissipation
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.6f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.4f));

            var rol = ps.rotationOverLifetime;
            rol.enabled = true;
            rol.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.15f * size;
            noise.frequency = 0.6f;
            noise.scrollSpeed = 0.3f;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mat;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.alignment = ParticleSystemRenderSpace.View;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            pr.maxParticleSize = 2f;

            ps.Play();
        }

        Material FogMaterial()
        {
            if (fogMaterial != null) return fogMaterial;
            if (fogDefaultMaterial != null) return fogDefaultMaterial;
            var baseMat = Resources.Load<Material>("Brouillard_Hallucination");
            if (baseMat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null) return null;
                baseMat = new Material(shader);
                baseMat.SetFloat("_Surface", 1f);
                baseMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                baseMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                baseMat.SetFloat("_ZWrite", 0f);
                baseMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                baseMat.renderQueue = 3000;
            }
            fogDefaultMaterial = new Material(baseMat) { name = "Brouillard hallucination (instance)" };
            fogDefaultMaterial.SetTexture("_BaseMap", FogTexture());
            return fogDefaultMaterial;
        }

        /// <summary>Texture de fumée douce générée une fois (tache ronde + bruit).</summary>
        static Texture2D FogTexture()
        {
            if (fogTexture != null) return fogTexture;
            const int S = 128;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S * 2f - 1f, v = (y + 0.5f) / S * 2f - 1f;
                    float fall = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                    fall = fall * fall * (3f - 2f * fall);
                    float n = 0f, amp = 0.5f, f = 3f;
                    for (int o = 0; o < 4; o++)
                    {
                        n += Mathf.PerlinNoise(x / (float)S * f + 12.3f, y / (float)S * f + 4.7f) * amp;
                        amp *= 0.5f;
                        f *= 2f;
                    }
                    float a = Mathf.Clamp01(fall * Mathf.Lerp(0.3f, 1.3f, n));
                    px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            fogTexture = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                name = "Brouillard (généré)",
                wrapMode = TextureWrapMode.Clamp
            };
            fogTexture.SetPixels32(px);
            fogTexture.Apply(false, true);
            return fogTexture;
        }

        void Animate()
        {
            age += Time.deltaTime;
            float total = life + appearTime * 2f;
            float k;
            if (age < appearTime) k = age / appearTime;
            else if (age > total - appearTime)
            {
                k = Mathf.Clamp01((total - age) / appearTime);
                if (!vanishing)
                {
                    vanishing = true;
                    BrainAudio.PlayAt(BrainSfx.HallucinationVanish, current.transform.position);
                    if (fogOnVanish) SpawnFog(current.transform.position + fogOffset, fogRadius);
                }
            }
            else k = 1f;
            k = k * k * (3f - 2f * k);
            // Léger tremblement de taille et flottement, pour un côté irréel
            float wobble = 1f + 0.04f * Mathf.Sin(age * 9f);
            current.transform.localScale = currentScale * k * wobble;
            current.transform.position += Vector3.up * Mathf.Sin(age * 1.7f) * 0.002f;
            if (age >= total)
            {
                Destroy(current);
                current = null;
            }
        }
    }
}
