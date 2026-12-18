# ArchiThèque

Logiciel de gestion de ressources d'architecture (familles Revit, blocs AutoCAD, images pour
Illustrator, logos).

> **Version 1.0.1** — indexation et actualisation automatique,
> galerie de vignettes, recherche et filtres, dossiers virtuels, fiche modifiable (tags, description,
> source / licence, favoris), version Revit d'origine, matériaux PBR, glisser-déposer et boutons
> « Charger dans Revit », « Insérer dans AutoCAD », « Placer dans Illustrator ». Français et anglais.

---

## 1. Installer

**Il faut** : Windows 10 ou 11 (64 bits), rien d'autre. Les boutons Revit, AutoCAD et Illustrator demandent
bien sûr que ces logiciels soient installés ; « Charger dans Revit » demande **Revit 2026 ou plus récent**.

1. Sur la page du projet, ouvrez **Releases** (à droite) et téléchargez `ArchiTheque-1.0.1-win-x64.zip`.
2. **Extrayez tout le .zip** : clic droit → « Extraire tout ».
3. Double-cliquez sur **`Installer ArchiThèque.cmd`**. Aucun droit administrateur n'est nécessaire. Si Revit est
   trouvé, l'installation propose d'ajouter le bouton « Charger dans Revit » : répondez `O` ou `N`.
4. Lancez ArchiThèque depuis le **menu Démarrer** ou le raccourci du **Bureau**.

**« Windows a protégé votre ordinateur » ou « Éditeur inconnu » ?** Ce message apparaît parce que le logiciel,
gratuit, n'a pas de signature payante. N'allez plus loin que si le .zip vient bien de la page Releases de ce
projet : « Informations complémentaires », puis « Exécuter quand même ».

Le programme est installé dans `%LOCALAPPDATA%\Programs\ArchiThèque`. Pour **mettre à jour** : fermez ArchiThèque
et installez la nouvelle version. Pour le **retirer** : `Desinstaller ArchiThèque.cmd` (vos données et votre
bibliothèque sont conservées).

## 2. Utiliser ArchiThèque

### Indexer un dossier

1. Cliquez sur **« Indexer un dossier… »** (en bas à gauche).
2. Choisissez le dossier **qui contient** `revit`, `bibliothèques autocad`, `illustrator` et `logo`
   (par exemple `ressources`), et non l'un de ces sous-dossiers : c'est le nom du dossier
   principal qui décide du logiciel.
3. Le rapport s'affiche : nombre de fichiers par logiciel, doublons, fichiers ignorés, fichiers
   introuvables. La galerie se met à jour.

### Utiliser la galerie

- **À gauche** : cliquez sur une section (Revit, AutoCAD, Illustrator, Logos, À classer) ou sur l'un
  de vos dossiers. Son contenu s'affiche, **y compris celui de ses sous-dossiers**. Pour ne voir que
  ses éléments directs : clic droit sur le dossier → « Masquer les sous-dossiers » (l'option
  n'apparaît que si le dossier en contient ; le choix est mémorisé pour chaque dossier, et
  « Afficher les sous-dossiers » le rétablit). Le nombre à côté du nom reste le total.
- **En haut** : tapez un mot pour chercher dans les noms et les emplacements (la recherche porte sur
  toute la section) ; le menu « Tous les types » filtre par type de fichier.
- **Au centre** : cliquez sur une vignette pour afficher sa fiche à droite ; double-cliquez pour ouvrir
  son dossier dans l'Explorateur. **Ctrl + clic** et **Maj + clic** sélectionnent plusieurs vignettes.
- **Retirer un élément d'une section** : bouton **« Retirer de Revit »** (ou d'AutoCAD, d'Illustrator…)
  dans sa fiche, au-dessus de « Supprimer ». L'élément quitte la section affichée à gauche mais reste
  dans les autres (par exemple un .dwg présent dans Revit et AutoCAD) ; **le fichier n'est pas touché**.
  Si c'était sa seule section, il va dans « À classer ». Une nouvelle indexation ne le remet pas. Le
  bouton n'apparaît pas dans « Favoris » et « Nouveautés » (choisissez d'abord la section).
