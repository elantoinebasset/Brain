# Intro (Linda) — menu, écran de chargement, monde blanc (hub)

Tout est dans ce dossier : la scène du cerveau (`Assets/Scenes/SampleScene.unity`) n'est pas modifiée.

## Ordre des scènes
**Intro → Hub (monde blanc) → organe choisi** (Cerveau = `SampleScene`)

## Créer les scènes (hors mode Play)
- **Tools > Intro VR > Créer la scène Hub (monde blanc)** → `Assets/Intro/Scenes/Hub.unity`
- **Tools > Intro VR > Créer la scène Intro** → `Assets/Intro/Scenes/Intro.unity`
- Les deux mettent à jour la liste des scènes du build : Intro → Hub → SampleScene.

## Déroulé
1. **Intro – menu** : nom du jeu (logo), « Bienvenue dans le corps humain ! », courte explication de l'expérience
   (espace blanc, trois tableaux, viser + gâchette), bouton **Entrer dans la simulation** dans le cadre.
2. **Intro – écran de chargement** : logo + schéma des manettes encadré. Le hub se charge en arrière-plan
   (au moins 4 s), puis « Appuyez sur n'importe quel bouton pour continuer ».
3. **Hub – monde blanc** : trois tableaux au centre (modèle `Models/Scene_menu.fbx`), de gauche à droite
   **Cœur**, **Cerveau**, **Yeux**. Viser un tableau + gâchette :
   - Cerveau → fondu au noir → `SampleScene`
   - Cœur / Yeux → « Bientôt disponible » (l'étiquette « sursaute »)

## Ajouter la scène du cœur ou des yeux plus tard
1. Créer la scène, l'appeler **`Coeur`** ou **`Yeux`**.
2. L'ajouter dans **File > Build Profiles > Scene List**.
C'est tout : le tableau devient automatiquement cliquable (« Appuyez pour explorer »).
Pour un autre nom de scène : objet **Hub (choix)** → composant **HubSelector** → *Themes* → *Scene Name*.

## Test sans casque (vue Game)
- Cliquer une fois dans la vue Game
- Intro : **Entrée** = bouton du menu, puis **n'importe quelle touche** quand le chargement est terminé
- Hub : **1** = Cœur, **2** = Cerveau, **3** = Yeux

## À faire
- Logo : quand l'image du logo existe, la mettre à la place du texte « Logo » (menu et écran de chargement).
- Textes : dans `Editor/IntroSceneBuilder.cs` (`IntroTitle`, `IntroText`), recréer la scène après modification.
  Le hub n'a volontairement pas de consigne : tout est expliqué avant, dans l'Intro.

## Fichiers
- `Scripts/IntroFlow.cs` — déroulé de l'intro (menu → chargement → n'importe quel bouton → hub)
- `Scripts/HubSelector.cs` — choix du thème dans le hub (tableaux XR, « Bientôt disponible », chargement)
- `Editor/IntroSceneBuilder.cs` — construit la scène Intro + ordre du build
- `Editor/HubSceneBuilder.cs` — construit la scène Hub (monde blanc, tableaux, étiquettes)
- `Models/Scene_menu.fbx` (+ `Models/Textures/`) — chevalets et tableaux (Blender)
- `Materials/Sol_blanc.mat` — sol du monde blanc
- `Sprites/Bouton_entrer.png` — fond du bouton (cyan + icône main)
- `Sprites/Manettes.png` — schéma des manettes (écran de chargement)
