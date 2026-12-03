# Menu BCD

Un menu Démarrer simple pour le PC de la BCD (Windows 8).

## Ce qu'il fait

- La **touche Windows** ouvre le menu à la place de l'écran à tuiles.
- Il affiche la liste des programmes installés, classés par dossier.
- Une **recherche** permet de taper quelques lettres puis Entrée (accents et majuscules ignorés).
- Il donne accès directement à **Documents**, **Images**, **Ordinateur** et au **Panneau de configuration**.
- Il propose **Éteindre / Redémarrer / Fermer la session**, avec une confirmation.
- À l'ouverture de session, il **affiche directement le bureau**.
- Les raccourcis Windows+E, Windows+D, Windows+L, etc. fonctionnent toujours.

Il n'utilise pas internet, n'écrit aucun fichier et ne modifie pas Windows.

## Installation

1. Copier le dossier `menu-bcd` sur le PC (par exemple avec une clé USB).
2. Double-cliquer sur `installer.bat`.
   - Le programme est **compilé sur le PC lui-même** à partir de `MenuBCD.cs`
     avec l'outil intégré à Windows (`csc.exe`). Aucun programme tout fait
     n'est téléchargé.
3. Facultatif : clic droit sur l'icône « Menu BCD » du bureau, puis
   « Épingler à la barre des tâches » pour avoir un bouton.

## Désinstallation

Double-cliquer sur `desinstaller.bat`.

## Fichiers

| Fichier | Rôle |
|---|---|
| `MenuBCD.cs` | Le code source complet et commenté (lisible avec le Bloc-notes) |
| `MenuBCD.ico` | L'icône du programme |
| `installer.bat` | Compile et installe dans `%LOCALAPPDATA%\MenuBCD`, ajoute le démarrage automatique |
| `desinstaller.bat` | Supprime tout |

## Limites

- Les applications « modernes » du Windows Store (tuiles) n'apparaissent pas.
  Les programmes classiques (bureau) apparaissent tous.
- Ce menu améliore le confort, **pas la sécurité** : Windows 8 ne reçoit plus
  de mises à jour, donc il vaut mieux limiter l'usage d'internet sur ce PC.