- **Supprimer un élément** : bouton rouge **« Supprimer »** dans sa fiche, en bas des boutons.
  Après confirmation, l'élément est retiré d'ArchiThèque et **son fichier est envoyé dans la Corbeille
  de Windows** : en cas d'erreur, restaurez-le depuis la Corbeille puis relancez l'actualisation. Pour un
  matériau PBR, toutes ses images (couleur, relief, rugosité…) partent à la Corbeille ; la fenêtre de
  confirmation les liste.
- **Roue crantée ⚙** (en haut à droite) : thème (comme Windows, clair, sombre), langue (français,
  anglais — appliquée au prochain démarrage), taille des vignettes, emplacement des données, vidage du
  cache des vignettes.

### Ranger avec des dossiers virtuels

Les dossiers que vous créez dans ArchiThèque **n'existent que dans le logiciel** : vos vrais dossiers
sur le disque ne sont jamais créés, renommés, déplacés ni supprimés.

- **Créer un dossier** : clic droit sur une section ou un dossier → « Nouveau dossier… ».
- **Renommer / supprimer** : clic droit sur le dossier. Supprimer un dossier fait remonter son contenu
  dans le dossier parent : rien n'est perdu.
- **Ranger des éléments** : sélectionnez une ou plusieurs vignettes et glissez-les sur un dossier
  de l'arbre.
- **Changer de logiciel** : glissez des vignettes sur une autre section (par exemple de « À classer »
  vers « Revit ») ; un menu propose **« Déplacer ici »** ou **« Ajouter aussi ici »** (l'élément
  apparaît alors dans les deux logiciels, sans être dupliqué).

Relancer l'indexation ne défait jamais ces classements manuels.

### Insérer dans Revit, AutoCAD ou Illustrator (glisser-déposer)

Glissez une ou plusieurs vignettes directement dans le logiciel, comme depuis l'Explorateur Windows :

- **Revit** : déposez une famille (.rfa) dans une vue du projet ouvert ; elle est chargée, puis Revit
  propose de la placer.
- **AutoCAD** : déposez un .dwg **dans la zone de dessin** pour l'insérer comme bloc (le déposer sur la
  barre des onglets l'ouvrirait comme un nouveau dessin).
- **Illustrator** : déposez une image ou un .ai sur le document ouvert pour l'y placer.
- Pour un matériau PBR, c'est l'image « couleur » qui est envoyée.

Sécurité : ArchiThèque n'autorise que la **copie**. Déposer une vignette dans un dossier de l'Explorateur
crée une copie du fichier ; l'original n'est jamais déplacé.

Si rien ne se passe au dépôt, vérifiez que le logiciel n'a pas été lancé « en tant qu'administrateur » :
Windows bloque alors le glisser-déposer depuis un programme normal.

### Bouton « Charger dans Revit » (add-in Revit)

