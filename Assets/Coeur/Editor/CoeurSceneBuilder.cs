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

        /// <summary>Hauteur du cœur dans la scène (m).</summary>
        const float HeartHeight = 5f;
        /// <summary>Distance entre le joueur (au départ) et le centre du cœur (m).</summary>
        const float HeartDistance = 7f;
        /// <summary>Portail d'entrée, entre le joueur et le cœur (m, axe Z).</summary>
        const float EntranceZ = 4.2f;
        /// <summary>Position (au sol) de la cavité intérieure : loin, cachée par le brouillard.</summary>
        static readonly Vector3 InteriorOrigin = new Vector3(0f, 0f, -90f);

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

            // Sol sombre (visible, avec collider : le XR Origin a de la gravité)
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Sol";
            floor.transform.localScale = new Vector3(6f, 1f, 6f);
            floor.GetComponent<Renderer>().sharedMaterial = FloorMaterial();

            // --- Le cœur géant ---
            var heartRoot = new GameObject("Coeur");
            var heartModel = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
            heartModel.transform.SetParent(heartRoot.transform, false);
            var mr = heartModel.GetComponentInChildren<MeshRenderer>();
            mr.sharedMaterial = heartMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            var meshT = mr.transform;
            var col = meshT.gameObject.AddComponent<MeshCollider>();
            col.sharedMesh = meshT.GetComponent<MeshFilter>().sharedMesh;
            // Mise à l'échelle et placement : 6 m de haut, posé au-dessus du sol, devant le joueur
            float h = mr.bounds.size.y;
            heartRoot.transform.localScale = Vector3.one * (HeartHeight / Mathf.Max(0.01f, h));
            var bnds = mr.bounds;
            heartRoot.transform.position += new Vector3(-bnds.center.x, HeartHeight * 0.5f + 0.4f - bnds.center.y, HeartDistance - bnds.center.z);

            // Lumières qui pulsent avec le cœur
            var center = mr.bounds.center;
            var lights = new List<Light>
            {
                AddLight("Lumiere coeur gauche", center + new Vector3(-4f, 1.5f, -3f), Crimson, 18f, 14f),
                AddLight("Lumiere coeur droite", center + new Vector3(4f, 0.5f, -3f), new Color(1f, 0.35f, 0.3f), 14f, 14f),
                AddLight("Lumiere arriere", center + new Vector3(0f, 3f, 4f), Purple, 20f, 14f),
            };

            var beat = heartRoot.AddComponent<HeartBeat>();
            beat.heart = meshT;
            beat.heartRenderer = mr;

            // --- Flux sanguin : globules rouges qui convergent vers le cœur ---
            var outsideBlood = CreateBloodFlow(center);

            // --- Intérieur du cœur (cavité) : loin du cœur, on y entre par un portail lumineux ---
            var interior = BuildInterior(beat, heartMat, out var innerLights, out var innerBlood, out var wall, out var innerArrival, out var exitPos);
            lights.AddRange(innerLights);
            beat.lights = lights.ToArray();
            beat.bloodFlows = new[] { outsideBlood, innerBlood };
            beat.alsoPulse = new[] { wall };

            // --- Moniteur cardiaque (comme à l'hôpital), en bas à droite du champ de vision ---
            BuildMonitor(cam, beat);

            // --- Crédits du modèle (licence CC BY-NC : attribution obligatoire) ---
            var credit = B.MakeCanvas("Credits - modele coeur", null, new Vector3(0f, 0.25f, 1.6f), 0f, new Vector2(1400f, 120f), cam);
            credit.rotation = Quaternion.Euler(60f, 0f, 0f);
            credit.localScale = Vector3.one * 0.0006f;
            var creditText = B.Label("Texte", credit, Vector2.zero, new Vector2(1400f, 120f),
                "Modèle 3D « heart » par rbproduction160 (Sketchfab) — licence CC BY-NC 4.0", 40);
            creditText.color = new Color(1f, 1f, 1f, 0.45f);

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
            scenario.interior = interior;
            scenario.moleculeMaterial = moleculeMat;
            scenario.groups = CoeurTexts.Dose49();
            scenario.maxDoseSteps = CoeurTexts.Dose490();
            beat.state = state;

            // --- Portails : entrée devant le cœur, sortie dans la cavité ---
            var carry = new List<Transform>();
            foreach (var n in new[] { "Panneau - Textes", "HUD - Consommation", "Consommation", "Alerte THC", "Lumiere joueur" })
                if (shared.TryGetValue(n, out var go)) carry.Add(go.transform);
            var outsideArrival = new GameObject("Arrivee (sortie du coeur)").transform;
            outsideArrival.SetPositionAndRotation(new Vector3(0f, 0f, EntranceZ - 1.7f), Quaternion.identity);
            var entrance = BuildPortal("Portail - Entrer dans le coeur", new Vector3(0f, 0f, EntranceZ), 0f, "Entrer dans le cœur", cam);
            var exit = BuildPortal("Portail - Sortir du coeur", exitPos, 180f, "Sortir du cœur", cam);
            entrance.destination = exit; entrance.arrival = outsideArrival; entrance.isInside = false;
            exit.destination = entrance; exit.arrival = innerArrival; exit.isInside = true;
            entrance.carry = exit.carry = carry.ToArray();
            entrance.fader = exit.fader = scenario.fader;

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
            main.startSpeed = -2.4f; // vers le centre (le cœur)
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.02f, 0.06f), new Color(1f, 0.25f, 0.2f));
            main.maxParticles = 1500;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 160f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 9.5f;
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
        // Intérieur du cœur : une cavité (ellipsoïde vue de l'intérieur) qui bat avec le cœur
        const float RX = 6f, RY = 4.6f, RZ = 9f, WallCenterY = 2.6f;

        static HeartInterior BuildInterior(HeartBeat beat, Material heartMat, out List<Light> lights, out ParticleSystem blood,
                                           out Transform wall, out Transform arrival, out Vector3 exitPos)
        {
            var root = new GameObject("Interieur du coeur");
            root.transform.position = InteriorOrigin;
            var wallMat = WallMaterial(heartMat);

            // Paroi : sphère retournée (on voit l'intérieur), avec collider pour ne pas en sortir
            var wallGo = new GameObject("Paroi (cavite)", typeof(MeshFilter), typeof(MeshRenderer));
            wallGo.transform.SetParent(root.transform, false);
            wallGo.transform.localPosition = new Vector3(0f, WallCenterY, 0f);
            wallGo.transform.localScale = new Vector3(RX, RY, RZ);
            var sphere = InvertedSphere(64, 40);
            wallGo.GetComponent<MeshFilter>().sharedMesh = sphere;
            wallGo.GetComponent<MeshRenderer>().sharedMaterial = wallMat;
            wallGo.AddComponent<MeshCollider>().sharedMesh = sphere;
            wall = wallGo.transform;

            // Sol de la cavité (la paroi continue en dessous, cachée)
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Sol (cavite)";
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.SetParent(root.transform, false);
            floor.transform.localScale = new Vector3(RX * 1.9f, 0.02f, RZ * 1.9f);
            floor.GetComponent<Renderer>().sharedMaterial = wallMat;
            var floorCol = new GameObject("Sol (collider)").AddComponent<BoxCollider>();
            floorCol.transform.SetParent(root.transform, false);
            floorCol.transform.localPosition = new Vector3(0f, -0.05f, 0f);
            floorCol.size = new Vector3(RX * 2.2f, 0.1f, RZ * 2.2f);

            // Lumières de la cavité
            lights = new List<Light>
            {
                AddLight("Lumiere cavite avant", root.transform.position + new Vector3(0f, 3.5f, 5f), new Color(1f, 0.3f, 0.3f), 10f, 14f),
                AddLight("Lumiere cavite arriere", root.transform.position + new Vector3(0f, 3.5f, -5f), Crimson, 10f, 14f),
                AddLight("Lumiere cavite haut", root.transform.position + new Vector3(0f, 5.5f, 0f), new Color(1f, 0.55f, 0.5f), 6f, 10f),
            };

            var interior = root.AddComponent<HeartInterior>();
            interior.beat = beat;

            // Valves aux deux extrémités : 3 feuillets qui s'ouvrent dans le sens du sang
            var leaflets = new List<Transform>();
            var valveMat = SimpleLit("Valve", new Color(0.95f, 0.78f, 0.75f), 0.6f);
            foreach (var z in new[] { -RZ * 0.78f, RZ * 0.78f })
            {
                var valve = new GameObject(z < 0 ? "Valve (entree du sang)" : "Valve (sortie du sang)");
                valve.transform.SetParent(root.transform, false);
                valve.transform.localPosition = new Vector3(0f, WallCenterY, z);
                Ring(valve.transform, 1.45f, new Color(0.95f, 0.7f, 0.7f), 0.12f);
                for (int i = 0; i < 3; i++)
                {
                    var pivot = new GameObject("Feuillet " + (i + 1)).transform;
                    pivot.SetParent(valve.transform, false);
                    var rot = Quaternion.AngleAxis(i * 120f, Vector3.forward);
                    pivot.localRotation = rot;
                    pivot.localPosition = rot * new Vector3(0f, 1.35f, 0f);
                    var leaf = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.DestroyImmediate(leaf.GetComponent<Collider>());
                    leaf.name = "Membrane";
                    leaf.transform.SetParent(pivot, false);
                    leaf.transform.localPosition = new Vector3(0f, -0.68f, 0f);
                    leaf.transform.localScale = new Vector3(1.5f, 1.4f, 0.07f);
                    leaf.GetComponent<Renderer>().sharedMaterial = valveMat;
                    leaflets.Add(pivot);
                }
                Label3D(valve.transform, new Vector3(0f, 1.9f, z < 0 ? 0.3f : -0.3f), z < 0 ? 180f : 0f, "Valve", 0.8f);
            }
            interior.valveLeaflets = leaflets.ToArray();

            // Signal électrique : du nœud sinusal (en haut) le long de la paroi
            var signalMat = SpriteMat("Signal_electrique", Color.white);
            var lines = new List<LineRenderer>();
            float[] phis = { 20f, 70f, 110f, 160f, 200f, 250f, 290f, 340f };
            for (int k = 0; k < phis.Length; k++)
            {
                var lr = new GameObject("Signal " + (k + 1)).AddComponent<LineRenderer>();
                lr.transform.SetParent(root.transform, false);
                lr.useWorldSpace = false;
                lr.sharedMaterial = signalMat;
                lr.widthMultiplier = 0.07f;
                const int n = 40;
                lr.positionCount = n;
                for (int i = 0; i < n; i++)
                {
                    float th = Mathf.Lerp(0.12f, 0.62f, i / (n - 1f)) * Mathf.PI;
                    lr.SetPosition(i, OnWall(th, phis[k] * Mathf.Deg2Rad, 0.97f));
                }
                lines.Add(lr);
            }
            interior.conduction = lines.ToArray();
            var node = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(node.GetComponent<Collider>());
            node.name = "Noeud sinusal";
            node.transform.SetParent(root.transform, false);
            node.transform.localPosition = OnWall(0.12f * Mathf.PI, 0f, 0.95f);
            node.transform.localScale = Vector3.one * 0.35f;
            node.GetComponent<Renderer>().sharedMaterial = Emissive("Noeud_sinusal", new Color(0.89f, 0.94f, 0.18f), 2f);
            Label3D(root.transform, node.transform.localPosition + new Vector3(0f, -0.7f, 0f), 180f, "Nœud sinusal : il crée le signal électrique de chaque battement", 0.45f);

            // Récepteurs cannabinoïdes (CB1) sur la paroi
            var receptorMat = Emissive("Recepteur_CB1", new Color(0.46f, 0.81f, 0.07f), 1f);
            var receptors = new List<Renderer>();
            var rnd = new System.Random(7);
            for (int i = 0; i < 40; i++)
            {
                float th = Mathf.Lerp(0.3f, 0.62f, (float)rnd.NextDouble()) * Mathf.PI;
                float ph = (float)rnd.NextDouble() * Mathf.PI * 2f;
                var rc = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(rc.GetComponent<Collider>());
                rc.name = "Recepteur CB1";
                rc.transform.SetParent(wallGo.transform, true);
                rc.transform.position = root.transform.TransformPoint(OnWall(th, ph, 0.96f));
                rc.transform.localScale = new Vector3(0.22f / RX, 0.22f / RY, 0.22f / RZ);
                rc.GetComponent<Renderer>().sharedMaterial = receptorMat;
                receptors.Add(rc.GetComponent<Renderer>());
            }
            interior.receptors = receptors.ToArray();
            Label3D(root.transform, new Vector3(-RX * 0.62f, 2.2f, -1f), -60f,
                "Récepteurs cannabinoïdes (CB1) : le THC s'y fixe (ils deviennent violets)", 0.45f);

            // Le sang traverse la cavité d'une valve à l'autre, au rythme du cœur
            blood = CreateInnerBlood(root.transform);

            arrival = new GameObject("Arrivee (dans le coeur)").transform;
            arrival.SetParent(root.transform, false);
            arrival.localPosition = new Vector3(0f, 0f, -RZ * 0.4f);
            exitPos = root.transform.TransformPoint(new Vector3(0f, 0f, -RZ * 0.62f));
            return interior;
        }

        /// <summary>Point sur la paroi (repère de la cavité) : th = angle depuis le haut, ph = autour de l'axe vertical.</summary>
        static Vector3 OnWall(float th, float ph, float k) =>
            new Vector3(RX * k * Mathf.Sin(th) * Mathf.Cos(ph), WallCenterY + RY * k * Mathf.Cos(th), RZ * k * Mathf.Sin(th) * Mathf.Sin(ph));

        static ParticleSystem CreateInnerBlood(Transform root)
        {
            var go = new GameObject("Flux sanguin (cavite)");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, WallCenterY, -RZ * 0.75f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 3.2f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.7f, 0.02f, 0.05f), new Color(1f, 0.2f, 0.18f));
            main.maxParticles = 1200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 220f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 1.2f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(DustMaterialPath);
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        // ---------------------------------------------------------------------
        // Portail lumineux : anneau + voile + texte
        static HeartPortal BuildPortal(string name, Vector3 groundPos, float yaw, string label, Camera cam)
        {
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(groundPos, Quaternion.Euler(0f, yaw, 0f));
            var visual = new GameObject("Anneau").transform;
            visual.SetParent(root.transform, false);
            visual.localPosition = new Vector3(0f, 1.15f, 0f);
            Ring(visual, 1.05f, new Color(0f, 0.83f, 1f), 0.08f);
            // Voile rond (disque plat) à l'intérieur de l'anneau
            var veil = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(veil.GetComponent<Collider>());
            veil.name = "Voile";
            veil.transform.SetParent(root.transform, false);
            veil.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            veil.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            veil.transform.localScale = new Vector3(2.05f, 0.002f, 2.05f);
            veil.GetComponent<Renderer>().sharedMaterial = SpriteMat("Voile_portail", new Color(0f, 0.83f, 1f, 0.14f));
            Label3D(root.transform, new Vector3(0f, 2.5f, 0f), 0f, label, 0.7f, Color.white);
            var portal = root.AddComponent<HeartPortal>();
            portal.visual = visual;
            return portal;
        }

        static void Ring(Transform parent, float radius, Color color, float width)
        {
            var lr = new GameObject("Cercle").AddComponent<LineRenderer>();
            lr.transform.SetParent(parent, false);
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.widthMultiplier = width;
            lr.sharedMaterial = SpriteMat("Anneau", Color.white);
            lr.startColor = lr.endColor = color;
            const int n = 64;
            lr.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }
        }

        /// <summary>Texte 3D (TextMeshPro) dans le monde, tourné de <paramref name="yaw"/> degrés.</summary>
        static void Label3D(Transform parent, Vector3 localPos, float yaw, string text, float size, Color? color = null)
        {
            var go = new GameObject("Texte - " + text.Split(':')[0].Trim());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var t = go.AddComponent<TextMeshPro>();
            if (B.font != null) t.font = B.font;
            t.text = text;
            t.fontSize = size * 4f;
            t.alignment = TextAlignmentOptions.Center;
            t.rectTransform.sizeDelta = new Vector2(4.5f, 1.2f);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.color = color ?? new Color(1f, 0.92f, 0.85f, 0.9f);
        }

        // ---------------------------------------------------------------------
        // Moniteur cardiaque (UI dans le monde, suit le regard avec le HeadUpPanel d'Antoine)
        static void BuildMonitor(Camera cam, HeartBeat beat)
        {
            const float W = 820f, H = 470f;
            var green = new Color(0.46f, 0.81f, 0.07f);
            var canvas = B.MakeCanvas("Moniteur cardiaque", null, new Vector3(0.5f, 1.1f, 1f), 0f, new Vector2(W, H), cam);
            canvas.localScale = Vector3.one * 0.0004f; // 33 cm x 19 cm
            var follow = canvas.gameObject.AddComponent<HeadUpPanel>();
            follow.distance = 1.1f;
            follow.angleAboveCenter = -16f;
            follow.angleLeftOfCenter = -26f;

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

            var bpm = B.Label("BPM", canvas, new Vector2(270f, 10f), new Vector2(240f, 170f), "70", 150, FontStyles.Bold);
            bpm.color = green;
            var unit = B.Label("Unite", canvas, new Vector2(270f, -90f), new Vector2(240f, 50f), "bpm", 36);
            unit.color = green;
            var alarm = B.Label("Alarme", canvas, new Vector2(0f, -H / 2f + 40f), new Vector2(W - 40f, 56f), "", 40, FontStyles.Bold);

            var monitor = canvas.gameObject.AddComponent<HeartMonitor>();
            monitor.beat = beat;
            monitor.graph = graph;
            monitor.bpmText = bpm;
            monitor.alarmText = alarm;
        }

        static Mesh InvertedSphere(int lon, int lat)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int y = 0; y <= lat; y++)
            {
                float th = Mathf.PI * y / lat;
                for (int x = 0; x <= lon; x++)
                {
                    float ph = 2f * Mathf.PI * x / lon;
                    var p = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    verts.Add(p);
                    normals.Add(-p); // tournées vers l'intérieur
                    uvs.Add(new Vector2((float)x / lon * 4f, (float)y / lat * 3f));
                }
            }
            for (int y = 0; y < lat; y++)
                for (int x = 0; x < lon; x++)
                {
                    int a = y * (lon + 1) + x, b = a + lon + 1;
                    // ordre inversé : faces visibles de l'intérieur
                    tris.Add(a); tris.Add(a + 1); tris.Add(b);
                    tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
                }
            var m = new Mesh { name = "Cavite (sphere interieure)" };
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            m.RecalculateTangents();
            string path = MatDir + "/Cavite_mesh.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ---------------------------------------------------------------------
        // Matériaux
        static Material WallMaterial(Material heartMat)
        {
            string path = MatDir + "/Paroi_cavite.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(heartMat) { name = "Paroi_cavite" };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.CopyPropertiesFromMaterial(heartMat);
            mat.SetColor("_BaseColor", new Color(1f, 0.72f, 0.72f));
            mat.SetFloat("_BumpScale", 1.4f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Matériau non éclairé (lignes, anneaux, voiles), enregistré comme asset pour rester dans la scène.</summary>
        static Material SpriteMat(string name, Color c)
        {
            string path = MatDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Sprites/Default")) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = c;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material SimpleLit(string name, Color c, float smooth)
        {
            string path = MatDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", c);
            mat.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Emissive(string name, Color c, float strength)
        {
            var mat = SimpleLit(name, c, 0.5f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", c * strength);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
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

        static Material FloorMaterial()
        {
            string path = MatDir + "/Sol_coeur.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            B.EnsureFolder(Dir, "Materials");
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Sol_coeur" };
            mat.SetColor("_BaseColor", new Color(0.09f, 0.02f, 0.03f));
            mat.SetFloat("_Smoothness", 0.35f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }
    }
}
