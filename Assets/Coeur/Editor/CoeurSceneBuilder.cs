using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.UI;
using B = BrainVR.Intro.EditorTools.IntroSceneBuilder;

namespace BrainVR.Coeur.EditorTools
{
    /// <summary>
    /// Tools > Coeur VR > Créer la scène Coeur : construit Assets/Coeur/Scenes/Coeur.unity.
    /// - Copie depuis la scène Cerveau (sans la modifier) les éléments communs d'Antoine :
    ///   état THC, panneau + séquence de textes, alerte, fondu, bloc « Consommer », jauge, post-process.
    ///   Les références entre ces objets sont reconnectées automatiquement sur les copies.
    /// - Ajoute le cœur géant (modèle de rbproduction160, CC BY-NC), son battement, le flux sanguin,
    ///   les lumières, le scénario THC du cœur et ses textes.
    /// - Ajoute la scène à la liste du build (le tableau « Cœur » du monde blanc devient cliquable).
    /// </summary>
    public static class CoeurSceneBuilder
    {
        const string Dir = "Assets/Coeur";
        const string ScenePath = Dir + "/Scenes/Coeur.unity";
        const string BrainScenePath = "Assets/Scenes/Cerveau.unity";
        const string ModelPath = Dir + "/Models/Heart.fbx";
        const string TexDir = Dir + "/Models/Textures";
        const string MatDir = Dir + "/Materials";
        const string DustMaterialPath = "Assets/Brain/Materials/Poussiere_neuronale.mat";

        /// <summary>Hauteur du cœur dans la scène (m) : assez grand pour entrer dedans.</summary>
        const float HeartHeight = 10f;
        /// <summary>Distance entre le joueur (au départ) et le centre du cœur (m).</summary>
        const float HeartDistance = 10f;
        /// <summary>Hauteur du centre du cœur : à hauteur des yeux, pour être au milieu quand on entre.</summary>
        const float HeartCenterY = 1.6f;
        static readonly Color Crimson = new Color(0.84f, 0.04f, 0.24f);      // #D60A3D
        static readonly Color Purple = new Color(0.35f, 0.24f, 0.56f);       // #593C8F
        static readonly Color Background = new Color(0.07f, 0.01f, 0.02f);

        /// <summary>Objets communs copiés depuis la scène Cerveau (noms d'Antoine).</summary>
        static readonly string[] SharedObjects =
        {
            "Etat THC", "Sequence de textes", "Panneau - Textes", "Alerte THC", "Fondu ecran",
            "Ambiance cinematique", "Lumiere joueur", "Consommation", "HUD - Consommation"
        };

        [MenuItem("Tools/Coeur VR/Créer la scène Coeur")]
        static void BuildFromMenu() => Build(true);