La fiche d'une famille (.rfa) propose un bouton **« Charger dans Revit »** : la famille est chargée dans
le projet ouvert, puis Revit lance son placement (comme la commande « Composant »). Si une famille du
même nom est déjà dans le projet, elle est réutilisée telle quelle (elle n'est pas écrasée).

Ce bouton a besoin d'un petit **add-in** installé dans Revit (une seule fois) :

1. **Fermez Revit.**
2. Double-cliquez sur **`Installer ArchiThèque.cmd`** (dossier extrait du .zip) et répondez `O` quand il propose
   d'ajouter le bouton « Charger dans Revit ».
3. **Lancez Revit.** Une fenêtre « Add-in non signé » apparaît pour « ArchiThèque » :
   cliquez sur **« Toujours charger »**.
4. Ouvrez un projet Revit, puis, dans ArchiThèque, cliquez sur une famille et sur
   **« Charger dans Revit »**. La fenêtre d'ArchiThèque se réduit dans la barre des tâches ; dans
   Revit, la famille suit la souris : cliquez pour la placer.

Fonctionne avec Revit 2026 (versions suivantes prévues, mais pas encore essayées) ; l'add-in est ajouté à
chaque version trouvée. Pour le retirer : fermez Revit et double-cliquez sur `Desinstaller l'add-in Revit.cmd`.

Si ArchiThèque indique « Revit ne répond pas » : vérifiez que Revit est ouvert, que l'add-in est
installé, et qu'il a bien été accepté au démarrage de Revit. Si plusieurs Revit sont ouverts, seul le
premier lancé reçoit les familles.

### Bouton « Insérer dans AutoCAD »

La fiche d'un dessin (.dwg) propose un bouton **« Insérer dans AutoCAD »**. **Rien à installer** :
ArchiThèque commande directement l'AutoCAD ouvert.

1. Ouvrez un dessin dans AutoCAD (version complète ; AutoCAD LT n'est pas compatible).
2. Dans ArchiThèque, cliquez sur un .dwg puis sur **« Insérer dans AutoCAD »**.
3. La fenêtre d'ArchiThèque se réduit dans la barre des tâches et AutoCAD passe au premier plan :
   **cliquez le point d'insertion**. Le bloc est inséré à l'échelle 1,
   sans rotation.

Si un bloc du même nom existe déjà dans le dessin, il est réutilisé tel quel (pas de redéfinition).
Messages possibles : « AutoCAD est occupé » (terminez la commande en cours avec Échap), « Ouvrez d'abord
un dessin », « AutoCAD n'est pas ouvert » (ou il a été lancé en tant qu'administrateur).

Juste en dessous, **« Ouvrir dans AutoCAD »** ouvre le .dwg lui-même dans un **nouvel onglet** d'AutoCAD,
pour le consulter ou le modifier (ouverture normale : un enregistrement modifie le fichier de la
bibliothèque). S'il est déjà ouvert, son onglet est simplement affiché. Si AutoCAD est fermé, ArchiThèque
le lance avec le dessin. La fenêtre d'ArchiThèque se réduit, comme pour l'insertion. Aucun message
n'est affiché sous ces deux boutons.

### Bouton « Placer dans Illustrator »

La fiche d'une image (.jpg, .png, .tif, .psd, .svg…) ou d'un fichier .ai propose un bouton
**« Placer dans Illustrator »**. **Rien à installer** : ArchiThèque commande directement l'Illustrator
ouvert (2019 et versions suivantes).

1. Ouvrez un document dans Illustrator.
2. Dans ArchiThèque, cliquez sur une image puis sur **« Placer dans Illustrator »**.
3. L'image apparaît **au centre de la vue** ; Illustrator passe au premier plan.

Dans **⚙ Paramètres → Illustrator**, choisissez si les images sont placées **en lien** (par défaut :
document léger, image mise à jour si le fichier change) ou **incorporées** (document autonome).
Si Illustrator refuse, vérifiez qu'aucune boîte de dialogue n'y est ouverte et que le calque actif
n'est pas verrouillé.

### Tags, description, source / licence, favoris

Cliquez sur une vignette : la fiche à droite montre l'image, le nom, le bouton d'insertion, le bouton
des favoris et le bouton « Ouvrir l'emplacement ». Les autres informations (nom du fichier, description,
type, taille, version…) sont dans la section **Paramètres**, en bas de la fiche : cliquez dessus
pour la déplier. Tout se modifie directement, sans bouton « Enregistrer ».

- **Nom** : **double-clic** sur le nom en haut de la fiche (ou clic droit sur une vignette → « Renommer… »).
  Seul ArchiThèque retient ce nom : **le fichier sur le disque garde le sien**, et Revit, AutoCAD et
  Illustrator continuent d'utiliser le nom du fichier. « Rétablir le nom du fichier » (dans Paramètres)
  reprend le nom d'origine. La recherche trouve les deux noms.
- **Description** (dans Paramètres) : tapez le texte, il est enregistré dès que vous cliquez ailleurs.
- **Tags** et **Source / licence** : ils ne se modifient plus depuis la fiche d'un seul élément, seulement
  en sélectionnant plusieurs éléments (voir ci-dessous). Les tags déjà posés restent cherchables.
