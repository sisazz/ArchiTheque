using System.Globalization;

namespace ArchiTheque.Core;

/// <summary>Langue de l'interface.</summary>
public enum LangueChoisie
{
    Francais,
    Anglais,
}

/// <summary>
/// Tous les textes affichés par ArchiThèque, en français et en anglais (décision 18).
/// Chaque texte a une clé ; les deux traductions sont côte à côte pour ne jamais en oublier une.
/// La langue est choisie au démarrage (décision J2b-5).
/// </summary>
public static class Textes
{
    /// <summary>Langue actuellement utilisée.</summary>
    public static LangueChoisie Langue { get; set; } = LangueChoisie.Francais;

    /// <summary>Culture correspondante (formats de nombres et de dates).</summary>
    public static CultureInfo Culture => CultureInfo.GetCultureInfo(Langue == LangueChoisie.Anglais ? "en-GB" : "fr-FR");

    /// <summary>Renvoie le texte d'une clé, éventuellement complété par des valeurs ({0}, {1}…).</summary>
    public static string T(string cle, params object?[] valeurs)
    {
        if (!Table.TryGetValue(cle, out var traductions))
            return cle; // clé inconnue : on l'affiche telle quelle pour la repérer facilement
        var texte = Langue == LangueChoisie.Anglais ? traductions.En : traductions.Fr;
        return valeurs.Length == 0 ? texte : string.Format(Culture, texte, valeurs);
    }

    /// <summary>Taille de fichier lisible : « 1,4 Mo » ou « 230 Ko » (« MB » / « KB » en anglais).</summary>
    public static string Taille(long octets) =>
        octets >= 1024 * 1024
            ? T("Taille.Mo", octets / 1024d / 1024d)
            : T("Taille.Ko", Math.Max(1, octets / 1024));

    /// <summary>Toutes les clés connues (utilisé par les tests).</summary>
    public static IEnumerable<string> Cles => Table.Keys;