        public static void Build(bool confirm)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[Cœur] Quitte le mode Play avant de créer la scène Coeur.");
                return;
            }
            if (confirm && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (confirm && AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                !EditorUtility.DisplayDialog("Coeur VR", "La scène Coeur existe déjà. La recréer (elle sera remplacée) ?", "Recréer", "Annuler"))
                return;

            var xrPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(B.XrOriginPrefab);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (xrPrefab == null || model == null || AssetDatabase.LoadAssetAtPath<SceneAsset>(BrainScenePath) == null)
            {
                Debug.LogError("[Cœur] Introuvable : XR Origin, " + ModelPath + " ou " + BrainScenePath);
                return;
            }
            B.font = global::BrainVR.EditorTools.InterFontSetup.GetOrCreateDynamicInter();
            var heartMat = HeartMaterial();
            var moleculeMat = MoleculeMaterial();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // --- XR Origin (même rig que les autres scènes), post-process activé comme dans le cerveau ---
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(xrPrefab, scene);
            rig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            B.DisableJump(rig); // comme dans le cerveau : pas de saut (le bouton A sert aux textes)
            var cam = rig.GetComponentInChildren<Camera>(true);
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Background;
                var data = cam.GetComponent<UniversalAdditionalCameraData>();
                if (data) data.renderPostProcessing = true;
            }
            var hands = AssetDatabase.LoadAssetAtPath<GameObject>(B.HandsPermissionsPrefab);
            if (hands != null) PrefabUtility.InstantiatePrefab(hands, scene);
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule));
            SceneManager.MoveGameObjectToScene(es, scene);

            // --- Éléments communs d'Antoine (copiés depuis la scène Cerveau) ---
            var shared = CopyFromBrain(scene, rig.transform);

            // --- Ambiance : sombre et rouge, comme le cerveau ---
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.14f, 0.17f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.16f, 0.03f, 0.05f);
            RenderSettings.fogDensity = 0.035f;
            RenderSettings.reflectionIntensity = 0.15f; // sinon le sol reflète le ciel par défaut (gris clair)

            // Sol visible : grille rouge semi-transparente (on voit où marcher, sans impression de vide ou de chute),
            // le bas du cœur reste visible à travers. Le brouillard l'efface au loin.
            BuildFloor();

            // --- Le cœur géant : ~10 m, il flotte, son centre à hauteur des yeux ; on peut entrer dedans ---
            var heartRoot = new GameObject("Coeur");
            var heartModel = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
            heartModel.transform.SetParent(heartRoot.transform, false);
            var mr = heartModel.GetComponentInChildren<MeshRenderer>();
            mr.sharedMaterial = heartMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            var meshT = mr.transform;
            var col = meshT.gameObject.AddComponent<MeshCollider>();
            col.sharedMesh = meshT.GetComponent<MeshFilter>().sharedMesh;
            float h = mr.bounds.size.y;
            heartRoot.transform.localScale = Vector3.one * (HeartHeight / Mathf.Max(0.01f, h));
            var bnds = mr.bounds;
            heartRoot.transform.position += new Vector3(-bnds.center.x, HeartCenterY - bnds.center.y, HeartDistance - bnds.center.z);

            // Paroi intérieure : le même modèle, retourné, pour voir le cœur de l'intérieur
            var inner = new GameObject("Coeur (paroi interieure)", typeof(MeshFilter), typeof(MeshRenderer));
            inner.transform.SetParent(meshT, false);
            inner.GetComponent<MeshFilter>().sharedMesh = FlippedMesh(meshT.GetComponent<MeshFilter>().sharedMesh);
            var innerMr = inner.GetComponent<MeshRenderer>();
            innerMr.sharedMaterial = InnerMaterial(heartMat);
            innerMr.shadowCastingMode = ShadowCastingMode.Off;

            // Lumières qui pulsent avec le cœur (dehors)
            var center = mr.bounds.center;
            var lights = new List<Light>
            {
                AddLight("Lumiere coeur gauche", center + new Vector3(-7f, 2.5f, -5f), Crimson, 30f, 22f),
                AddLight("Lumiere coeur droite", center + new Vector3(7f, 1f, -5f), new Color(1f, 0.35f, 0.3f), 24f, 22f),
                AddLight("Lumiere arriere", center + new Vector3(0f, 5f, 7f), Purple, 30f, 22f),
            };

            var beat = heartRoot.AddComponent<HeartBeat>();
            beat.heart = meshT;
            beat.heartRenderer = mr;
            beat.innerRenderer = innerMr;
            beat.pulseScale = 0.06f;
            beat.lights = lights.ToArray();

            // --- Flux sanguin : globules rouges qui convergent vers le cœur ---
            var outsideBlood = CreateBloodFlow(center);

            // --- Dedans : flash rouge et jet de sang à chaque battement ---
            var interior = BuildInside(beat, col, meshT, center, out var innerBlood);
            beat.bloodFlows = new[] { outsideBlood, innerBlood };

            // --- Moniteur cardiaque (comme à l'hôpital) ---
            var monitor = BuildMonitor(cam, beat);

            // --- Crédits du modèle (licence CC BY-NC : attribution obligatoire) ---
            // Discret : petit, pâle, posé à plat au sol derrière le joueur au départ (hors du champ de vision),
            // lisible quand on se retourne.
            var credit = B.MakeCanvas("Credits - modele coeur", null, new Vector3(0f, 0.01f, -1.3f), 0f, new Vector2(1400f, 120f), cam);
            credit.rotation = Quaternion.Euler(90f, 180f, 0f);
            credit.localScale = Vector3.one * 0.0004f; // 56 cm de large
            var creditText = B.Label("Texte", credit, Vector2.zero, new Vector2(1400f, 120f),
                "Modèle 3D « heart » par rbproduction160 (Sketchfab) — licence CC BY-NC 4.0", 34);
            creditText.color = new Color(1f, 1f, 1f, 0.3f);

            // --- Sons d'Antoine (BrainAudio ne se crée tout seul que dans le cerveau) ---
            new GameObject("Sons (BrainAudio)").AddComponent<BrainAudio>();

            // --- Textes et scénario du cœur ---
            var state = shared.TryGetValue("Etat THC", out var sgo) ? sgo.GetComponent<CannabisState>() : null;
            var seq = shared.TryGetValue("Sequence de textes", out var qgo) ? qgo.GetComponent<TextSequence>() : null;
            if (seq != null)
            {
                seq.groups = CoeurTexts.Intro();
                seq.hideWhenFinished = true;
            }
            var scenario = new GameObject("Scenario THC (coeur)").AddComponent<HeartScenario>();
            scenario.state = state;
            scenario.sequence = seq;
            scenario.alert = shared.TryGetValue("Alerte THC", out var ago) ? ago.GetComponent<ThcAlert>() : null;
            scenario.fader = shared.TryGetValue("Fondu ecran", out var fgo) ? fgo.GetComponent<ScreenFader>() : null;
            scenario.beat = beat;
            scenario.heartCollider = col;
            scenario.moleculeMaterial = moleculeMat;
            scenario.groups = CoeurTexts.Dose49();
            scenario.maxDoseSteps = CoeurTexts.Dose490();
            beat.state = state;

            // --- Informations fixes comme dans le cerveau : une place devant le cœur, une place dedans ---
            BuildInfoPlacement(shared, monitor, col, center);

            // --- Sauvegarde + build ---
            B.EnsureFolder("Assets", "Coeur");
            B.EnsureFolder(Dir, "Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuild();
            Selection.activeGameObject = heartRoot;
            Debug.Log("[Cœur] Scène créée : " + ScenePath + ". Play : C = consommer (+49 mg), Espace = texte suivant.");
        }

        [MenuItem("Tools/Coeur VR/Ajouter Coeur au build")]
        public static void AddToBuild()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            int brain = scenes.FindIndex(s => s.path == BrainScenePath);
            scenes.Insert(brain >= 0 ? brain + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("[Cœur] Ordre du build : " + string.Join(" → ", scenes.Select(s => Path.GetFileNameWithoutExtension(s.path))));
        }

        // ---------------------------------------------------------------------
        /// <summary>
        /// Copie les objets communs de la scène Cerveau dans <paramref name="target"/> (la scène Cerveau n'est pas modifiée).
        /// Toute référence vers un objet de la scène Cerveau est redirigée vers sa copie, ou vidée s'il n'a pas été copié.
        /// </summary>
        static Dictionary<string, GameObject> CopyFromBrain(Scene target, Transform newRig)
        {
            var result = new Dictionary<string, GameObject>();
            var brain = EditorSceneManager.OpenScene(BrainScenePath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(target);
            try
            {
                var all = brain.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
                // Les panneaux et le bloc sont placés par rapport au joueur : on garde cette position relative
                var oldRig = brain.GetRootGameObjects().Select(r => r.GetComponentInChildren<Unity.XR.CoreUtils.XROrigin>(true)).FirstOrDefault(o => o != null);
                var map = new Dictionary<Object, Object>();
                var clones = new List<GameObject>();
                foreach (var name in SharedObjects)
                {
                    var orig = all.FirstOrDefault(t => t.name == name);
                    if (orig == null) { Debug.LogWarning($"[Cœur] « {name} » introuvable dans la scène Cerveau."); continue; }
                    var clone = Object.Instantiate(orig.gameObject);
                    clone.name = orig.name;
                    if (oldRig != null)
                        clone.transform.SetPositionAndRotation(
                            newRig.TransformPoint(oldRig.transform.InverseTransformPoint(orig.position)),
                            newRig.rotation * (Quaternion.Inverse(oldRig.transform.rotation) * orig.rotation));
                    else clone.transform.SetPositionAndRotation(orig.position, orig.rotation);
                    clone.transform.localScale = orig.lossyScale;
                    MapHierarchy(orig, clone.transform, map);
                    clones.Add(clone);
                    result[name] = clone;
                }
                int fixedRefs = 0, cleared = 0;
                foreach (var clone in clones)
                    foreach (var comp in clone.GetComponentsInChildren<Component>(true))
                    {
                        if (comp == null) continue;
                        var so = new SerializedObject(comp);
                        var it = so.GetIterator();
                        bool changed = false;
                        while (it.Next(true))
                        {
                            if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                            var v = it.objectReferenceValue;
                            if (map.TryGetValue(v, out var nv)) { it.objectReferenceValue = nv; changed = true; fixedRefs++; continue; }
                            var go = v as GameObject ?? (v as Component)?.gameObject;
                            if (go != null && go.scene == brain) { it.objectReferenceValue = null; changed = true; cleared++; }
                        }
                        if (changed) so.ApplyModifiedPropertiesWithoutUndo();
                    }
                Debug.Log($"[Cœur] {clones.Count} objets copiés depuis Cerveau, {fixedRefs} références reconnectées, {cleared} vidées.");
            }
            finally
            {
                EditorSceneManager.CloseScene(brain, true); // fermée sans sauvegarde
            }
            return result;
        }

        static void MapHierarchy(Transform orig, Transform clone, Dictionary<Object, Object> map)
        {
            map[orig.gameObject] = clone.gameObject;
            var oc = orig.GetComponents<Component>();
            var cc = clone.GetComponents<Component>();
            for (int i = 0; i < oc.Length && i < cc.Length; i++) if (oc[i] && cc[i]) map[oc[i]] = cc[i];
            for (int i = 0; i < orig.childCount && i < clone.childCount; i++) MapHierarchy(orig.GetChild(i), clone.GetChild(i), map);
        }

        // ---------------------------------------------------------------------
        static ParticleSystem CreateBloodFlow(Vector3 center)
        {
            var go = new GameObject("Flux sanguin");
            go.transform.position = center;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 3.6f;
            main.startSpeed = -3.6f; // vers le centre (le cœur)
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.02f, 0.06f), new Color(1f, 0.25f, 0.2f));
            main.maxParticles = 1500;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 160f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 14f;
            shape.radiusThickness = 0f; // émis depuis la surface de la sphère
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(DustMaterialPath);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static Light AddLight(string name, Vector3 pos, Color c, float intensity, float range)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.position = pos;
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        // ---------------------------------------------------------------------
        // Dedans : lumières qui flambent, jet de sang, récepteurs CB1 posés sur la paroi du vrai modèle
        static HeartInterior BuildInside(HeartBeat beat, MeshCollider col, Transform meshT, Vector3 center, out ParticleSystem blood)
        {
            var root = new GameObject("Interieur du coeur");
            root.transform.position = center;
            var interior = root.AddComponent<HeartInterior>();
            interior.beat = beat;
            interior.insideLights = new[]
            {
                AddLight("Lumiere interieure haut", center + Vector3.up * 1.8f, new Color(1f, 0.15f, 0.12f), 3f, 7f),
                AddLight("Lumiere interieure bas", center - Vector3.up * 1.6f, new Color(1f, 0.25f, 0.2f), 3f, 6f),
            };
            interior.baseIntensity = 3f;
            interior.flashIntensity = 22f;

            // Jet de sang : de la pointe du cœur vers le haut (vers l'aorte) à chaque battement
            var go = new GameObject("Jet de sang (interieur)");
            go.transform.SetParent(root.transform, false);
            go.transform.position = center - Vector3.up * 2.6f;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 1.6f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.18f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.02f, 0.05f), new Color(1f, 0.25f, 0.2f));
            main.maxParticles = 2500;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 0f; // uniquement des jets, à chaque battement
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.6f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(DustMaterialPath);
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            interior.bloodBurst = ps;
            blood = ps;

            return interior;
        }

        /// <summary>Distance entre les yeux du joueur (au départ) et le panneau de textes, dehors (m). Avant : ~2,1 m.</summary>
        const float PanelDistance = 1.45f;

        /// <summary>
        /// Panneaux fixes comme dans le cerveau (ils ne suivent pas le joueur) : dehors, devant le cœur, à leur place
        /// d'origine (même place que dans le cerveau par rapport au joueur) ; dedans, regroupés au centre du cœur.
        /// </summary>
        static void BuildInfoPlacement(Dictionary<string, GameObject> shared, Transform monitor, Collider heart, Vector3 center)
        {
            var placement = new GameObject("Informations (dehors / dedans)").AddComponent<HeartInfoPlacement>();
            placement.heart = heart;
            var eyeOut = new Vector3(0f, 1.5f, 0f);
            var eyeIn = new Vector3(center.x, 1.5f, center.z);
            var items = new List<HeartInfoPlacement.Placement>();

            void Add(Transform t, Vector3 outsidePos, Vector3 insideOffset, bool keepOutsideRotation)
            {
                if (t == null) return;
                // Comme dans le cerveau : pas de suivi du regard
                foreach (var hud in t.GetComponents<HeadUpPanel>()) hud.enabled = false;
                var insidePos = eyeIn + insideOffset;
                items.Add(new HeartInfoPlacement.Placement
                {
                    target = t,
                    outsidePosition = outsidePos,
                    outsideRotation = keepOutsideRotation ? t.rotation : Facing(outsidePos, eyeOut),
                    insidePosition = insidePos,
                    insideRotation = Facing(insidePos, eyeIn),
                });
                t.SetPositionAndRotation(outsidePos, items[items.Count - 1].outsideRotation);
            }

            Transform Get(string n) => shared.TryGetValue(n, out var go) ? go.transform : null;
            var panel = Get("Panneau - Textes");
            var gauge = Get("HUD - Consommation");
            var block = Get("Consommation");
            // Dehors : jauge et bloc à leur place d'origine (copiée du cerveau). Le panneau de textes est rapproché
            // (même direction, à PanelDistance des yeux) pour être lisible dès l'arrivée ; moniteur à droite du panneau
            var panelPos = panel ? eyeOut + (panel.position - eyeOut).normalized * PanelDistance : Vector3.zero;
            Add(panel, panelPos, new Vector3(0f, 0.25f, 1.6f), true);
            Add(gauge, gauge ? gauge.position : Vector3.zero, new Vector3(-1.05f, 0.55f, 1.3f), true);
            Add(block, block ? block.position : Vector3.zero, new Vector3(0.5f, -0.5f, 0.9f), true);
            Add(monitor, panel ? panelPos + new Vector3(0.78f, -0.15f, 0.05f) : new Vector3(1.2f, 1.3f, 2f), new Vector3(1.1f, -0.15f, 1.2f), false);
            placement.items = items.ToArray();
        }

        /// <summary>Rotation d'un panneau placé en <paramref name="pos"/> pour qu'il soit lisible depuis <paramref name="eye"/>.</summary>
        static Quaternion Facing(Vector3 pos, Vector3 eye)
        {
            var dir = pos - eye;
            dir.y = 0f;
            return dir.sqrMagnitude < 1e-4f ? Quaternion.identity : Quaternion.LookRotation(dir);
        }

        /// <summary>Copie du maillage du cœur, faces et normales retournées : on voit l'intérieur de la paroi.</summary>
        static Mesh FlippedMesh(Mesh src)
        {
            string path = MatDir + "/Coeur_interieur_mesh.asset";
            var m = Object.Instantiate(src);
            m.name = "Coeur (interieur)";
            var n = m.normals;
            for (int i = 0; i < n.Length; i++) n[i] = -n[i];
            m.normals = n;
            for (int s = 0; s < m.subMeshCount; s++)
            {
                var t = m.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3) { var tmp = t[i]; t[i] = t[i + 1]; t[i + 1] = tmp; }
                m.SetTriangles(t, s);
            }
            m.RecalculateTangents();
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ---------------------------------------------------------------------
        // Moniteur cardiaque (UI dans le monde, suit le regard avec le HeadUpPanel d'Antoine)
        static Transform BuildMonitor(Camera cam, HeartBeat beat)
        {
            const float W = 820f, H = 470f;
            var green = new Color(0.46f, 0.81f, 0.07f);
            var canvas = B.MakeCanvas("Moniteur cardiaque", null, new Vector3(0.5f, 1.1f, 1f), 0f, new Vector2(W, H), cam);
            canvas.localScale = Vector3.one * 0.0006f; // 49 cm x 28 cm (fixe dans le décor, lisible à 2 m)

            var bg = new GameObject("Ecran", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
            bg.rectTransform.SetParent(canvas, false);
            bg.rectTransform.sizeDelta = new Vector2(W, H);
            bg.color = new Color(0.01f, 0.02f, 0.02f, 0.92f);
            bg.raycastTarget = false;
            var border = bg.gameObject.AddComponent<UnityEngine.UI.Outline>();
            border.effectColor = new Color(0.5f, 0.55f, 0.55f, 0.8f);
            border.effectDistance = new Vector2(4f, -4f);

            var title = B.Label("Titre", canvas, new Vector2(-W / 2f + 190f, H / 2f - 40f), new Vector2(340f, 50f), "ECG · Fréquence cardiaque", 26);
            title.alignment = TextAlignmentOptions.Left;
            title.color = new Color(0.7f, 0.75f, 0.75f);

            var graphGo = new GameObject("Trace ECG", typeof(RectTransform));
            var graphRt = (RectTransform)graphGo.transform;
            graphRt.SetParent(canvas, false);
            graphRt.anchoredPosition = new Vector2(-110f, -10f);
            graphRt.sizeDelta = new Vector2(540f, 300f);
            var graph = graphGo.AddComponent<EcgGraph>();
            graph.color = green;

            var bpm = B.Label("BPM", canvas, new Vector2(270f, 10f), new Vector2(250f, 170f), "70", 150, FontStyles.Bold);
            bpm.color = green;
            bpm.textWrappingMode = TextWrappingModes.NoWrap; // « 160 » sur une seule ligne
            bpm.enableAutoSizing = true;
            bpm.fontSizeMax = 150f;
            bpm.fontSizeMin = 80f;
            var unit = B.Label("Unite", canvas, new Vector2(270f, -90f), new Vector2(240f, 50f), "bpm", 36);
            unit.color = green;
            var alarm = B.Label("Alarme", canvas, new Vector2(0f, -H / 2f + 40f), new Vector2(W - 40f, 56f), "", 40, FontStyles.Bold);

            var monitor = canvas.gameObject.AddComponent<HeartMonitor>();
            monitor.beat = beat;
            monitor.graph = graph;
            monitor.bpmText = bpm;
            monitor.alarmText = alarm;
            return canvas;
        }

        // ---------------------------------------------------------------------
        // Matériaux
        /// <summary>Taille du sol (m) : la zone où le joueur peut marcher (collider + grille visible).</summary>
        const float FloorSize = 120f;

        static void BuildFloor()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); // plan de 10 m → mis à l'échelle
            floor.name = "Sol";
            Object.DestroyImmediate(floor.GetComponent<MeshCollider>());
            floor.transform.position = new Vector3(0f, 0.002f, 0f);
            floor.transform.localScale = new Vector3(FloorSize / 10f, 1f, FloorSize / 10f);
            var r = floor.GetComponent<MeshRenderer>();
            r.sharedMaterial = FloorMaterial();
            r.shadowCastingMode = ShadowCastingMode.Off;
            // Collider à part (boîte fine sous la grille) : même sol qu'avant pour le XR Origin
            var col = floor.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, -0.052f, 0f); // dessus de la boîte à y = 0, comme l'ancien sol invisible
            col.size = new Vector3(10f, 0.1f, 10f);
        }

        static Material FloorMaterial()
        {
            B.EnsureFolder(Dir, "Materials");
            string path = MatDir + "/Sol_coeur.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Sol_coeur" };
                AssetDatabase.CreateAsset(mat, path);
            }
            var grid = FloorGridTexture();
            // URP Lit en transparent (alpha) : on voit le bas du cœur sous le sol
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;

            mat.SetTexture("_BaseMap", grid);
            mat.SetTextureScale("_BaseMap", new Vector2(FloorSize, FloorSize)); // UV 0..1 sur tout le plan → 1 case = 1 m
            mat.SetColor("_BaseColor", new Color(0.55f, 0.08f, 0.13f, 1f));
            mat.SetFloat("_Smoothness", 0.6f);
            mat.SetFloat("_Metallic", 0f);
            // Lignes de la grille légèrement lumineuses (crimson), discrètes avec le bloom
            mat.EnableKeyword("_EMISSION");
            mat.SetTexture("_EmissionMap", grid);
            mat.SetColor("_EmissionColor", Crimson * 0.45f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        /// <summary>Case de grille (1 m) : fond sombre peu opaque, bord clair et opaque. Générée une seule fois.</summary>
        static Texture2D FloorGridTexture()
        {
            string outPath = MatDir + "/Sol_coeur_grille.png";
            if (!File.Exists(outPath))
            {
                const int N = 256;
                const float line = 3f, glow = 10f;
                var pix = new Color[N * N];
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    // distance au bord de la case le plus proche (la texture se répète)
                    float d = Mathf.Min(Mathf.Min(x, N - 1 - x), Mathf.Min(y, N - 1 - y));
                    float l = d < line ? 1f : Mathf.Exp(-(d - line) / glow) * 0.35f;
                    pix[y * N + x] = new Color(l, l, l, Mathf.Lerp(0.3f, 0.95f, l));
                }
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
                tex.SetPixels(pix);
                tex.Apply();
                File.WriteAllBytes(outPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(outPath);
                if (AssetImporter.GetAtPath(outPath) is TextureImporter ti)
                {
                    ti.alphaIsTransparency = true;
                    ti.wrapMode = TextureWrapMode.Repeat;
                    ti.mipmapEnabled = true;
                    ti.filterMode = FilterMode.Trilinear;
                    ti.anisoLevel = 8;
                    ti.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        static Material InnerMaterial(Material heartMat)
        {
            string path = MatDir + "/Coeur_interieur.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(heartMat) { name = "Coeur_interieur" };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.CopyPropertiesFromMaterial(heartMat);
            mat.SetColor("_BaseColor", new Color(1f, 0.7f, 0.68f));
            mat.SetFloat("_BumpScale", 1.3f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material HeartMaterial()
        {
            B.EnsureFolder(Dir, "Materials");
            string path = MatDir + "/Coeur.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Coeur" };
                AssetDatabase.CreateAsset(mat, path);
            }
            // Normal map
            string normalPath = TexDir + "/Coeur_Normal.png";
            if (AssetImporter.GetAtPath(normalPath) is TextureImporter ni && ni.textureType != TextureImporterType.NormalMap)
            {
                ni.textureType = TextureImporterType.NormalMap;
                ni.SaveAndReimport();
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/Coeur_BaseColor.png"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
            mat.SetFloat("_BumpScale", 1f);
            mat.EnableKeyword("_NORMALMAP");
            // URP lit la « lissité » dans l'alpha de la texture métal : on combine Metalness (R) + 1 - Roughness (A)
            var metalSmooth = MetalSmoothnessTexture();
            if (metalSmooth != null)
            {
                mat.SetTexture("_MetallicGlossMap", metalSmooth);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Smoothness", 0.85f);
                mat.SetFloat("_SmoothnessTextureChannel", 0f);
            }
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        static Texture2D MetalSmoothnessTexture()
        {
            string outPath = TexDir + "/Coeur_MetalLisse.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
            if (existing != null) return existing;
            var metal = LoadPng(TexDir + "/Coeur_Metalness.png");
            var rough = LoadPng(TexDir + "/Coeur_Roughness.png");
            if (rough == null) return null;
            int w = rough.width, hgt = rough.height;
            var rp = rough.GetPixels();
            Color[] mp = metal != null && metal.width == w && metal.height == hgt ? metal.GetPixels() : null;
            var outPix = new Color[rp.Length];
            for (int i = 0; i < rp.Length; i++)
                outPix[i] = new Color(mp != null ? mp[i].r : 0f, 0f, 0f, 1f - rp[i].r);
            var tex = new Texture2D(w, hgt, TextureFormat.RGBA32, false);
            tex.SetPixels(outPix);
            tex.Apply();
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(outPath);
            if (AssetImporter.GetAtPath(outPath) is TextureImporter ti)
            {
                ti.sRGBTexture = false;
                ti.alphaIsTransparency = false;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        static Texture2D LoadPng(string path)
        {
            if (!File.Exists(path)) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            return t.LoadImage(File.ReadAllBytes(path)) ? t : null;
        }

        static Material MoleculeMaterial()
        {
            string path = MatDir + "/Molecule_THC.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                B.EnsureFolder(Dir, "Materials");
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Molecule_THC" };
                AssetDatabase.CreateAsset(mat, path);
            }
            // Violet de la palette (#593C8F), légère lueur : trop d'émission devient blanc avec le bloom
            mat.SetColor("_BaseColor", Purple);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Purple * 0.9f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
            return mat;
        }

    }
}