- **Favoris** : bouton « Ajouter aux favoris » (une étoile apparaît sur la vignette), ou glissez des
  vignettes sur **★ Favoris** en haut de l'arbre.
- **Récemment utilisés** (en haut de l'arbre, sous Favoris) : les 30 derniers éléments insérés dans
  Revit, AutoCAD ou Illustrator (boutons ou glisser-déposer), ouverts avec « Ouvrir dans AutoCAD » ou
  avec « Ouvrir l'emplacement » (bouton ou double-clic sur une vignette), du plus récent au plus ancien.
  Retenu après fermeture.
- **Plusieurs éléments à la fois** : sélectionnez-les (Ctrl + clic, Maj + clic) ; la fiche permet alors
  d'ajouter un tag, une source ou de les mettre en favoris pour tous en une fois.

La recherche porte aussi sur les tags et les descriptions.

### Version Revit et matériaux PBR

- La fiche d'une famille indique sa **version Revit d'origine**, lue dans le fichier sans ouvrir Revit
  (« ≈ 2008 » pour les très anciennes familles, où elle est déduite). Une famille plus récente que votre
  Revit est signalée par un **« ! » orange** : elle ne pourra pas être ouverte.
- Les textures d'un même matériau (`chene_diffuse.jpg`, `chene_normal.jpg`, `chene_roughness.jpg`…)
  sont regroupées en **une seule vignette** marquée « PBR » ; la fiche liste toutes ses maps.

### Actualisation automatique et « Nouveautés »

- Chaque dossier indexé devient un **dossier suivi** : ArchiThèque le revérifie à chaque ouverture,
  en arrière-plan, et le bouton **⟳** (à côté de « Indexer un dossier… ») le fait à la demande.
- Les fichiers arrivés depuis la précédente ouverture apparaissent dans **Nouveautés**, en haut de l'arbre,
  tout en étant déjà rangés dans leur logiciel. Ils y restent jusqu'à la prochaine ouverture d'ArchiThèque,
  même si vous les rangez entre-temps.
- En haut de l'arbre, on trouve dans l'ordre : Favoris, Récemment utilisés, Nouveautés et **À classer**,
  puis un petit espace avant les sections Revit, AutoCAD…
- La liste des dossiers suivis est dans **⚙ Paramètres**, où l'on peut cesser d'en suivre un.

Les vignettes viennent de la miniature enregistrée dans le fichier (.rfa, .rvt, .dwg), de l'image
elle-même (.jpg, .png…) ou de l'Explorateur Windows (.psd, .ai…). Si aucune n'existe, une icône
avec l'extension s'affiche. Elles sont gardées en cache pour un affichage rapide.

L'indexation **lit** les fichiers sans jamais les déplacer, les renommer ni les modifier. Vous pouvez la
relancer autant de fois que vous voulez : seuls les nouveautés et les changements sont pris en compte.

### Télécharger depuis BiblioCAD, BIMobject, dwgfree ou Skalgubbar

1. Bouton **globe**, en haut à droite : la liste des sites s'affiche en dessous (**BiblioCAD**,
   **BIMobject**, **dwgfree**, **Skalgubbar**). Chaque site s'ouvre dans sa propre fenêtre ; rechoisir un site déjà ouvert ramène sa
   fenêtre devant. Les connexions sont gardées d'une ouverture à l'autre. (dwgfree peut afficher une
   vérification anti-robots : c'est à vous de la passer.)
2. Téléchargez un élément comme d'habitude. Un **.zip** est ouvert automatiquement et seuls les fichiers
   qu'ArchiThèque sait afficher (.rfa, .dwg, images…) sont gardés.
3. La fenêtre **« Ranger les fichiers téléchargés »** propose un dossier pour chaque fichier selon son type
   (.rfa → `revit`, .dwg → `bibliothèques autocad`, images → `illustrator`). Gardez la proposition,
   choisissez un autre dossier avec « Changer… », ou décochez un fichier pour ne pas le garder.
4. **Ranger** : les fichiers sont copiés et apparaissent aussitôt dans la galerie (et dans « Nouveautés »).

**Glisser des fichiers dans ArchiThèque** : depuis l'Explorateur, le Bureau ou le dossier Téléchargements,
faites glisser un ou plusieurs fichiers, un `.zip` ou même un dossier **n'importe où dans la fenêtre
principale** (arbre, galerie, fiche…). Pendant le glisser, la fenêtre se voile avec un cadre en
pointillés et le message « Déposez pour ajouter à ArchiThèque ». Seuls les fichiers compatibles sont gardés (.rfa, .dwg, images…) ;
un `.zip` est ouvert, et les fichiers parasites des Mac (`__MACOSX`, `._…`) sont ignorés. La même fenêtre
**« Ranger »** que pour les téléchargements s'ouvre ; après « Ranger », des **copies** sont placées dans la
bibliothèque et apparaissent dans « Nouveautés » (et « À classer » si besoin). Vos fichiers d'origine
restent où ils sont. Un fichier qui fait déjà partie d'une bibliothèque suivie n'est pas recopié.

**Logos des logiciels** : dans la liste du bouton globe, de petits logos à droite du nom indiquent pour
quels logiciels le site est utile (Revit, AutoCAD, Illustrator ; un site peut en avoir plusieurs). Ils se
règlent dans **⚙ Paramètres** : chaque site a sa section dépliable, avec en haut trois cases à cocher
(enregistrées aussitôt). Au départ : BiblioCAD → Revit et AutoCAD, BIMobject → Revit, dwgfree → AutoCAD,
Skalgubbar → Illustrator. Les logos sont les icônes des logiciels installés sur ce PC ; pour un logiciel
absent, un petit carré coloré avec ses initiales (R, A, Ai) le remplace.

**Ajouter vos propres sites** : dans **⚙ Paramètres**, en bas du cadre « Sites de ressources », cliquez sur **« Ajouter un site »**,
tapez un nom et une adresse (par exemple `www.exemple.com`, « https:// » est ajouté s'il manque), puis
**Ajouter** (ou Entrée). Le site apparaît dans le menu du bouton globe et sa section s'ouvre pour cocher
ses logiciels ; « Supprimer ce site » le retire de la liste (vos fichiers ne sont pas touchés). Une fois
connecté à un site, la connexion est gardée d'une ouverture à l'autre.
Chaque site, fourni ou ajouté, a aussi une case **« Afficher dans le menu du bouton globe »** : décochez-la
pour masquer un site que vous n'utilisez pas.

**Comptes des autres sites** (dwgfree, Skalgubbar, sites ajoutés) : chaque site a aussi sa liste de comptes dans
sa section des Paramètres. Quand sa page de connexion s'affiche, ArchiThèque remplit l'identifiant et le mot de
passe ; **c'est vous qui cliquez** sur le bouton de connexion du site. Les champs ne sont remplis que sur le domaine du
site et en connexion sécurisée (https) : si le site vous envoie vous connecter ailleurs (par exemple avec Google),
tapez vos identifiants vous-même. Supprimer un site ajouté efface aussi ses comptes.

**Connexion automatique à BiblioCAD et BIMobject** : dans **⚙ Paramètres**, dépliez **BiblioCAD** ou
**BIMobject** ; la liste des comptes est sous les cases des logiciels (chaque site a la sienne). Chaque compte est
sur une ligne (bouton rond, e-mail, mot de passe caché — l'œil l'affiche —, corbeille) ; **« Ajouter un
compte »** en crée un. Un compte est enregistré dès que l'e-mail et le mot de passe sont remplis. Le
bouton rond coché désigne le compte utilisé ; ce choix est gardé après la fermeture d'ArchiThèque.
À l'ouverture du site, si vous n'êtes pas connecté, ArchiThèque remplit la page de connexion du site et
vous connecte (une seule tentative par ouverture). Pour changer de compte alors que vous êtes
connecté, déconnectez-vous d'abord sur le site. Les comptes sont gardés, chiffrés, dans le coffre de
Windows (*Panneau de configuration → Gestionnaire d'identification*, entrées « ArchiThèque:BiblioCAD:… »
et « ArchiThèque:BIMobject:… ») et chacun n'est envoyé qu'à son site (bibliocad.com ; bimobject.com et sa
page de connexion accounts.bim.com).

**Bloqueur de publicités** : téléchargez le fichier « uBOLite_….edge.zip » sur la page officielle de
uBlock Origin Lite (https://github.com/uBlockOrigin/uBOL-home/releases/latest), puis dans
**⚙ Paramètres → Bloqueur de publicités**, cliquez sur « Sélectionner un fichier .zip ». Le bloqueur
s'applique aux fenêtres de sites ouvertes ensuite ; **Retirer** l'enlève (après confirmation).

Un fichier existant n'est jamais écrasé (la copie s'appelle « nom (2) »). Le dossier choisi doit être
dans une bibliothèque suivie, sinon ArchiThèque ne pourrait pas l'afficher. Cette fonction utilise le
composant Microsoft Edge WebView2, déjà présent dans Windows 11.

### Où sont enregistrées les données ?

Dans `%LOCALAPPDATA%\ArchiThèque\` (dossier caché de Windows) :
`architheque.db` (la base), `parametres.json` (vos réglages), `vignettes\` (le cache), `WebView2\`
(les connexions aux sites), `extensions\` (le bloqueur de publicités) et `telechargements\`
(dossier provisoire, vidé après chaque rangement).
Le bouton **« Ouvrir le dossier »** des Paramètres l'ouvre directement. Supprimer ces fichiers remet
ArchiThèque à zéro, sans aucun effet sur vos ressources.

### Rechercher des fichiers sur l'ordinateur

**⚙ Paramètres → Dossiers suivis → « Rechercher des fichiers sur l'ordinateur… »** cherche les fichiers Revit (.rfa, .rvt,
.adsklib) et AutoCAD (.dwg) sur les disques que vous cochez. Les dossiers de Windows, des programmes, les dossiers
cachés et vos dossiers déjà suivis sont laissés de côté. Vous pouvez arrêter à tout moment ; la recherche ne modifie rien.

Ne sont pas affichés non plus, seulement comptés : les fichiers **déjà dans ArchiThèque** (reconnus à leur contenu, même
renommés) et ceux **fournis avec Revit et AutoCAD** (familles, matériaux, exemples), reconnus au nom et à la taille
d'après les logiciels Autodesk installés sur ce PC. Une famille d'Autodesk que vous avez modifiée reste affichée.

Les résultats sont groupés par dossier : cochez un dossier entier ou des fichiers, vérifiez où iront les fichiers Revit
et AutoCAD (« Changer… »), puis cliquez sur **« Copier dans ma bibliothèque »**. Vous choisissez aussi le sort des originaux :

- **Conserver les fichiers originaux** (réglage de départ) : ils restent où ils sont ;
- **Envoyer les originaux à la Corbeille après la copie** : une confirmation est demandée, et chaque original n'est
  supprimé qu'après vérification de sa copie. Un projet qui utilisait ce fichier à son ancien emplacement (référence
  externe AutoCAD, lien Revit) ne le retrouvera plus. Sur une clé USB ou un disque réseau, sans Corbeille, il est conservé.

### Doublons

**⚙ Paramètres → Données → « Rechercher les doublons… »** ouvre une fenêtre qui liste les fichiers au
contenu **strictement identique** (même s'ils ont des noms différents), un cadre par groupe, les plus
lourds d'abord. Dans chaque groupe, cochez le fichier à garder (ArchiThèque coche d'office le favori, ou
celui rangé dans le plus de sections), puis **« Garder celui-ci »**. Après confirmation, les autres vont
à la **Corbeille de Windows** (récupérables), et leurs sections, favori, tags, description et source
sont reportés sur celui gardé. Les matériaux PBR ne sont pas listés (leurs maps vont ensemble).

### Sauvegarder et restaurer

**⚙ Paramètres → Sauvegarde** :
- **« Sauvegarder… »** crée un fichier `.zip` à l'endroit de votre choix (par exemple une clé USB ou
  un dossier synchronisé), avec la base (classement, dossiers virtuels, favoris, tags, noms) et les
  réglages (dont les sites ajoutés). **Vos fichiers de ressources ne sont pas dedans**, ni les mots de
  passe des sites (ils restent dans le coffre de Windows).
- **« Restaurer… »** relit une sauvegarde. ArchiThèque redémarre ; juste avant, l'état actuel est gardé
  dans `sauvegardes\avant-restauration-….zip` (dossier des données), lui-même restaurable de la même façon.
  Sur un autre PC, vos ressources doivent se trouver aux mêmes emplacements pour être retrouvées.
  Une sauvegarde abîmée est refusée et rien ne change. Ne restaurez qu'une sauvegarde faite par vous ou
  par une personne de confiance.

### Partager des éléments

**⚙ Paramètres → Sauvegarde → « Partager des éléments… »** ouvre une fenêtre avec l'arbre (sections et
dossiers) et une case devant chaque ligne ; le nombre entre parenthèses indique les éléments rangés
directement à cet endroit. Cocher une ligne coche aussi tout ce qu'elle contient ; « Tout cocher » prend
tout. **« Partager… »** crée un `.zip` contenant des **copies** des fichiers, rangées comme dans l'arbre
(`Revit\Portes\…`), avec les images des matériaux PBR et une fiche `architheque-partage.json` (noms,
tags, descriptions, source). Le `.zip` s'ouvre sans ArchiThèque ; vos fichiers d'origine ne sont pas touchés.

### Protections

- **Suppression** : seuls les fichiers situés dans vos dossiers suivis peuvent partir à la Corbeille. Pour un
  élément dont le dossier n'est plus suivi, ArchiThèque refuse et affiche l'emplacement du fichier.
- **Fichiers .zip** : un `.zip` anormal (plus de 10 Go une fois ouvert, plus de 20 000 fichiers, ou plus gros que
  la place libre du disque) est refusé avant d'être ouvert.
- **Sites** : vos identifiants ne sont remplis que sur la page du site prévu, en connexion sécurisée (https). Les
  demandes des sites (position, caméra, micro, notifications…) sont refusées d'office.
- **Revit** : l'add-in n'accepte que des familles `.rfa`, envoyées depuis votre session Windows.

## 3. Pour les développeurs

Il faut le SDK .NET 8, et Revit installé pour compiler l'add-in :

```powershell
winget install --id Microsoft.DotNet.SDK.8 -e
```

Lancer la version de travail :

```powershell
dotnet run --project src/App
```

Lancer les tests (le message doit se terminer par **« Réussi »** ou « Passed ») :

```powershell
dotnet test tests
```

Dans `scripts` : `Installer ArchiThèque.cmd` et `Installer l'add-in Revit.cmd` compilent et installent sur ce PC ;
`creer-version-publique.ps1` fabrique le paquet à partager dans `publication\`.

```
├─ README.md             ce fichier
├─ LICENSE               licence MIT
├─ licences\             licences des composants utilisés
├─ ArchiTheque.sln       « solution » regroupant tous les projets
├─ scripts\              installation, désinstallation, fabrication du paquet
│  └─ paquet\            fichiers placés dans le paquet à partager
├─ src\
│  ├─ Core\              cœur : base de données, indexation, vignettes, textes
│  ├─ App\               application de bureau (fenêtres)
│  └─ Revit\             add-in Revit (bouton « Charger dans Revit »)
└─ tests\                tests automatiques
```

AutoCAD et Illustrator sont pilotés directement depuis l'application (`src\App\Services`), sans add-in.

## 4. Licence

ArchiThèque est un logiciel libre sous [licence MIT](LICENSE), fourni sans garantie. Les licences des composants
utilisés sont dans [licences](licences/COMPOSANTS.md).

Projet indépendant, sans lien avec Autodesk, Adobe, Microsoft ni les sites de ressources cités. Revit et AutoCAD
sont des marques d'Autodesk ; Illustrator est une marque d'Adobe. Les fichiers téléchargés sur les sites de
ressources restent soumis aux conditions de ces sites.
