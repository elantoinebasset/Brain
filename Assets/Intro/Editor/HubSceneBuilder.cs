using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;
using B = BrainVR.Intro.EditorTools.IntroSceneBuilder;

namespace BrainVR.Intro.EditorTools
{
    /// <summary>
    /// Tools > Intro VR > Créer la scène MondeBlanc :
    /// crée Assets/Intro/Scenes/MondeBlanc.unity — monde blanc minimaliste avec les trois tableaux
    /// du modèle Assets/Intro/Models/Scene_menu.fbx (Cœur, Cerveau, Yeux) au centre.
    /// Chaque tableau reçoit un collider + XR Simple Interactable ; HubSelector charge la scène choisie.
    /// Pas de consigne dans la scène : tout est expliqué avant, dans l'Intro (bienvenue + manettes).
    /// </summary>
    public static class HubSceneBuilder
    {
        const string ModelPath = B.IntroDir + "/Models/Scene_menu.fbx";
        const string FloorMaterialPath = B.IntroDir + "/Materials/Sol_blanc.mat";

        /// <summary>Le modèle Blender est à l'échelle « galerie » (chevalets de 4,3 m) : on le réduit.</summary>
        const float ModelScale = 0.6f;
        /// <summary>Distance entre le joueur (au départ) et le tableau du cerveau : il doit marcher jusqu'aux tableaux.</summary>
        const float BrainDistance = 7f;

        static readonly Color White = new Color(0.96f, 0.96f, 0.97f);
        static readonly Color LabelDark = new Color(0.08f, 0.08f, 0.1f);

        // Objet du FBX → thème. De gauche à droite vu du joueur : Cœur, Cerveau, Yeux.
        // Scènes « Coeur » et « Yeux » : pas encore créées → « Bientôt disponible » tant qu'elles ne sont pas dans le build.
        struct ThemeDef { public string objectName, displayName, sceneName; }
        static readonly ThemeDef[] Themes =
        {
            new ThemeDef { objectName = "Painting.002", displayName = "Cœur",    sceneName = "Coeur" },
            new ThemeDef { objectName = "Painting",     displayName = "Cerveau", sceneName = "Cerveau" },
            new ThemeDef { objectName = "Painting.001", displayName = "Yeux",    sceneName = "Yeux" },
        };

        [MenuItem("Tools/Intro VR/Créer la scène MondeBlanc")]
        static void BuildFromMenu() => Build(true);

