# Coeur (Linda) — le THC et le cœur

Scène **`Coeur`** (`Scenes/Coeur.unity`), ouverte depuis le tableau « Cœur » du monde blanc.
Même fonctionnement que la scène Cerveau d'Antoine. `Assets/Brain/` et la scène Cerveau ne sont pas modifiés.

## Créer la scène
**Tools > Coeur VR > Créer la scène Coeur** (hors mode Play)
- copie depuis la scène Cerveau (sans la modifier) : état THC, panneau et séquence de textes, alerte,
  fondu, bloc « Consommer », jauge, post-process, lumière du joueur — placés par rapport au joueur
  comme dans le cerveau, références reconnectées automatiquement ;
- ajoute le cœur géant, son battement, le flux sanguin, les lumières, le scénario et les textes ;
- ajoute `Coeur` à la liste du build (après Cerveau) : le tableau « Cœur » devient cliquable.
→ Si Antoine modifie le panneau, le bloc ou l'alerte dans Cerveau, recréer la scène Coeur suffit pour les reprendre.

## Déroulé
1. Textes d'introduction (le cœur), le joueur est bloqué pendant la lecture (`IntroLock` d'Antoine).
2. **1re prise** (« Consommer », grip) : textes 49 mg, molécules de THC violettes qui se fixent sur le cœur,
   le cœur accélère (~70 → ~110 bpm). Comme dans le cerveau, le bloc est verrouillé pendant ces textes.
3. Prises suivantes jusqu'à **490 mg** : séquence ALERTE — tachycardie (≥ 160 bpm), troubles du rythme,
   manque d'oxygène (le cœur s'assombrit), chute de tension (l'écran s'assombrit), intoxication aiguë,
   puis **arrêt cardiaque** : fibrillation (le tracé devient chaotique), puis le cœur s'arrête net,
   le sang s'immobilise, ligne plate et son continu (« ASYSTOLIE »), avec un texte nuancé (« dans de rares cas »).
4. Fin de simulation → fondu → retour au **MondeBlanc**.

## Moniteur cardiaque
En bas à droite du champ de vision (suit le regard) : tracé ECG vert (ondes P, QRS, T), fréquence en bpm,
bip à chaque battement, alarmes TACHYCARDIE / ARYTHMIE / ASYSTOLIE.

## Entrer dans le cœur
Le cœur fait ~10 m et flotte, son centre à hauteur des yeux (sol invisible, on ne peut pas tomber).
On **marche simplement dedans** : la paroi ne bloque pas le joueur, et une copie retournée du modèle
(`Coeur (paroi interieure)`) montre le cœur de l'intérieur. Mêmes effets dedans et dehors :
- la paroi se contracte à chaque battement, la **lumière intérieure flambe en rouge** et un **jet de sang**
  traverse le cœur (de la pointe vers le haut) ;
- les **récepteurs CB1** (verts) sont sur la paroi : les molécules de THC s'y fixent, ils deviennent violets ;
- à l'arrêt cardiaque, plus de jet, la lumière baisse, le sang s'immobilise.
Le panneau de textes, la jauge et le bloc « Consommer » suivent le joueur (HeadUpPanel d'Antoine).

Le battement est **visible**, **audible** et **ressenti** (vibration des manettes). Pas de saut (comme dans le cerveau).

## Test sans casque (vue Game)
- **C** = consommer (+49 mg), **Espace** = texte suivant, **B** = cacher les textes

## Fichiers
- `Scripts/HeartBeat.cs` — battement : rythme selon le THC, contraction, lumières, son, vibration
- `Scripts/HeartScenario.cs` — scénario THC du cœur (textes 49 mg, séquence 490 mg, arrêt cardiaque, molécules, retour)
- `Scripts/HeartMonitor.cs`, `Scripts/EcgGraph.cs` — moniteur cardiaque (ECG, bpm, bip, ligne plate)
- `Scripts/HeartInterior.cs` — dedans : flash rouge, jet de sang, récepteurs CB1 sur la paroi
- `Editor/CoeurTexts.cs` — **tous les textes** (à modifier ici, puis recréer la scène)
- `Editor/CoeurSceneBuilder.cs` — construit la scène
- `Models/`, `Materials/` — modèle du cœur et matériaux · `CREDITS.md` — licence du modèle (CC BY-NC)

## Sources des textes
- Effets cardiovasculaires aigus du THC : tachycardie (+20 à 100 %, 2 à 3 h), vasodilatation,
  hypotension orthostatique, monoxyde de carbone de la fumée.
- Risque d'infarctus ×4,8 dans l'heure suivant la consommation : Mittleman et al., *Circulation*, 2001.
