# KingFight AutoClick

L'autoclick **officiel** du serveur Minecraft **KingFight** (`play.kingfight.fr`), pour Windows.

Tiens le clic gauche : il clique tout seul, à une vitesse fixe, **seulement** :
- sur les cases de ta barre que tu as choisies (ton épée, par exemple : pas tes soins) ;
- quand tu es en jeu (pas dans l'inventaire, le chat ou un menu) ;
- quand tu es connecté à KingFight avec Lunar Client. Sur un autre serveur, il ne fait rien.

Le code est ouvert pour que chacun puisse vérifier ce qu'il fait : pas besoin d'installer un logiciel inconnu.

## Télécharger
- Sur le site : https://www.kingfight.fr (page « AutoClick officiel » du wiki)
- Ou dans les [versions de ce dépôt](../../releases) (fichier `KingFightAutoClick.exe`)

Un seul fichier, rien à installer : il marche sur Windows 10 et 11 (il utilise le .NET Framework déjà présent dans Windows).
Pas besoin d'être administrateur.

Au premier lancement, Windows peut afficher « Windows a protégé votre ordinateur » : c'est normal pour un programme récent
qui n'a pas encore de réputation. Clique sur « Informations complémentaires » puis « Exécuter quand même ».
Pour vérifier que ton fichier est bien l'officiel, compare son empreinte SHA-256 (PowerShell : `Get-FileHash KingFightAutoClick.exe`)
avec celle donnée dans la version.

## Utilisation
1. Lance `KingFightAutoClick.exe` et choisis une ou plusieurs cases (1 à 9) : un clic l'allume, un autre l'éteint.
2. Lance Lunar Client et connecte-toi à `play.kingfight.fr`.
3. En jeu, sur une de ces cases, tiens le clic gauche.

- **Bouton « Toutes »** : les 9 cases d'un coup, comme un autoclick normal. L'autoclick ne dépend plus de la case en main :
  pratique si tes cases sont sur les boutons de ta souris et que le logiciel se trompe de case. Un autre clic revient à ton choix.
- **Touche marche/arrêt** : Inser par défaut, à changer dans la fenêtre (une touche du clavier, la molette ou un bouton de côté
  de la souris). Elle ne marche que quand Lunar est devant.
- **Changer de case en tenant le clic** : les clics s'arrêtent et le jeu voit le bouton tenu, comme sans logiciel (pour casser
  un bloc à la pioche). En revenant sur une case choisie, ça reprend.
- **Petit repère** en bas à droite du jeu : « AutoClick ● actif » sur une case choisie, sinon la case que le logiciel croit en main.
  S'il se trompe (en changeant de serveur, le jeu peut te remettre sur une autre case), appuie sur la touche de ta case.

## Ce qu'il fait, exactement
- Il suit la case en main comme le jeu : touches de la barre (lues dans `options.txt` de Lunar, donc tes touches à toi), molette,
  boutons de souris. **Il ne lit rien dans la mémoire du jeu** et ne modifie pas le jeu.
- Pour savoir que tu es sur KingFight, il lit **une seule sorte de ligne** du journal de Lunar
  (`%USERPROFILE%\.lunarclient\profiles\…\logs\latest.log`) : « Connecting to play.kingfight.fr, 25565 ». Il ne lit pas le chat.
  Il vérifie ensuite, dans la liste des connexions de Windows (comme `netstat`), que le jeu est encore connecté.
- Il voit que tu es en jeu parce que Minecraft rend alors le curseur de la souris transparent ; dans un menu, la flèche revient.
- Les clics passent par Windows (`SendInput`), comme un vrai clic.
- **Rien n'est envoyé sur Internet.** Réglages et journal : `%APPDATA%\KingFightAutoClick\`.
- Aide en cas de souci : `KingFightAutoClick.exe --diagnostic` écrit dans ce dossier ce que le logiciel voit (Lunar, serveur, touches).

## Compiler soi-même
Aucun outil à installer : le compilateur C# fourni avec Windows suffit.
```
powershell -ExecutionPolicy Bypass -File build.ps1            # build\KingFightAutoClick.exe
powershell -ExecutionPolicy Bypass -File build.ps1 -Essais    # build\Essais.exe : essais automatiques
build\Essais.exe [options.txt de Lunar] [un journal .log.gz de Lunar]
```
Les essais ne bougent pas la souris et ne cliquent pas pour de vrai : horloge simulée, curseurs créés en mémoire, connexion locale.

## Fichiers
| Fichier | Rôle |
|---|---|
| `src/Moteur.cs` | quand appuyer et relâcher (sans Windows, testé avec une fausse horloge) |
| `src/Executeur.cs` | le fil des clics, à l'heure exacte |
| `src/Crochets.cs` | crochets souris et clavier de Windows |
| `src/Etat.cs` | Lunar devant ? en jeu ? connecté à KingFight ? |
| `src/Barre.cs` | case en main, touches de la barre |
| `src/Cases.cs` | cases choisies |
| `src/JournalLunar.cs`, `src/Connexion.cs`, `src/Curseur.cs` | serveur, connexion, curseur |
| `src/Bascule.cs` | touche marche/arrêt |
| `src/Fenetres.cs` | la fenêtre et le repère |

## Limites connues
- Un changement de case fait par le serveur n'est vu qu'à la prochaine touche ou molette.
- Un mod qui utilise la molette pour autre chose (zoom) décale la case suivie : appuie sur la touche de ta case.
- Si le logiciel de ta souris transforme un bouton en touche, le changement de case peut ne pas être vu : choisis « Toutes ».
- Boutons de la souris inversés dans Windows (gauchers) : pas géré.
- Si le jeu est lancé en administrateur, le logiciel doit l'être aussi (sinon Windows bloque ses clics).

## Licence
MIT, voir [LICENSE](LICENSE). Ce logiciel n'est utile que sur KingFight et n'est pas lié à Mojang, Microsoft ou Lunar Client.