        /// <param name="confirm">false = remplace la scène sans boîte de dialogue (utilisé par les outils)</param>
        public static void Build(bool confirm)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[Hub] Quitte le mode Play avant de créer la scène MondeBlanc.");
                return;
            }
            if (confirm && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (confirm && AssetDatabase.LoadAssetAtPath<SceneAsset>(B.HubScenePath) != null &&
                !EditorUtility.DisplayDialog("Intro VR", "La scène MondeBlanc existe déjà. La recréer (elle sera remplacée) ?", "Recréer", "Annuler"))
                return;

            var xrPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(B.XrOriginPrefab);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (xrPrefab == null || model == null)
            {
                Debug.LogError("[Hub] Introuvable : " + (xrPrefab == null ? B.XrOriginPrefab : ModelPath));
                return;
            }
            B.font = global::BrainVR.EditorTools.InterFontSetup.GetOrCreateDynamicInter();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // --- XR Origin ---
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(xrPrefab, scene);
            rig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            B.DisableJump(rig); // comme dans le cerveau : pas de saut
            var hands = AssetDatabase.LoadAssetAtPath<GameObject>(B.HandsPermissionsPrefab);
            if (hands != null) PrefabUtility.InstantiatePrefab(hands, scene);
            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule));
                SceneManager.MoveGameObjectToScene(es, scene);
            }

            // --- Monde blanc : fond blanc, brouillard blanc à l'horizon, lumière douce ---
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.78f, 0.78f, 0.8f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = White;
            RenderSettings.fogStartDistance = 12f;
            RenderSettings.fogEndDistance = 45f;
            var cam = rig.GetComponentInChildren<Camera>(true);
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = White;
            }
            var sun = new GameObject("Lumiere douce").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.98f, 0.95f);
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.45f;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // --- Sol blanc (visible, avec collider : le XR Origin a de la gravité) ---
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Sol blanc";
            floor.transform.localScale = new Vector3(10f, 1f, 10f);
            floor.GetComponent<Renderer>().sharedMaterial = FloorMaterial();

            // --- Tableaux (modèle Blender), centrés devant le joueur ---
            var tableaux = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
            tableaux.name = "Tableaux";
            tableaux.transform.rotation = Quaternion.Euler(0f, 90f, 0f); // le modèle regarde vers +X dans Blender
            tableaux.transform.localScale = Vector3.one * ModelScale;
            PlaceModel(tableaux);

            // --- Choix des thèmes ---
            var selector = new GameObject("Hub (choix)").AddComponent<HubSelector>();
            var list = new List<HubSelector.Theme>();
            foreach (var def in Themes)
            {
                var t = tableaux.transform.Find(def.objectName);
                if (t == null || t.GetComponent<Renderer>() == null)
                {
                    Debug.LogWarning($"[Hub] Tableau « {def.objectName} » introuvable dans {ModelPath} ({def.displayName}).");
                    continue;
                }
                if (t.GetComponent<Collider>() == null) t.gameObject.AddComponent<BoxCollider>();
                var interactable = t.gameObject.AddComponent<XRSimpleInteractable>();

                // Étiquette au-dessus du tableau, tournée vers le joueur
                var b = t.GetComponent<Renderer>().bounds;
                var pos = new Vector3(b.center.x, b.max.y + 0.2f, b.center.z);
                var yaw = Quaternion.LookRotation(new Vector3(pos.x, 0f, pos.z)).eulerAngles.y;
                var canvas = B.MakeCanvas("Etiquette - " + def.displayName, null, pos, yaw, new Vector2(800f, 230f), cam);
                var label = B.Label("Nom", canvas, new Vector2(0f, 40f), new Vector2(780f, 120f), def.displayName, 96, FontStyles.Bold);
                label.color = LabelDark;
                var status = B.Label("Statut", canvas, new Vector2(0f, -62f), new Vector2(780f, 70f), "", 44);

                list.Add(new HubSelector.Theme
                {
                    displayName = def.displayName,
                    sceneName = def.sceneName,
                    tableau = interactable,
                    label = label,
                    status = status
                });
            }
            selector.themes = list.ToArray();

            // --- Tutoriel : panneau qui suit le regard (HeadUpPanel d'Antoine), en bas à gauche du champ de vision ---
            selector.tutorial = BuildTutorial(cam); // tableaux verrouillés tant que le tutoriel n'est pas fini

            // --- Musique d'ambiance calme (composée par HubAmbienceGenerator), baissée en fondu au départ ---
            var music = new GameObject("Ambiance (musique)", typeof(AudioSource));
            music.GetComponent<AudioSource>().clip = HubAmbienceGenerator.GetOrCreate();
            selector.ambience = music.AddComponent<HubAmbience>();
            selector.ambience.volume = 0.1f; // fond discret : les fondus partent de ce volume et descendent jusqu'au silence

            // --- Fondu (script ScreenFader d'Antoine) ---
            var fader = new GameObject("Fondu ecran").AddComponent<ScreenFader>();
            fader.fadeMaterial = AssetDatabase.LoadAssetAtPath<Material>(B.FadeMaterialPath);
            fader.fadeInDuration = 1.5f;
            selector.fader = fader;

            B.EnsureFolder(B.IntroDir, "Scenes");
            EditorSceneManager.SaveScene(scene, B.HubScenePath);
            B.AddToBuild();
            Selection.activeGameObject = selector.gameObject;
            Debug.Log("[Hub] Scène créée : " + B.HubScenePath + ". Play : 1 = Cœur, 2 = Cerveau, 3 = Yeux (ou viser + gâchette).");
        }

        // Textes du tutoriel (mêmes commandes que la scène Cerveau)
        static readonly string[,] TutorialSteps =
        {
            { "Se déplacer",
              "Poussez le <b>joystick gauche</b> pour avancer vers les tableaux." },
            { "Tourner",
              "Poussez le <b>joystick droit</b> vers la gauche ou la droite pour tourner." },
            { "Sélectionner",
              "Visez le bouton ci-dessous avec le rayon de la manette et appuyez sur la <b>gâchette</b> (index)." },
            { "Les textes",
              "Dans le cerveau, des textes vous guident. Appuyez sur <b>A</b> pour passer au texte suivant, puis sur <b>B</b> pour cacher ou montrer les textes." },
            { "Choisir un organe",
              "Approchez-vous des tableaux, visez le <b>Cerveau</b> et appuyez sur la <b>gâchette de saisie</b> (grip, sur le côté de la manette) pour y entrer." },
        };

        static HubTutorial BuildTutorial(Camera cam)
        {
            const float W = 1000f, H = 1000f;
            var canvas = B.MakeCanvas("Panneau - Tutoriel", null, new Vector3(-0.6f, 1.2f, 1.2f), -25f, new Vector2(W, H + 140f), cam);
            canvas.localScale = Vector3.one * 0.0006f; // 60 cm de large
            canvas.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            var follow = canvas.gameObject.AddComponent<HeadUpPanel>();
            follow.distance = 1.3f;
            follow.angleAboveCenter = -10f;
            follow.angleLeftOfCenter = 24f;
            var group = canvas.gameObject.AddComponent<CanvasGroup>();

            var frame = B.Frame("Cadre - Tutoriel", canvas, new Vector2(0f, 70f), new Vector2(W, H));
            // Monde blanc : fond du cadre plus sombre que dans le cerveau, sinon le texte blanc se lit mal
            frame.Find("Fond").GetComponent<Image>().color = new Color(0.03f, 0.03f, 0.05f, 0.96f);
            float left = W - 2f * B.FramePadding, top = H / 2f - B.FramePadding;

            var title = B.Label("Titre", frame, new Vector2(0f, top - 40f), new Vector2(left, 80f), "Tutoriel", 60, FontStyles.Bold);
            title.alignment = TextAlignmentOptions.Left;
            var progress = B.Label("Progression", frame, new Vector2(0f, top - 40f), new Vector2(left, 80f), "1 / 5", 40);
            progress.alignment = TextAlignmentOptions.Right;
            progress.color = new Color(1f, 1f, 1f, 0.6f);

            var tuto = canvas.gameObject.AddComponent<HubTutorial>();
            var steps = new HubTutorial.Step[TutorialSteps.GetLength(0)];
            float y = top - 120f;
            for (int i = 0; i < steps.Length; i++)
            {
                var line = B.Label("Etape " + (i + 1), frame, new Vector2(0f, y), new Vector2(left, 56f), TutorialSteps[i, 0], 40);
                line.alignment = TextAlignmentOptions.Left;
                steps[i] = new HubTutorial.Step { title = TutorialSteps[i, 0], instruction = TutorialSteps[i, 1], line = line };
                y -= 60f;
            }

            var sep = new GameObject("Separateur", typeof(RectTransform), typeof(Image));
            var sepRt = (RectTransform)sep.transform;
            sepRt.SetParent(frame, false);
            sepRt.anchoredPosition = new Vector2(0f, y + 20f);
            sepRt.sizeDelta = new Vector2(left, 3f);
            var sepImg = sep.GetComponent<Image>();
            sepImg.color = new Color(0f, 0.83f, 1f, 0.5f);
            sepImg.raycastTarget = false;

            float instTop = y - 10f, instBottom = -H / 2f + B.FramePadding + 130f;
            var instruction = B.Label("Consigne", frame, new Vector2(0f, (instTop + instBottom) / 2f), new Vector2(left, instTop - instBottom), "", 42);
            instruction.alignment = TextAlignmentOptions.TopLeft;

            var press = B.SpriteButton("Bouton - Appuyer ici", frame, new Vector2(0f, -H / 2f + B.FramePadding + 58f),
                B.ImportSprite(B.ButtonSpritePathShared), "Appuyer ici");

            // « Passer le tutoriel » : petit bouton texte sous le cadre
            var skipGo = new GameObject("Bouton - Passer", typeof(RectTransform), typeof(Image), typeof(Button));
            var skipRt = (RectTransform)skipGo.transform;
            skipRt.SetParent(canvas, false);
            skipRt.anchoredPosition = new Vector2(0f, -H / 2f + 70f - 75f);
            skipRt.sizeDelta = new Vector2(520f, 70f);
            skipGo.GetComponent<Image>().color = new Color(0.03f, 0.03f, 0.05f, 0.9f);
            var skipLabel = B.Label("Texte", skipRt, Vector2.zero, skipRt.sizeDelta, "Passer le tutoriel  ›", 34);
            skipLabel.color = new Color(1f, 1f, 1f, 0.75f);

            tuto.steps = steps;
            tuto.instructionText = instruction;
            tuto.progressText = progress;
            tuto.pressButton = press;
            tuto.skipButton = skipGo.GetComponent<Button>();
            tuto.group = group;

            // --- Poignée (même outil que les panneaux du Cerveau) : on attrape la barre sous le panneau
            // pour le déplacer ; au lâcher, HeadUpPanel garde la nouvelle place dans le champ de vision.
            // Couleurs sombres : la poignée blanche du Cerveau serait invisible sur le monde blanc.
            var grab = global::BrainVR.EditorTools.BrainGeneratorWindow.AddGrabHandle(canvas.gameObject);
            if (grab != null)
            {
                grab.normalColor = new Color(0.03f, 0.03f, 0.05f, 0.7f);
                grab.hoverColor = new Color(0.03f, 0.03f, 0.05f, 0.95f);
                grab.grabColor = new Color(0f, 0.83f, 1f, 1f); // cyan des cadres
                grab.visual.color = grab.normalColor;
            }
            return tuto;
        }

        /// <summary>Pose les chevalets sur le sol et place le tableau du cerveau droit devant le joueur.</summary>
        static void PlaceModel(GameObject tableaux)
        {
            var renderers = tableaux.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var all = renderers[0].bounds;
            foreach (var r in renderers) all.Encapsulate(r.bounds);
            var brain = tableaux.transform.Find("Painting");
            var center = brain != null && brain.GetComponent<Renderer>() ? brain.GetComponent<Renderer>().bounds.center : all.center;
            tableaux.transform.position += new Vector3(-center.x, -all.min.y, BrainDistance - center.z);
        }

        static Material FloorMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(FloorMaterialPath);
            if (mat != null) return mat;
            B.EnsureFolder(B.IntroDir, "Materials");
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader) { name = "Sol_blanc" };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", White);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(mat, FloorMaterialPath);
            return mat;
        }
    }
}
