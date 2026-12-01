# Intro (Linda) — menu, écran de chargement, monde blanc

Tout est dans ce dossier : la scène du cerveau (`Assets/Scenes/Cerveau.unity`, ex-`SampleScene`) n'est que renommée, pas modifiée.

## Ordre des scènes
**Intro → MondeBlanc → organe choisi** (`Cerveau`, plus tard `Coeur` et `Yeux`)

## Créer les scènes (hors mode Play)
- **Tools > Intro VR > Créer la scène MondeBlanc** → `Assets/Intro/Scenes/MondeBlanc.unity`
- **Tools > Intro VR > Créer la scène Intro** → `Assets/Intro/Scenes/Intro.unity`
- Les deux mettent à jour la liste des scènes du build : Intro → MondeBlanc → Cerveau.

## Déroulé
1. **Intro – menu** : nom du jeu (logo), « Bienvenue dans le corps humain ! », courte explication de l'expérience
   (espace blanc, trois tableaux, viser + gâchette), bouton **Entrer dans la simulation** dans le cadre.
2. **Intro – écran de chargement** : logo + schéma des manettes encadré. Le monde blanc se charge en arrière-plan
   (au moins 4 s), puis « Appuyez sur n'importe quel bouton pour continuer ».
3. **MondeBlanc** : le joueur apparaît à 7 m des trois tableaux (modèle `Models/Scene_menu.fbx`), de gauche à droite
   **Cœur**, **Cerveau**, **Yeux**. Un **tutoriel** (panneau qui suit le regard, en bas à gauche) se coche tout seul :
   1. *Se déplacer* — joystick gauche (validé après ~1,5 m)
   2. *Tourner* — joystick droit (validé après un cran de 45°)
   3. *Sélectionner* — gâchette sur le bouton « Appuyer ici »
   4. *Les textes* — A puis B (mêmes boutons que les textes du cerveau)
   5. *Choisir un organe* — grip (gâchette de saisie) sur un tableau
   « Passer le tutoriel » saute directement à l'étape 5. Une **poignée** sous le panneau (même `PanelGrabHandle` que
   dans le Cerveau, en sombre) permet de l'attraper pour le déplacer ; il garde ensuite cette place dans le champ de vision.
   Les tableaux restent **verrouillés** (« Terminez le tutoriel ») jusqu'à l'étape 5 ou « Passer le tutoriel ».
   Ensuite ils marchent avec le grip **et** la gâchette :
   - Cerveau → fondu au noir → scène `Cerveau` (`Assets/Scenes/Cerveau.unity`, scène d'Antoine)
   - Cœur / Yeux → « Bientôt disponible » (l'étiquette « sursaute »)

## Commandes (identiques dans la scène Cerveau)
| Commande | Action |
|---|---|
| Joystick gauche | se déplacer |
| Joystick droit (gauche / droite) | tourner de 45° |
| Gâchette (index) | appuyer sur les boutons des panneaux |
| Grip (gâchette de saisie) | attraper, bloc « Consommer », tableaux |
| A / B | texte suivant / cacher les textes |

## Ajouter la scène du cœur ou des yeux plus tard
1. Créer la scène, l'appeler **`Coeur`** ou **`Yeux`**.
2. L'ajouter dans **File > Build Profiles > Scene List**.
C'est tout : le tableau devient automatiquement cliquable (« Appuyez pour explorer »).
Pour un autre nom de scène : objet **Hub (choix)** → composant **HubSelector** → *Themes* → *Scene Name*.

## Test sans casque (vue Game)
- Cliquer une fois dans la vue Game
- Intro : **Entrée** = bouton du menu, puis **n'importe quelle touche** quand le chargement est terminé
- MondeBlanc : **1** = Cœur, **2** = Cerveau, **3** = Yeux · tutoriel : **N** = étape suivante, **Espace** = A, **B** = B

## À faire
- Logo : quand l'image du logo existe, la mettre à la place du texte « Logo » (menu et écran de chargement).
- Textes : dans `Editor/IntroSceneBuilder.cs` (`IntroTitle`, `IntroText`), recréer la scène après modification.
  Le monde blanc n'a volontairement pas de consigne : tout est expliqué avant, dans l'Intro.

## Fichiers
- `Scripts/IntroFlow.cs` — déroulé de l'intro (menu → chargement → n'importe quel bouton → MondeBlanc)
- `Scripts/HubTutorial.cs` — tutoriel du monde blanc (étapes qui se cochent)
- `Scripts/HubAmbience.cs` — musique d'ambiance calme du monde blanc (fondu à l'arrivée et au départ)
- `Editor/HubAmbienceGenerator.cs` — compose `Audio/Ambiance_monde_blanc.wav` (boucle de 60 s) ; **Tools > Intro VR > Recomposer la musique du monde blanc**
- `Scripts/HubSelector.cs` — choix du thème dans le monde blanc (tableaux XR, « Bientôt disponible », chargement)
- `Editor/IntroSceneBuilder.cs` — construit la scène Intro + ordre du build
- `Editor/HubSceneBuilder.cs` — construit la scène MondeBlanc (monde blanc, tableaux, étiquettes)
- `Models/Scene_menu.fbx` (+ `Models/Textures/`) — chevalets et tableaux (Blender)
- `Materials/Sol_blanc.mat` — sol du monde blanc
- `Sprites/Bouton_entrer.png` — fond du bouton (cyan + icône main)
- `Sprites/Manettes.png` — schéma des manettes (écran de chargement)