    private static readonly Dictionary<string, (string Fr, string En)> Table = new()
    {
        // --- Sections ---
        ["Section.Revit"] = ("Revit", "Revit"),
        ["Section.AutoCAD"] = ("AutoCAD", "AutoCAD"),
        ["Section.Illustrator"] = ("Illustrator", "Illustrator"),
        ["Section.Logos"] = ("Logos", "Logos"),
        ["Section.AClasser"] = ("À classer", "To sort"),

        // --- Erreurs ---
        ["Erreur.DossierIntrouvable"] = ("Ce dossier n'existe plus.", "This folder no longer exists."),
        ["Erreur.NomVide"] = ("Le nom ne peut pas être vide.", "The name cannot be empty."),
        ["Erreur.NomPris"] = ("Un dossier « {0} » existe déjà à cet endroit.", "A folder named \"{0}\" already exists here."),
        ["Erreur.DossierInexistant"] = ("Le dossier « {0} » n'existe pas.", "The folder \"{0}\" does not exist."),

        // --- Tailles ---
        ["Taille.Mo"] = ("{0:0.0} Mo", "{0:0.0} MB"),
        ["Taille.Ko"] = ("{0} Ko", "{0} KB"),

        // --- Rapport d'indexation ---
        ["Rapport.FenetreTitre"] = ("Rapport d'indexation", "Indexing report"),
        ["Rapport.Titre"] = ("RAPPORT D'INDEXATION — {0}", "INDEXING REPORT — {0}"),
        ["Rapport.Dossier"] = ("Dossier : {0}", "Folder: {0}"),
        ["Rapport.Duree"] = ("Durée : {0:0.0} s", "Duration: {0:0.0} s"),
        ["Rapport.Analyses"] = ("Fichiers analysés : {0}", "Files scanned: {0}"),
        ["Rapport.Indexes"] = ("  • indexés : {0}  (nouveaux : {1}, modifiés : {2}, inchangés : {3})",
                               "  • indexed: {0}  (new: {1}, modified: {2}, unchanged: {3})"),
        ["Rapport.Ignores"] = ("  • ignorés : {0}", "  • skipped: {0}"),
        ["Rapport.Reclasses"] = ("  • reclassés : {0}  (indexés auparavant depuis un sous-dossier)",
                                 "  • reclassified: {0}  (previously indexed from a subfolder)"),
        ["Rapport.Illisibles"] = ("  • illisibles : {0}", "  • unreadable: {0}"),
        ["Rapport.Repartition"] = ("RÉPARTITION PAR SECTION", "BREAKDOWN BY SECTION"),
        ["Rapport.NoteDwg"] = ("(un .dwg du dossier Revit compte dans Revit ET dans AutoCAD, sans être dupliqué)",
                               "(a .dwg in the Revit folder counts in Revit AND AutoCAD, without being duplicated)"),
        ["Rapport.Doublons"] = ("DOUBLONS (contenu identique) : {0} groupe(s)", "DUPLICATES (identical content): {0} group(s)"),
        ["Rapport.GroupeDoublons"] = ("  — {0} fichiers identiques ({1} chacun) :", "  — {0} identical files ({1} each):"),
        ["Rapport.Introuvables"] = ("INTROUVABLES (indexés auparavant, absents aujourd'hui) : {0}",
                                    "MISSING (previously indexed, now absent): {0}"),
        ["Rapport.IgnoresTitre"] = ("IGNORÉS : {0}", "SKIPPED: {0}"),
        ["Rapport.FichiersIllisibles"] = ("FICHIERS ILLISIBLES : {0}", "UNREADABLE FILES: {0}"),
        ["Motif.TypeIgnore"] = ("Types ignorés (.bak, .txt)", "Skipped types (.bak, .txt)"),
        ["Motif.Sauvegarde"] = ("Copies de sauvegarde Revit (le fichier principal existe)",
                                "Revit backup copies (the main file exists)"),
        ["Motif.NonPrisEnCharge"] = ("Types non pris en charge", "Unsupported types"),

        // --- Fenêtre principale ---
        ["App.Recherche"] = ("Rechercher par nom ou emplacement…", "Search by name or location…"),
        ["App.FiltreType"] = ("Filtrer par type de fichier", "Filter by file type"),
        ["App.Parametres"] = ("Paramètres", "Settings"),

        // Navigateur BiblioCAD et rangement des fichiers téléchargés
        ["App.SitesWeb"] = ("Sites de ressources (BiblioCAD, BIMobject…) : télécharger directement dans ArchiThèque", "Resource sites (BiblioCAD, BIMobject…): download straight into ArchiThèque"),
        ["Param.Email"] = ("E-mail ou identifiant", "E-mail or username"),
        ["Param.MotDePasse"] = ("Mot de passe", "Password"),
        ["Param.AucunIdentifiant"] = ("Aucun compte enregistré : vous vous connectez vous-même sur le site.", "No account saved: you sign in yourself on the site."),
        ["Param.ComptesSiteRemplis"] = ("Comptes (la page de connexion du site est remplie, vous validez) :", "Accounts (the site's sign-in page is filled in, you confirm):"),
        ["Pub.Titre"] = ("Bloqueur de publicités", "Ad blocker"),
        ["Pub.Choisir"] = ("Sélectionner un fichier .zip", "Select a .zip file"),
        ["Pub.Retirer"] = ("Retirer", "Remove"),
        ["Pub.ConfirmTitre"] = ("Retirer le bloqueur de publicités", "Remove the ad blocker"),
        ["Pub.Confirm"] = ("Retirer le bloqueur « {0} » ?\n\nLes publicités réapparaîtront dans les sites ouverts depuis ArchiThèque. Le fichier .zip téléchargé n'est pas touché.",
            "Remove the ad blocker “{0}”?\n\nAds will show again on sites opened from ArchiThèque. The downloaded .zip file is not touched."),
        ["Pub.PasUneExtension"] = ("Ce fichier .zip ne contient pas d'extension de navigateur (manifest.json introuvable).", "This .zip file contains no browser extension (manifest.json not found)."),
        ["Pub.ErreurChargement"] = ("Le bloqueur de publicités n'a pas pu être chargé : {0}", "The ad blocker could not be loaded: {0}"),
        ["Param.IdentifiantsEnregistres"] = ("Compte enregistré dans le coffre de Windows.", "Account saved in the Windows vault."),
        ["Param.SitesRessources"] = ("Sites de ressources", "Resource sites"),
        ["Param.AfficherSite"] = ("Afficher dans le menu du bouton globe", "Show in the globe button menu"),
        ["Param.AjouterSite"] = ("Ajouter un site", "Add a site"),
        ["Param.NomSite"] = ("Nom du site", "Site name"),
        ["Param.AdresseSite"] = ("Adresse (ex. www.exemple.com)", "Address (e.g. www.example.com)"),
        ["Param.Ajouter"] = ("Ajouter", "Add"),
        ["Param.SupprimerSite"] = ("Supprimer ce site", "Delete this site"),
        ["Site.NomVide"] = ("Donnez un nom au site.", "Give the site a name."),
        ["Site.NomPris"] = ("Un site s'appelle déjà « {0} ».", "A site is already named \"{0}\"."),
        ["Site.AdresseInvalide"] = ("Cette adresse n'est pas valide (exemple : www.exemple.com).", "This address is not valid (example: www.example.com)."),
        ["Site.ConfirmTitre"] = ("Supprimer le site", "Delete the site"),
        ["Site.Confirm"] = ("Supprimer « {0} » de la liste des sites ?\nSes comptes enregistrés sont aussi effacés du coffre de Windows. Vos fichiers et votre bibliothèque ne sont pas touchés.",
                            "Remove \"{0}\" from the site list?\nIts saved accounts are also removed from the Windows vault. Your files and library are not affected."),
        ["Param.LogicielsSite"] = ("Logiciels pour lesquels ce site est utile (logos affichés dans le menu du bouton globe) :", "Programs this site is useful for (logos shown in the globe button menu):"),
        ["Param.ComptesSite"] = ("Comptes pour la connexion automatique :", "Accounts for automatic sign-in:"),
        ["Param.CompteUtilise"] = ("Compte utilisé pour se connecter", "Account used to sign in"),
        ["Param.AjouterCompte"] = ("Ajouter un compte", "Add an account"),
        ["Param.SupprimerCompte"] = ("Supprimer ce compte", "Remove this account"),
        ["Param.IdentifiantsIncomplets"] = ("Renseignez l'e-mail ou l'identifiant, et le mot de passe : le compte est enregistré dès que les deux sont remplis.", "Enter the e-mail or username, and the password: the account is saved as soon as both are filled in."),
        ["Nav.Connexion"] = ("Connexion automatique à {0}…", "Signing in to {0}…"),
        ["Nav.ConnexionARemplir"] = ("Identifiants remplis : cliquez sur le bouton de connexion du site pour terminer.", "Credentials filled in: click the site's sign-in button to finish."),
        ["Nav.Precedent"] =("Page précédente", "Back"),
        ["Nav.Suivant"] = ("Page suivante", "Forward"),
        ["Nav.Recharger"] = ("Recharger la page", "Reload"),
        ["Nav.Accueil"] = ("Page d'accueil du site", "Site home page"),
        ["Nav.Aide"] = ("Connectez-vous et téléchargez comme d'habitude : chaque fichier est proposé au rangement dans votre bibliothèque.", "Sign in and download as usual: each file is offered for filing in your library."),
        ["Nav.Telechargement"] = ("Téléchargement de « {0} »…", "Downloading “{0}”…"),
        ["Nav.Echec"] = ("Le téléchargement de « {0} » a échoué.", "Downloading “{0}” failed."),
        ["Nav.AucunUtile"] = ("« {0} » ne contient aucun fichier qu'ArchiThèque sait afficher (.rfa, .dwg, images…).", "“{0}” contains no file ArchiThèque can show (.rfa, .dwg, images…)."),
        ["Nav.AucuneBibliotheque"] = ("Indexez d'abord un dossier de ressources (« Indexer un dossier… ») pour pouvoir y ranger les téléchargements.", "First index a resource folder (“Index a folder…”) to file downloads into it."),
        ["Nav.Annule"] = ("Rangement annulé : rien n'a été copié.", "Filing cancelled: nothing was copied."),
        ["Nav.Range"] = ("{0} fichier(s) rangé(s) dans la bibliothèque.", "{0} file(s) filed in the library."),
        ["Nav.ErreurRangement"] = ("Impossible de ranger « {0} » : {1}", "Could not file “{0}”: {1}"),
        ["Import.DejaPresents"] = ("{0} fichier(s) déposé(s) font déjà partie de la bibliothèque : rien n'a été copié.", "{0} dropped file(s) are already in the library: nothing was copied."),
        ["Depot.Message"] = ("Déposez pour ajouter à ArchiThèque", "Drop to add to ArchiThèque"),
        ["Depot.Detail"] = ("Fichiers .rfa, .dwg, images, .zip ou dossiers : des copies seront rangées, vos originaux ne bougent pas.", ".rfa, .dwg, images, .zip or folders: copies will be filed, your originals stay where they are."),
        ["Nav.SansWebView2"] = ("Le composant Microsoft Edge WebView2 est introuvable. Installez « WebView2 Runtime » depuis le site de Microsoft, puis réessayez.", "Microsoft Edge WebView2 was not found. Install “WebView2 Runtime” from Microsoft's website, then try again."),
        ["Rangement.Titre"] = ("Ranger les fichiers téléchargés", "File downloaded items"),
        ["Rangement.Explication"] = ("ArchiThèque propose un dossier pour chaque fichier, selon son type. Gardez la proposition ou choisissez un autre dossier ; décochez un fichier pour ne pas le garder.", "ArchiThèque suggests a folder for each file, based on its type. Keep it or choose another folder; untick a file to leave it out."),
        ["Rangement.Changer"] = ("Changer…", "Change…"),
        ["Rangement.Ranger"] = ("Ranger", "File"),
        ["Rangement.HorsBibliotheque"] = ("« {0} » n'est pas dans une bibliothèque suivie : ArchiThèque ne l'afficherait pas. Choisissez un dossier dans {1}.", "“{0}” is not in a tracked library: ArchiThèque would not show it. Choose a folder inside {1}."),
        ["App.Indexer"] = ("Indexer un dossier…", "Index a folder…"),
        ["App.ChoisirDossier"] = ("Choisissez le dossier de ressources à indexer", "Choose the resource folder to index"),
        ["App.BaseVide1"] = ("Votre bibliothèque est vide.", "Your library is empty."),
        ["App.BaseVide2"] = ("Cliquez sur « Indexer un dossier… » en bas à gauche pour commencer.",
                             "Click \"Index a folder…\" at the bottom left to get started."),
        ["App.TousLesTypes"] = ("Tous les types", "All types"),
        ["App.Element"] = ("{0} élément", "{0} item"),
        ["App.Elements"] = ("{0} éléments", "{0} items"),
        ["App.Selection"] = ("{0} sélectionnés", "{0} selected"),
        ["App.IndexationEchec"] = ("L'indexation a échoué :\n{0}", "Indexing failed:\n{0}"),
        ["App.AstuceGlisser"] = ("Astuce : glissez des vignettes vers un dossier à gauche, ou vers Revit, AutoCAD ou Illustrator.",
                                 "Tip: drag thumbnails onto a folder on the left, or into Revit, AutoCAD or Illustrator."),

        // --- Fiche ---
        ["Fiche.Aucune"] = ("Sélectionnez un élément pour voir sa fiche.", "Select an item to see its details."),
        ["Fiche.Type"] = ("Type", "Type"),
        ["Fiche.Taille"] = ("Taille", "Size"),
        ["Fiche.Sections"] = ("Classement", "Filed under"),
        ["Fiche.Emplacement"] = ("Emplacement", "Location"),
        ["Fiche.OuvrirEmplacement"] = ("Ouvrir l'emplacement", "Open location"),
        ["Fiche.RetirerSection"] = ("Retirer de {0}", "Remove from {0}"),
        ["Fiche.RetirerSectionAide"] = ("L'élément quitte cette section mais reste dans les autres (ou va dans « À classer » si c'était la seule). Le fichier n'est pas touché.", "The item leaves this section but stays in the others (or goes to “To sort” if it was the only one). The file is not touched."),
        ["Fiche.Supprimer"] = ("Supprimer", "Delete"),
        ["Suppression.Titre"] = ("Supprimer l'élément", "Delete the item"),
        ["Suppression.Confirm"] = ("Supprimer « {0} » ?\n\nIl sera retiré d'ArchiThèque et son fichier sera envoyé dans la Corbeille de Windows (vous pourrez l'y récupérer) :\n{1}",
            "Delete “{0}”?\n\nIt will be removed from ArchiThèque and its file sent to the Windows Recycle Bin (you can restore it from there):\n{1}"),
        ["Suppression.ConfirmPbr"] = ("Supprimer le matériau « {0} » ?\n\nIl sera retiré d'ArchiThèque et ses {1} fichiers seront envoyés dans la Corbeille de Windows (vous pourrez les y récupérer) :\n{2}",
            "Delete the material “{0}”?\n\nIt will be removed from ArchiThèque and its {1} files sent to the Windows Recycle Bin (you can restore them from there):\n{2}"),
        ["Suppression.Annulee"] = ("Suppression annulée : rien n'a été retiré d'ArchiThèque.", "Deletion cancelled: nothing was removed from ArchiThèque."),
        ["Suppression.HorsBibliotheque"] = ("Par sécurité, ArchiThèque ne supprime que des fichiers situés dans vos dossiers suivis (Paramètres). Celui-ci n'y est pas : {0}", "For safety, ArchiThèque only deletes files located in your tracked folders (Settings). This one is not: {0}"),
        ["Suppression.Erreur"] = ("Le fichier n'a pas pu être envoyé dans la Corbeille (il est peut-être ouvert dans un autre logiciel) : {0}", "The file could not be sent to the Recycle Bin (it may be open in another program): {0}"),

        // --- Menus ---
        ["Menu.NouveauDossier"] = ("Nouveau dossier…", "New folder…"),
        ["Menu.AfficherSousDossiers"] = ("Afficher les sous-dossiers", "Show subfolders"),
        ["Menu.MasquerSousDossiers"] = ("Masquer les sous-dossiers", "Hide subfolders"),
        ["Menu.Renommer"] = ("Renommer…", "Rename…"),
        ["Menu.Supprimer"] = ("Supprimer", "Delete"),
        ["Menu.DeplacerIci"] = ("Déplacer ici", "Move here"),
        ["Menu.AjouterAussiIci"] = ("Ajouter aussi ici", "Also add here"),
        ["Menu.Annuler"] = ("Annuler", "Cancel"),

        // --- Boîtes de dialogue ---
        ["Saisie.TitreNouveau"] = ("Nouveau dossier", "New folder"),
        ["Saisie.TitreRenommer"] = ("Renommer le dossier", "Rename folder"),
        ["Saisie.Nom"] = ("Nom du dossier", "Folder name"),
        ["Saisie.TitreRenommerElement"] = ("Renommer l'élément", "Rename item"),
        ["Saisie.NomElement"] = ("Nom affiché dans ArchiThèque (le fichier garde son nom ; laisser vide pour reprendre le nom du fichier)", "Name shown in ArchiThèque (the file keeps its name; leave empty to use the file name)"),
        ["Confirm.SupprimerTitre"] = ("Supprimer le dossier", "Delete folder"),
        ["Confirm.Supprimer"] = ("Supprimer le dossier « {0} » ?\n\nSon contenu remontera dans le dossier parent. Vos fichiers ne sont pas touchés.",
                                 "Delete the folder \"{0}\"?\n\nIts content will move up to the parent folder. Your files are not affected."),
        ["Bouton.Ok"] = ("OK", "OK"),
        ["Bouton.Annuler"] = ("Annuler", "Cancel"),
        ["Bouton.Fermer"] = ("Fermer", "Close"),
        ["Bouton.Supprimer"] = ("Supprimer", "Delete"),
        ["Bouton.Appliquer"] = ("Appliquer", "Apply"),

        // --- Recherche sur l'ordinateur ---
        ["Param.RechercheOrdinateur"] = ("Rechercher des fichiers sur l'ordinateur…", "Search the computer for files…"),
        ["Scan.Titre"] = ("Rechercher sur l'ordinateur", "Search the computer"),
        ["Scan.Explication"] = ("Cherche les fichiers Revit (.rfa, .rvt, .adsklib) et AutoCAD (.dwg) sur les disques cochés. Les fichiers déjà dans ArchiThèque et ceux fournis avec Revit et AutoCAD (familles, matériaux, exemples) ne sont pas affichés. La recherche ne modifie rien.",
                                "Looks for Revit (.rfa, .rvt, .adsklib) and AutoCAD (.dwg) files on the ticked drives. Files already in ArchiThèque and those supplied with Revit and AutoCAD (families, materials, samples) are not shown. Searching changes nothing."),
        ["Scan.Rechercher"] = ("Rechercher", "Search"),
        ["Scan.Arreter"] = ("Arrêter", "Stop"),
        ["Scan.EnCours"] = ("{0} fichier(s) trouvé(s) — {1}", "{0} file(s) found — {1}"),
        ["Scan.Fini"] = ("{0} fichier(s) trouvé(s). Cochez ceux à copier dans votre bibliothèque.", "{0} file(s) found. Tick the ones to copy into your library."),
        ["Scan.Interrompu"] = ("Recherche arrêtée : {0} fichier(s) trouvé(s) jusque-là.", "Search stopped: {0} file(s) found so far."),
        ["Scan.Masques"] = ("({0} non affiché(s) : déjà dans ArchiThèque ou fourni(s) par Autodesk.)", "({0} not shown: already in ArchiThèque or supplied by Autodesk.)"),
        ["Scan.Double"] = ("en double dans cette liste", "duplicate in this list"),
        ["Scan.NoteTout"] = ("« Tout cocher » laisse de côté les doubles (même nom et même taille).", "“Tick all” leaves out duplicates (same name and size)."),
        ["Scan.VersRevit"] = ("Revit vers :", "Revit into:"),
        ["Scan.VersAutoCAD"] = ("AutoCAD vers :", "AutoCAD into:"),
        ["Scan.Conserver"] = ("Conserver les fichiers originaux", "Keep the original files"),
        ["Scan.Supprimer"] = ("Envoyer les originaux à la Corbeille après la copie", "Send the originals to the Recycle Bin after copying"),
        ["Scan.Copier"] = ("Copier dans ma bibliothèque", "Copy into my library"),
        ["Scan.ConfirmTitre"] = ("Supprimer les originaux", "Delete the originals"),
        ["Scan.Confirm"] = ("Copier {0} fichier(s) dans la bibliothèque, puis envoyer les originaux à la Corbeille de Windows ?\n\nChaque original n'est supprimé qu'après vérification de sa copie. Attention : un projet qui utilise un de ces fichiers à son emplacement actuel (référence externe AutoCAD, lien Revit) ne le retrouvera plus.",
                            "Copy {0} file(s) into the library, then send the originals to the Windows Recycle Bin?\n\nEach original is only deleted once its copy has been checked. Note: a project using one of these files at its current location (AutoCAD external reference, Revit link) will no longer find it."),
        ["Scan.ConfirmOui"] = ("Copier et supprimer", "Copy and delete"),
        ["Scan.Copie"] = ("Copie {0} / {1} : {2}", "Copying {0} / {1}: {2}"),
        ["Scan.CopieFinie"] = ("{0} fichier(s) copié(s) dans la bibliothèque.", "{0} file(s) copied into the library."),
        ["Scan.Supprimes"] = ("{0} original(aux) à la Corbeille.", "{0} original(s) in the Recycle Bin."),
        ["Scan.NonSupprimes"] = ("{0} original(aux) gardé(s) : fichier ouvert ou protégé, ou disque sans Corbeille.", "{0} original(s) kept: file open or protected, or drive without a Recycle Bin."),
        ["Scan.Echecs"] = ("{0} problème(s), par exemple : {1}", "{0} problem(s), for example: {1}"),
        ["Scan.PlaceInsuffisante"] = ("Pas assez de place sur le disque {0} : il faut {1}, il reste {2}.", "Not enough space on drive {0}: {1} needed, {2} left."),

        // --- Doublons ---
        ["Param.Doublons"] = ("Rechercher les doublons…", "Find duplicates…"),
        ["Doublons.Titre"] = ("Doublons", "Duplicates"),
        ["Doublons.Aucun"] = ("Aucun doublon : chaque fichier est unique.", "No duplicates: every file is unique."),
        ["Doublons.Resume"] = ("{0} groupe(s) de fichiers identiques", "{0} group(s) of identical files"),
        ["Doublons.Explication"] = ("Cochez le fichier à garder. Les autres vont à la Corbeille de Windows ; leurs sections, favori et tags sont reportés sur celui gardé. Les matériaux PBR ne sont pas listés.",
                                    "Tick the file to keep. The others go to the Windows Recycle Bin; their sections, favourite and tags are moved onto the kept one. PBR materials are not listed."),
        ["Doublons.Groupe"] = ("{0} fichiers identiques ({1} chacun)", "{0} identical files ({1} each)"),
        ["Doublons.Garder"] = ("Garder celui-ci", "Keep this one"),
        ["Doublons.Confirm"] = ("Garder « {0} » et envoyer à la Corbeille :\n{1}", "Keep \"{0}\" and send to the Recycle Bin:\n{1}"),

        // --- Sauvegarde ---
        ["Param.Sauvegarde"] = ("Sauvegarde", "Backup"),
        ["Param.SauvegardeNote"] = ("Un fichier .zip avec la base (classement, dossiers, favoris, tags, noms) et les réglages (dont les sites ajoutés). Vos fichiers de ressources et les mots de passe n'y sont pas.",
                                    "A .zip file with the database (filing, folders, favourites, tags, names) and the settings (including added sites). Your resource files and passwords are not included."),
        ["Param.Sauvegarder"] = ("Sauvegarder…", "Back up…"),
        ["Param.Restaurer"] = ("Restaurer…", "Restore…"),
        ["Sauvegarde.Faite"] = ("Sauvegarde créée : {0}", "Backup created: {0}"),
        ["Sauvegarde.Erreur"] = ("Problème : {0}", "Problem: {0}"),
        ["Sauvegarde.PasUneSauvegarde"] = ("Ce fichier n'est pas une sauvegarde d'ArchiThèque.", "This file is not an ArchiThèque backup."),
        ["Sauvegarde.Confirm"] = ("Restaurer « {0} » ?\nArchiThèque va redémarrer. L'état actuel est gardé dans le dossier des données (sauvegardes).\n\nNe restaurez qu'une sauvegarde faite par vous ou par une personne de confiance : elle remplace la liste de vos fichiers et de vos bibliothèques.",
                                  "Restore \"{0}\"?\nArchiThèque will restart. The current state is kept in the data folder (sauvegardes).\n\nOnly restore a backup made by you or by someone you trust: it replaces the list of your files and libraries."),
        ["Sauvegarde.Abimee"] = ("La sauvegarde est abîmée.", "The backup is damaged."),
        ["Sauvegarde.AutreVersion"] = ("La sauvegarde vient d'une autre version d'ArchiThèque.", "The backup comes from another version of ArchiThèque."),
        ["Sauvegarde.NonRestauree"] = ("La sauvegarde n'a pas pu être restaurée : {0}", "The backup could not be restored: {0}"),
        ["Zip.TropDeFichiers"] = ("ce .zip contient plus de {0} fichiers.", "this .zip contains more than {0} files."),
        ["Zip.TropGros"] = ("le contenu de ce .zip est anormalement gros.", "the content of this .zip is abnormally large."),
        ["Zip.DisquePlein"] = ("il n'y a pas assez de place sur le disque pour ouvrir ce .zip.", "there is not enough disk space to open this .zip."),
        ["Sauvegarde.Redemarrer"] = ("Restaurer et redémarrer", "Restore and restart"),
        ["Param.Partager"] = ("Partager des éléments…", "Share items…"),
        ["Partage.Titre"] = ("Partager des éléments", "Share items"),
        ["Partage.Explication"] = ("Cochez les sections et dossiers à partager. Un .zip est créé avec des COPIES des fichiers, rangées comme dans l'arbre, et une fiche d'infos (noms, tags, descriptions). Il s'ouvre sans ArchiThèque ; vos fichiers ne sont pas touchés.", "Tick the sections and folders to share. A .zip is created with COPIES of the files, arranged like the tree, plus an info sheet (names, tags, descriptions). It opens without ArchiThèque; your files are not touched."),
        ["Partage.ToutCocher"] = ("Tout cocher", "Tick all"),
        ["Partage.ToutDecocher"] = ("Tout décocher", "Untick all"),
        ["Partage.Total"] = ("{0} élément(s) choisi(s) — environ {1}", "{0} item(s) selected — about {1}"),
        ["Partage.Creer"] = ("Partager…", "Share…"),
        ["Partage.EnCours"] = ("Création du .zip… {0} / {1}", "Creating the .zip… {0} / {1}"),
        ["Partage.Fait"] = ("Partage créé : {0} élément(s), {1} fichier(s), {2}.", "Share created: {0} item(s), {1} file(s), {2}."),
        ["Partage.Manquants"] = ("{0} élément(s) introuvable(s) sur le disque ont été sautés.", "{0} item(s) missing from disk were skipped."),
        ["Partage.Afficher"] = ("Afficher le fichier", "Show the file"),

        // --- Jalon J3 : arbre, actualisation ---
        ["Rapport.Materiaux"] = ("  • matériaux PBR reconnus : {0}", "  • PBR materials found: {0}"),
        ["Arbre.Favoris"] = ("★ Favoris", "★ Favourites"),
        ["Arbre.Nouveautes"] = ("Nouveautés", "New"),
        ["Arbre.Recents"] = ("Récemment utilisés", "Recently used"),
        ["App.Actualiser"] = ("Actualiser : revérifier les dossiers suivis", "Refresh: re-check followed folders"),
        ["Etat.Actualisation"] = ("Actualisation…", "Refreshing…"),
        ["Etat.AJour"] = ("Bibliothèque à jour", "Library up to date"),
        ["Etat.Nouveautes"] = ("{0} nouveau(x) fichier(s)", "{0} new file(s)"),
        ["Etat.DossierAbsent"] = ("Dossier introuvable : {0}", "Folder not found: {0}"),

        // --- Jalon J3 : fiche modifiable ---
        ["Fiche.NomAide"] = ("Double-cliquez pour renommer. Le fichier sur le disque garde son nom.", "Double-click to rename. The file on disk keeps its name."),
        ["Fiche.Parametres"] = ("Paramètres", "Settings"),
        ["Fiche.Fichier"] = ("Nom du fichier", "File name"),
        ["Menu.RetablirNom"] = ("Rétablir le nom du fichier", "Restore the file name"),
        ["Fiche.Description"] = ("Description", "Description"),
        ["Fiche.DescriptionAide"] = ("Ajouter une description…", "Add a description…"),
        ["Fiche.Source"] = ("Source / licence", "Source / licence"),
        ["Fiche.SourceAide"] = ("Site, auteur, conditions d'utilisation…", "Website, author, terms of use…"),
        ["Fiche.Tags"] = ("Tags", "Tags"),
        ["Fiche.AjouterTag"] = ("Ajouter un tag (Entrée)", "Add a tag (Enter)"),
        ["Fiche.Favori"] = ("Ajouter aux favoris", "Add to favourites"),
        ["Fiche.RetirerFavori"] = ("Retirer des favoris", "Remove from favourites"),
        ["Fiche.Version"] = ("Version Revit d'origine", "Original Revit version"),
        ["Fiche.VersionInconnue"] = ("Non indiquée dans le fichier", "Not stated in the file"),
        ["Fiche.VersionTropRecente"] = ("Plus récente que votre Revit {0} : elle ne pourra pas être ouverte.",
                                        "Newer than your Revit {0}: it cannot be opened."),
        ["Fiche.Maps"] = ("Matériau PBR ({0} maps)", "PBR material ({0} maps)"),
        ["Fiche.Selection"] = ("{0} éléments sélectionnés", "{0} items selected"),
        ["Fiche.ModifTous"] = ("Les modifications ci-dessous s'appliquent aux {0} éléments.",
                               "Changes below apply to all {0} items."),
        ["Fiche.ValeursDifferentes"] = ("(valeurs différentes)", "(different values)"),

        // --- Jalon J5 : Revit ---
        ["Fiche.ChargerRevit"] = ("Charger dans Revit", "Load into Revit"),
        ["Revit.Envoye"] = ("Envoyée à Revit : passez dans Revit pour placer la famille.",
                            "Sent to Revit: switch to Revit to place the family."),
        ["Revit.Absent"] = ("Revit ne répond pas : il n'est pas ouvert, ou l'add-in ArchiThèque n'est pas installé (voir le README).",
                            "Revit is not responding: it is not open, or the ArchiThèque add-in is not installed (see the README)."),
        ["Revit.Refus"] = ("Revit a refusé la demande : {0}", "Revit refused the request: {0}"),

        // --- Jalon J6 : AutoCAD ---
        ["Fiche.InsererAutoCAD"] = ("Insérer dans AutoCAD", "Insert into AutoCAD"),
        ["AutoCAD.Envoye"] = ("Envoyé à AutoCAD : cliquez le point d'insertion dans le dessin.",
                              "Sent to AutoCAD: click the insertion point in the drawing."),
        ["AutoCAD.Absent"] = ("AutoCAD n'est pas ouvert (ou a été lancé en tant qu'administrateur).",
                              "AutoCAD is not open (or was started as administrator)."),
        ["AutoCAD.AucunDessin"] = ("Ouvrez d'abord un dessin dans AutoCAD.", "Open a drawing in AutoCAD first."),
        ["AutoCAD.Occupe"] = ("AutoCAD est occupé : terminez la commande en cours (Échap), puis recommencez.",
                              "AutoCAD is busy: finish the current command (Esc), then try again."),
        ["AutoCAD.Erreur"] = ("AutoCAD a refusé la demande : {0}", "AutoCAD refused the request: {0}"),
        ["Fiche.OuvrirAutoCAD"] = ("Ouvrir dans AutoCAD", "Open in AutoCAD"),
        ["AutoCAD.Ouvert"] = ("Dessin ouvert dans un nouvel onglet d'AutoCAD.", "Drawing opened in a new AutoCAD tab."),
        ["AutoCAD.Lancement"] = ("AutoCAD démarre avec ce dessin…", "AutoCAD is starting with this drawing…"),
        ["AutoCAD.Introuvable"] = ("AutoCAD n'est pas installé sur ce PC.", "AutoCAD is not installed on this PC."),

        // --- Jalon J7 : Illustrator ---
        ["Fiche.PlacerIllustrator"] = ("Placer dans Illustrator", "Place in Illustrator"),
        ["Illustrator.PlaceLien"] = ("Placé dans Illustrator (en lien), au centre de la vue.",
                                     "Placed in Illustrator (linked), at the centre of the view."),
        ["Illustrator.PlaceIncorpore"] = ("Placé dans Illustrator (incorporé), au centre de la vue.",
                                          "Placed in Illustrator (embedded), at the centre of the view."),
        ["Illustrator.Absent"] = ("Illustrator n'est pas ouvert (ou a été lancé en tant qu'administrateur).",
                                  "Illustrator is not open (or was started as administrator)."),
        ["Illustrator.AucunDocument"] = ("Ouvrez d'abord un document dans Illustrator.", "Open a document in Illustrator first."),
        ["Illustrator.Erreur"] = ("Illustrator a refusé la demande (boîte de dialogue ouverte ou calque verrouillé ?) : {0}",
                                  "Illustrator refused the request (open dialog or locked layer?): {0}"),
        ["Param.Illustrator"] = ("Illustrator", "Illustrator"),
        ["Param.IllustratorPlacement"] = ("Placer les images", "Place images"),
        ["Param.EnLien"] = ("En lien", "Linked"),
        ["Param.Incorporees"] = ("Incorporées", "Embedded"),

        // --- Rôles des maps PBR ---
        ["Role.Couleur"] = ("Couleur", "Colour"),
        ["Role.Normal"] = ("Normale", "Normal"),
        ["Role.Rugosite"] = ("Rugosité", "Roughness"),
        ["Role.Relief"] = ("Relief", "Bump"),
        ["Role.Hauteur"] = ("Hauteur", "Height"),
        ["Role.Occlusion"] = ("Occlusion", "Occlusion"),
        ["Role.Metal"] = ("Métal", "Metal"),
        ["Role.Speculaire"] = ("Spéculaire", "Specular"),
        ["Role.Brillance"] = ("Brillance", "Gloss"),
        ["Role.Opacite"] = ("Opacité", "Opacity"),

        // --- Paramètres ---
        ["Param.DossiersSuivis"] = ("Dossiers suivis", "Followed folders"),
        ["Param.DossiersSuivisNote"] = ("Revérifiés à chaque ouverture d'ArchiThèque. Ne plus suivre un dossier n'enlève pas ses éléments de la galerie.",
                                        "Re-checked every time ArchiThèque opens. Unfollowing a folder does not remove its items from the gallery."),
        ["Param.AucunDossier"] = ("Aucun dossier suivi pour l'instant.", "No followed folder yet."),
        ["Param.NePlusSuivre"] = ("Ne plus suivre", "Unfollow"),
        ["Param.Apparence"] = ("Apparence", "Appearance"),
        ["Param.Theme"] = ("Thème", "Theme"),
        ["Theme.CommeWindows"] = ("Comme Windows", "Same as Windows"),
        ["Theme.Clair"] = ("Clair", "Light"),
        ["Theme.Sombre"] = ("Sombre", "Dark"),
        ["Param.Langue"] = ("Langue", "Language"),
        ["Param.LangueNote"] = ("Cliquez sur « Appliquer » pour changer la langue.",
                                "Click \"Apply\" to change the language."),
        ["Param.Galerie"] = ("Galerie", "Gallery"),
        ["Param.TailleVignettes"] = ("Taille des vignettes", "Thumbnail size"),
        ["Param.Donnees"] = ("Données", "Data"),
        ["Param.EmplacementBase"] = ("Emplacement de la base de données", "Database location"),
        ["Param.OuvrirDossier"] = ("Ouvrir le dossier", "Open folder"),
        ["Param.ViderCache"] = ("Vider le cache des vignettes", "Clear thumbnail cache"),
        ["Param.CacheVide"] = ("Cache vidé. Les vignettes seront recréées à la prochaine ouverture d'ArchiThèque.",
                               "Cache cleared. Thumbnails will be rebuilt the next time ArchiThèque opens."),
    };
}
