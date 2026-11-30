# Intro (Linda) — menu, écran de chargement, transition vers le cerveau

Tout est dans ce dossier : la scène du cerveau (`Assets/Scenes/SampleScene.unity`) n'est pas modifiée.

## Créer la scène
Menu **Tools > Intro VR > Créer la scène Intro** (hors mode Play)
→ crée `Assets/Intro/Scenes/Intro.unity` et la met en 1re position dans la liste des scènes du build (avant SampleScene).

## Déroulé
1. **Menu** : nom du jeu (logo), « Bienvenue dans votre cerveau ! », texte d'intro, bouton **Entrer dans la simulation**
2. **Écran de chargement** : logo + schéma des manettes (avec les légendes des commandes).
   SampleScene se charge en arrière-plan (au moins 4 s, réglable : `IntroFlow > Min Loading Time`).
   Une fois prête : « Appuyez sur n'importe quel bouton pour continuer ».
3. N'importe quel bouton (manette, clavier, souris) → particules qui accélèrent + fondu au noir → **SampleScene**

## Test sans casque (vue Game)
- Cliquer une fois dans la vue Game
- **Entrée** : bouton du menu
- puis **n'importe quelle touche** quand le chargement est terminé

## Design des cadres
Même construction que les panneaux de texte d'Antoine (`Assets/Brain/Editor/BrainGeneratorWindow.cs`) :
fond noir transparent, halo cyan, bordure cyan, titre en gras + texte en Inter, alignés à gauche.

## À faire
- Logo : quand l'image du logo existe, la mettre à la place du texte « Logo » (dans le menu et l'écran de chargement).
- Les textes et commandes sont dans `Editor/IntroSceneBuilder.cs` (recréer la scène après modification)
  ou directement dans la scène.

## Fichiers
- `Scripts/IntroFlow.cs` — déroulé (menu → chargement → n'importe quel bouton → cerveau)
- `Editor/IntroSceneBuilder.cs` — construit la scène (menu Tools > Intro VR)
- `Sprites/Bouton_entrer.png` — fond du bouton (cyan + icône main)
- `Sprites/Manettes.png` — schéma des manettes (écran de chargement)
