using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace BrainVR.Intro.EditorTools
{
    /// <summary>
    /// Tools > Intro VR > Créer la scène Intro : Assets/Intro/Scenes/Intro.unity (menu, écran de chargement).
    /// Tools > Intro VR > Créer la scène MondeBlanc : Assets/Intro/Scenes/MondeBlanc.unity (tableaux Cœur / Cerveau / Yeux)
    /// — voir HubSceneBuilder.cs.
    /// Ordre du build : Intro → MondeBlanc → Cerveau. Ne modifie PAS la scène du cerveau (Cerveau).
    /// </summary>
    public static class IntroSceneBuilder
    {
        internal const string IntroDir = "Assets/Intro";
        const string ScenePath = IntroDir + "/Scenes/Intro.unity";
        const string ButtonSpritePath = IntroDir + "/Sprites/Bouton_entrer.png";
        const string ControllersSpritePath = IntroDir + "/Sprites/Manettes.png";
        const string BrainScenePath = "Assets/Scenes/Cerveau.unity";
        internal const string HubScenePath = IntroDir + "/Scenes/MondeBlanc.unity";
        internal const string XrOriginPrefab = "Assets/VRTemplateAssets/Prefabs/Setup/Complete XR Origin Set Up Hands Variant.prefab";
        internal const string HandsPermissionsPrefab = "Assets/VRTemplateAssets/Prefabs/Setup/Hands Permissions Manager.prefab";
        internal const string ButtonSpritePathShared = IntroDir + "/Sprites/Bouton_entrer.png";
        internal const string FadeMaterialPath = "Assets/Brain/Materials/Flash_alerte.mat";
        const string DustMaterialPath = "Assets/Brain/Materials/Poussiere_neuronale.mat";

        const string GameName = "Voyage au cœur du <color=#D60A3D>corps</color>";
        const string IntroTitle = "Bienvenue dans le corps humain !";
        const string IntroText =
            "Dans cette expérience en réalité virtuelle, vous allez découvrir comment le THC agit sur le corps humain " +
            "et perturbe son fonctionnement. Vous arriverez dans un espace blanc avec trois tableaux : " +
            "le <b>cœur</b>, le <b>cerveau</b> et les <b>yeux</b>. " +
            "Un court tutoriel vous apprendra les commandes avant de choisir votre destination.";

        // Cadre des panneaux : même construction que les panneaux de texte d'Antoine (BrainGeneratorWindow)
        static readonly Color FrameCyan = new Color(0f, 0.83f, 1f);
        static readonly Color FrameBackground = new Color(0f, 0f, 0f, 0.38f);
        internal const float FramePadding = 70f;

        // Palette du doc
        static readonly Color Crimson = Hex(0xD6, 0x0A, 0x3D);
        static readonly Color LemonLime = Hex(0xE2, 0xEF, 0x2E);
        static readonly Color RebeccaPurple = Hex(0x59, 0x3C, 0x8F);
        static readonly Color Background = new Color(0.04f, 0.01f, 0.04f);

        internal static TMP_FontAsset font;

        [MenuItem("Tools/Intro VR/Créer la scène Intro")]
        static void BuildFromMenu() => Build(true);

        /// <param name="confirm">false = remplace la scène sans boîte de dialogue (utilisé par les outils)</param>
        public static void Build(bool confirm)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[Intro] Quitte le mode Play avant de créer la scène Intro.");
                return;
            }
            if (confirm && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (confirm && AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                !EditorUtility.DisplayDialog("Intro VR", "La scène Intro existe déjà. La recréer (elle sera remplacée) ?", "Recréer", "Annuler"))
                return;

            var xrPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(XrOriginPrefab);
            if (xrPrefab == null)
            {
                Debug.LogError("[Intro] Prefab XR Origin introuvable : " + XrOriginPrefab);
                return;
            }

            font = global::BrainVR.EditorTools.InterFontSetup.GetOrCreateDynamicInter();
            var buttonSprite = ImportSprite(ButtonSpritePath);
            var controllersSprite = ImportSprite(ControllersSpritePath);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // --- XR Origin (même rig que la scène du cerveau) + sol invisible ---
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(xrPrefab, scene);
            rig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            DisableJump(rig);
            CreateFloor();
            var hands = AssetDatabase.LoadAssetAtPath<GameObject>(HandsPermissionsPrefab);
            if (hands != null) PrefabUtility.InstantiatePrefab(hands, scene);

            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule));
                SceneManager.MoveGameObjectToScene(es, scene);
            }

            // --- Ambiance : fond sombre, lumière douce ---
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.25f, 0.08f, 0.2f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Background;
            RenderSettings.fogDensity = 0.03f;
            var cam = rig.GetComponentInChildren<Camera>(true);
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Background;
            }
            AddLight("Lumiere crimson", new Vector3(-3f, 3f, 4f), Crimson, 6f, 12f);
            AddLight("Lumiere violette", new Vector3(3f, 2f, 5f), RebeccaPurple, 6f, 12f);

            var tunnel = CreateTunnel();

            // --- Fondu au noir (script ScreenFader d'Antoine) ---
            var fader = new GameObject("Fondu ecran").AddComponent<ScreenFader>();
            fader.fadeMaterial = AssetDatabase.LoadAssetAtPath<Material>(FadeMaterialPath);
            fader.fadeInDuration = 2f;
            if (fader.fadeMaterial == null) Debug.LogWarning("[Intro] Matériau " + FadeMaterialPath + " introuvable : pas de fondu.");

            // =================================================================
            // 1. Menu : logo + texte d'intro + bouton
            // =================================================================
            // Logo au-dessus, cadre (design d'Antoine) avec le texte, bouton en dessous
            var menuCanvas = MakeCanvas("Canvas Menu", null, new Vector3(0f, 1.5f, 2.2f), 0f, new Vector2(1400f, 1050f), cam);
            menuCanvas.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            Logo(menuCanvas, new Vector2(0f, 450f), 96);
            // Le bouton est DANS le cadre, sous le texte
            const float menuFrameH = 780f;
            var menuFrame = Frame("Cadre - Bienvenue", menuCanvas, new Vector2(0f, -55f), new Vector2(1240f, menuFrameH));
            FrameText(menuFrame, IntroTitle, IntroText, 170f);
            var startButton = SpriteButton("Bouton - Entrer dans la simulation", menuFrame, new Vector2(0f, -menuFrameH / 2f + FramePadding + 58f), buttonSprite,
                                           "Entrer dans la simulation");

            // =================================================================
            // 2. Écran de chargement : logo + schéma des manettes
            // =================================================================
            var loadingRoot = new GameObject("Ecran de chargement");

            // Logo, schéma des manettes (avec ses légendes), statut du chargement
            var loadCanvas = MakeCanvas("Canvas Chargement", loadingRoot.transform, new Vector3(0f, 1.5f, 2.2f), 0f, new Vector2(1900f, 1200f), cam);
            Logo(loadCanvas, new Vector2(0f, 530f), 96);
            // Le cadre entoure tout le schéma des manettes
            var controllersFrame = Frame("Cadre - Manettes", loadCanvas, new Vector2(0f, 0f), new Vector2(1760f, 860f));
            var controllers = UiImage("Manettes", controllersFrame, Vector2.zero, new Vector2(1760f - 2f * FramePadding, 860f - 2f * FramePadding));
            controllers.sprite = controllersSprite;
            controllers.preserveAspect = true;
            if (controllersSprite == null) controllers.enabled = false;
            var status = Label("Statut chargement", loadCanvas, new Vector2(0f, -520f), new Vector2(1300f, 90f), "Chargement… 0 %", 46, FontStyles.Bold);
            status.color = Color.white;

            // --- Déroulé ---
            var flowGo = new GameObject("Intro (deroule)");
            var flow = flowGo.AddComponent<IntroFlow>();
            flow.nextSceneName = System.IO.Path.GetFileNameWithoutExtension(HubScenePath);
            flow.menuPanel = menuCanvas.gameObject;
            flow.startButton = startButton;
            flow.loadingRoot = loadingRoot;
            flow.loadingStatus = status;
            flow.fader = fader;
            flow.tunnel = tunnel;

            // Seul le menu est visible au départ
            loadingRoot.SetActive(false);

            // --- Sauvegarde + liste des scènes du build ---
            EnsureFolder("Assets", "Intro");
            EnsureFolder(IntroDir, "Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuild();

            Selection.activeGameObject = flowGo;
            Debug.Log("[Intro] Scène créée : " + ScenePath + ". Play : Entrée = bouton du menu, puis n'importe quelle touche.");
        }

        /// <summary>
        /// Désactive le saut du XR Origin (comme dans la scène Cerveau) : dans le template il est sur le bouton A,
        /// qui sert aussi à passer les textes.
        /// </summary>
        internal static void DisableJump(GameObject rig)
        {
            foreach (var mb in rig.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null && mb.GetType().Name == "JumpProvider") mb.gameObject.SetActive(false);
        }

        [MenuItem("Tools/Intro VR/Mettre Intro et MondeBlanc en premier dans le build")]
        public static void AddToBuild()
        {
            // Ordre : Intro → MondeBlanc → scènes des organes (Cerveau, plus tard Coeur, Yeux)
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath && s.path != HubScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(HubScenePath) != null)
                scenes.Insert(1, new EditorBuildSettingsScene(HubScenePath, true));
            if (!scenes.Any(s => s.path == BrainScenePath))
                scenes.Add(new EditorBuildSettingsScene(BrainScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets(); // écrit ProjectSettings/EditorBuildSettings.asset sur le disque
            Debug.Log("[Intro] Ordre du build : " + string.Join(" → ", scenes.Select(s => System.IO.Path.GetFileNameWithoutExtension(s.path))));
        }

        // ---------------------------------------------------------------------
        internal static Sprite ImportSprite(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("[Intro] Image introuvable : " + path);
                return null;
            }
            if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        internal static RectTransform MakeCanvas(string name, Transform parent, Vector3 pos, float yaw, Vector2 size, Camera cam)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            if (parent) rt.SetParent(parent, false);
            rt.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            rt.sizeDelta = size;
            rt.localScale = Vector3.one * 0.0012f;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = cam;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            return rt;
        }

        /// <summary>Nom du jeu. Remplacer par une image du logo quand elle existe (composant Image sur « Logo »).</summary>
        static void Logo(RectTransform parent, Vector2 pos, float size)
        {
            var t = Label("Logo", parent, pos, new Vector2(1300f, 130f), GameName, size, FontStyles.Bold);
            t.color = Color.white;
            SingleLine(t);
        }

        /// <summary>Une seule ligne : la taille diminue automatiquement si le texte est trop long.</summary>
        static void SingleLine(TMP_Text t)
        {
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true;
            t.fontSizeMax = t.fontSize;
            t.fontSizeMin = t.fontSize * 0.5f;
        }

        /// <summary>
        /// Cadre du design : fond sombre transparent, halo cyan, bordure cyan
        /// (même construction que le panneau de textes d'Antoine dans BrainGeneratorWindow).
        /// </summary>
        internal static RectTransform Frame(string name, RectTransform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var bg = UiImage("Fond", rt, Vector2.zero, size);
            bg.color = FrameBackground;
            FrameBorder(rt, "Halo", size, 30f, new Color(FrameCyan.r, FrameCyan.g, FrameCyan.b, 0.28f));
            FrameBorder(rt, "Halo fin", size, 20f, new Color(FrameCyan.r, FrameCyan.g, FrameCyan.b, 0.45f));
            FrameBorder(rt, "Bordure", size, 11f, FrameCyan);
            return rt;
        }

        static void FrameBorder(RectTransform parent, string name, Vector2 size, float thickness, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = size;
            float hw = size.x / 2f, hh = size.y / 2f, t = thickness / 2f;
            UiImage("Haut", rt, new Vector2(0f, hh - t), new Vector2(size.x, thickness)).color = c;
            UiImage("Bas", rt, new Vector2(0f, -hh + t), new Vector2(size.x, thickness)).color = c;
            UiImage("Gauche", rt, new Vector2(-hw + t, 0f), new Vector2(thickness, size.y - 2f * thickness)).color = c;
            UiImage("Droite", rt, new Vector2(hw - t, 0f), new Vector2(thickness, size.y - 2f * thickness)).color = c;
        }

        static Image UiImage(string name, RectTransform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Titre en gras + texte, alignés à gauche dans le cadre (comme la maquette). Retourne le texte.</summary>
        /// <param name="bottomReserve">place laissée libre en bas du cadre (ex. pour un bouton)</param>
        internal static TextMeshProUGUI FrameText(RectTransform frame, string title, string body, float bottomReserve = 0f)
        {
            var size = frame.sizeDelta;
            float w = size.x - 2f * FramePadding;
            float top = size.y / 2f - FramePadding + 15f;
            var t = Label("Titre", frame, new Vector2(0f, top - 45f), new Vector2(w, 90f), title, 60, FontStyles.Bold);
            t.alignment = TextAlignmentOptions.Left;
            SingleLine(t);
            float bodyTop = top - 120f, bodyBottom = -size.y / 2f + FramePadding - 15f + bottomReserve;
            var b = Label("Texte", frame, new Vector2(0f, (bodyTop + bodyBottom) / 2f), new Vector2(w, bodyTop - bodyBottom), body, 44);
            b.alignment = TextAlignmentOptions.TopLeft;
            b.richText = true;
            return b;
        }

        internal static TextMeshProUGUI Label(string name, RectTransform parent, Vector2 pos, Vector2 size, string text, float fontSize,
                                    FontStyles style = FontStyles.Normal)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.color = Color.white;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Bouton du design (fond cyan + icône main, Assets/Intro/Sprites/Bouton_entrer.png) avec le texte à droite de l'icône.</summary>
        internal static Button SpriteButton(string name, RectTransform parent, Vector2 pos, Sprite sprite, string label)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(804f, 116f);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.color = sprite != null ? Color.white : new Color(0f, 0.82f, 1f);
            var b = go.GetComponent<Button>();
            var cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.85f, 1f, 1f);
            cb.pressedColor = new Color(0.7f, 0.85f, 0.9f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.08f;
            b.colors = cb;
            // L'icône occupe ~140 px à gauche : le texte est centré dans le reste du bouton
            var t = Label("Texte", rt, new Vector2(68f, 0f), new Vector2(620f, 90f), label, 54, FontStyles.Bold);
            t.color = Color.black;
            SingleLine(t);
            return b;
        }

        static void AddLight(string name, Vector3 pos, Color c, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        static ParticleSystem CreateTunnel()
        {
            var go = new GameObject("Particules - plongee");
            // Les particules naissent loin devant et viennent vers le joueur
            go.transform.SetPositionAndRotation(new Vector3(0f, 1.5f, 25f), Quaternion.Euler(0f, 180f, 0f));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 12f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.12f);
            main.startColor = new ParticleSystem.MinMaxGradient(LemonLime, RebeccaPurple);
            main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 40f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone; // émet le long de l'axe Z local (vers le joueur)
            shape.angle = 0f;
            shape.radius = 7f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(DustMaterialPath);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        /// <summary>
        /// Sol invisible : le XR Origin a un CharacterController avec gravité,
        /// sans sol le joueur tombe dans le vide dès le lancement (écran noir).
        /// </summary>
        public static GameObject CreateFloor()
        {
            var go = new GameObject("Sol (invisible)");
            go.transform.position = new Vector3(0f, -0.05f, 0f);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(30f, 0.1f, 30f);
            return go;
        }

        internal static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        static Color Hex(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);
    }
}
