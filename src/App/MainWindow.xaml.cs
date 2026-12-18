using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ArchiTheque.App.Services;
using ArchiTheque.App.ViewModels;
using ArchiTheque.Core;
using Microsoft.Win32;
using Wpf.Ui.Controls;
using MenuItem = System.Windows.Controls.MenuItem;
using TreeViewItem = System.Windows.Controls.TreeViewItem;
using MessageBox = Wpf.Ui.Controls.MessageBox;
using MessageBoxResult = Wpf.Ui.Controls.MessageBoxResult;

namespace ArchiTheque.App;

/// <summary>
/// Fenêtre principale. La logique est dans <see cref="MainViewModel"/> ; ce fichier gère ce qui touche
/// directement aux fenêtres : boîtes de dialogue, menus clic droit et glisser-déposer.
/// </summary>
public partial class MainWindow : FluentWindow
{
    /// <summary>Format interne utilisé pour glisser des vignettes vers l'arbre.</summary>
    private const string FormatElements = "ArchiTheque.Elements";

    private readonly MainViewModel _vm;

    // État du glisser-déposer depuis la galerie.
    private Point? _pointDepart;
    private ListBoxItem? _clicSurSelection;

    /// <summary>Constructeur utilisé au démarrage du logiciel.</summary>
    public MainWindow() : this(null) { }

    /// <param name="cleNoeud">Dossier à resélectionner à l'ouverture (utilisé lors d'un changement de langue).</param>
    public MainWindow(string? cleNoeud)
    {
        InitializeComponent();

        _vm = new MainViewModel(App.Parametres) { CleInitiale = cleNoeud, DebutNouveautes = App.DebutNouveautes };
        DataContext = _vm;
        // Après un envoi réussi vers Revit ou AutoCAD, la fenêtre se réduit pour laisser la place au logiciel.
        // Si AutoCAD refuse finalement la commande, la fenêtre revient (dans son état d'avant) pour afficher le message.
        var etatAvantReduction = WindowState.Normal;
        _vm.InsertionReussie += () =>
        {
            if (WindowState != WindowState.Minimized) etatAvantReduction = WindowState;
            WindowState = WindowState.Minimized;
        };
        _vm.InsertionEchouee += () =>
        {
            WindowState = etatAvantReduction;
            Activate();
        };

        Title = InfosApplication.Titre;
        BarreTitre.Title = InfosApplication.Titre;

        Loaded += async (_, _) =>
        {
            ServiceTheme.Appliquer(App.Parametres.Theme, this);
            _vm.Charger();
            // Revérifie les dossiers suivis en arrière-plan (décision 2d) ; la galerie reste utilisable.
            if (cleNoeud is null)
                await _vm.ActualiserAsync();
        };
        // Le suivi du thème Windows doit être arrêté AVANT la fermeture : une fois la fenêtre fermée,
        // WPF-UI ne la retrouve plus et lève une erreur qui faisait planter ArchiThèque à la sortie
        // (le processus restait alors bloqué en arrière-plan).
        Closing += (_, e) =>
        {
            if (e.Cancel) return;
            foreach (var fenetre in _navigateurs.Values.ToList()) fenetre.Close();
            try { Wpf.Ui.Appearance.SystemThemeWatcher.UnWatch(this); }
            catch (InvalidOperationException) { /* fenêtre déjà libérée : rien à arrêter */ }
        };
        Closed += (_, _) => _vm.Dispose();
    }

    // =============================================================================================
    //  Supprimer un élément (fiche) : confirmation, puis fichier(s) dans la Corbeille de Windows
    // =============================================================================================

    private async void BoutonSupprimerElement_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not ElementViewModel element) return;
        var fichiers = MainViewModel.FichiersDe(element);
        var confirmation = new MessageBox
        {
            Owner = this,
            Title = Textes.T("Suppression.Titre"),
            Content = fichiers.Count == 1
                ? Textes.T("Suppression.Confirm", element.Nom, element.Chemin)
                : Textes.T("Suppression.ConfirmPbr", element.Nom, fichiers.Count,
                    string.Join("\n", fichiers.Select(Path.GetFileName))),
            PrimaryButtonText = Textes.T("Menu.Supprimer"),
            CloseButtonText = Textes.T("Bouton.Annuler"),
            IsSecondaryButtonEnabled = false,
        };
        if (await confirmation.ShowDialogAsync() != MessageBoxResult.Primary) return;

        if (_vm.Supprimer(element) is { } erreur)
            await new MessageBox
            {
                Owner = this,
                Title = Textes.T("Suppression.Titre"),
                Content = erreur,
                CloseButtonText = Textes.T("Bouton.Fermer"),
                IsPrimaryButtonEnabled = false,
                IsSecondaryButtonEnabled = false,
            }.ShowDialogAsync();
    }

    // =============================================================================================
    //  Boutons
    // =============================================================================================

    // Fenêtres de navigation : une par site, fermées avec la fenêtre principale.
    private readonly Dictionary<SiteWeb, NavigateurWindow> _navigateurs = [];

    /// <summary>Bouton globe : la liste des sites s'affiche juste en dessous.</summary>
    private void BoutonSites_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = (UIElement)sender,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
        };
        foreach (var site in SiteWeb.Visibles(App.Parametres))
        {
            // Nom du site, puis en petit les logos des logiciels pour lesquels il est utile (réglés dans les Paramètres).
            var entete = new StackPanel { Orientation = Orientation.Horizontal };
            entete.Children.Add(new System.Windows.Controls.TextBlock { Text = site.Nom, VerticalAlignment = VerticalAlignment.Center });
            foreach (var logiciel in site.Logiciels(App.Parametres))
            {
                var logo = LogosLogiciels.Logo(logiciel);
                logo.Margin = new Thickness(entete.Children.Count == 1 ? 12 : 4, 0, 0, 0);
                logo.VerticalAlignment = VerticalAlignment.Center;
                entete.Children.Add(logo);
            }
            var element = new MenuItem { Header = entete, ToolTip = site.Accueil };
            element.Click += (_, _) => OuvrirSite(site);
            menu.Items.Add(element);
        }
        menu.IsOpen = true;
    }

    /// <summary>Ouvre la fenêtre du site, ou la ramène devant si elle est déjà ouverte.</summary>
    private void OuvrirSite(SiteWeb site)
    {
        if (_navigateurs.TryGetValue(site, out var fenetre))
        {
            if (fenetre.WindowState == WindowState.Minimized)
                fenetre.WindowState = WindowState.Normal;
            fenetre.Activate();
            return;
        }
        fenetre = new NavigateurWindow(_vm, site);
        fenetre.Closed += (_, _) => _navigateurs.Remove(site);
        _navigateurs[site] = fenetre;
        fenetre.Show();
    }

    private void BoutonParametres_Click(object sender, RoutedEventArgs e)
    {
        var parametres = new ParametresWindow(_vm, this) { Owner = this };
        parametres.ShowDialog();
        if (parametres.ReconstructionDemandee)
            ReconstruireDansLaNouvelleLangue();
    }

    /// <summary>
    /// Applique la nouvelle langue sans fermer le logiciel : une nouvelle fenêtre principale est créée
    /// avec les mêmes taille, position et dossier sélectionné, puis l'ancienne est fermée.
    /// Les vignettes étant en cache, l'affichage est quasi immédiat.
    /// </summary>
    private void ReconstruireDansLaNouvelleLangue()
    {
        Textes.Langue = App.Parametres.Langue;
        var nouvelle = new MainWindow(_vm.NoeudSelectionne?.Cle)
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = RestoreBounds.Left,
            Top = RestoreBounds.Top,
            Width = RestoreBounds.Width,
            Height = RestoreBounds.Height,
            WindowState = WindowState == WindowState.Minimized ? WindowState.Normal : WindowState,
        };
        Application.Current.MainWindow = nouvelle;
        nouvelle.Show();
        Close();
    }

    /// <summary>Demande un dossier, l'indexe, puis affiche le rapport.</summary>
    private async void BoutonIndexer_Click(object sender, RoutedEventArgs e)
    {
        var choix = new OpenFolderDialog { Title = Textes.T("App.ChoisirDossier") };
        if (choix.ShowDialog(this) != true)
            return;

        try
        {
            var rapport = await _vm.IndexerAsync(choix.FolderName);
            new RapportWindow(rapport.EnTexte()) { Owner = this }.Show();
        }
        catch (Exception erreur)
        {
            new RapportWindow(Textes.T("App.IndexationEchec", erreur.Message)) { Owner = this }.Show();
        }
    }

    private async void BoutonActualiser_Click(object sender, RoutedEventArgs e) => await _vm.ActualiserAsync();

    /// <summary>La sélection de la galerie change : la fiche s'adapte (un ou plusieurs éléments).</summary>
    private void Galerie_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        _vm.DefinirSelection(Galerie.SelectedItems.Cast<ElementViewModel>().ToList());

    /// <summary>Entrée dans la saisie d'un tag : ajoute le tag aux éléments sélectionnés.</summary>
    private void SaisieTag_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        if (sender is ComboBox saisie)
            _vm.NouveauTag = saisie.Text;
        _vm.AjouterTagCommand.Execute(null);
        e.Handled = true;
    }

    /// <summary>Double-clic sur une vignette : ouvre l'emplacement du fichier.</summary>
    private void Galerie_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vm.ElementSelectionne is not null && ElementSous<ListBoxItem>(e.OriginalSource) is not null)
            _vm.OuvrirEmplacementCommand.Execute(_vm.ElementSelectionne);
    }

    // =============================================================================================
    //  Renommer un élément (dans ArchiThèque seulement : le fichier garde son nom)
    // =============================================================================================

    /// <summary>« Renommer… » n'est proposé que pour un seul élément sélectionné.</summary>
    private void MenuGalerie_Opened(object sender, RoutedEventArgs e) =>
        MenuRenommerElement.IsEnabled = Galerie.SelectedItems.Count == 1;

    private void MenuRenommerElement_Click(object sender, RoutedEventArgs e)
    {
        if (Galerie.SelectedItems.Count != 1 || Galerie.SelectedItem is not ElementViewModel element) return;
        new SaisieWindow(Textes.T("Saisie.TitreRenommerElement"), element.Nom, nom =>
        {
            _vm.Renommer(element, nom);
            return null;
        }, Textes.T("Saisie.NomElement")) { Owner = this }.ShowDialog();
    }

    /// <summary>Double-clic sur le nom en haut de la fiche → fenêtre « Renommer ».</summary>
    private void NomFiche_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 2 || (sender as FrameworkElement)?.DataContext is not ElementViewModel element) return;
        e.Handled = true;
        new SaisieWindow(Textes.T("Saisie.TitreRenommerElement"), element.Nom, nom =>
        {
            _vm.Renommer(element, nom);
            return null;
        }, Textes.T("Saisie.NomElement")) { Owner = this }.ShowDialog();
    }

    // =============================================================================================
    //  Arbre : sélection et menus clic droit
    // =============================================================================================

    private void Arbre_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is NoeudViewModel noeud)
            _vm.NoeudSelectionne = noeud;
    }

    private static NoeudViewModel? NoeudDuMenu(object sender) =>
        (sender as MenuItem)?.DataContext as NoeudViewModel;

    private void MenuNouveauDossier_Click(object sender, RoutedEventArgs e)
    {
        if (NoeudDuMenu(sender) is not { PeutCreerDossier: true } parent) return;
        DemanderNom(Textes.T("Saisie.TitreNouveau"), "", nom => _vm.CreerDossier(parent, nom));
    }

    /// <summary>Coche / décoche « Afficher le contenu des sous-dossiers » pour ce dossier ou cette section.</summary>
    private void MenuSousDossiers_Click(object sender, RoutedEventArgs e)
    {
        if (NoeudDuMenu(sender) is { PeutCreerDossier: true } noeud)
            _vm.BasculerSousDossiers(noeud);
    }

    private void MenuRenommer_Click(object sender, RoutedEventArgs e)
    {
        if (NoeudDuMenu(sender) is not { EstDossier: true } noeud) return;
        DemanderNom(Textes.T("Saisie.TitreRenommer"), noeud.Nom, nom => _vm.RenommerDossier(noeud, nom));
    }

    private async void MenuSupprimer_Click(object sender, RoutedEventArgs e)
    {
        if (NoeudDuMenu(sender) is not { EstDossier: true } noeud) return;
        var confirmation = new MessageBox
        {
            Owner = this,
            Title = Textes.T("Confirm.SupprimerTitre"),
            Content = Textes.T("Confirm.Supprimer", noeud.Nom),
            PrimaryButtonText = Textes.T("Bouton.Supprimer"),
            CloseButtonText = Textes.T("Bouton.Annuler"),
            IsSecondaryButtonEnabled = false,
        };
        if (await confirmation.ShowDialogAsync() == MessageBoxResult.Primary)
            _vm.SupprimerDossier(noeud);
    }

    /// <summary>Ouvre la fenêtre de saisie ; l'action est tentée à la validation, et son erreur affichée si besoin.</summary>
    private void DemanderNom(string titre, string valeurInitiale, Action<string> action)
    {
        new SaisieWindow(titre, valeurInitiale, nom =>
        {
            try
            {
                action(nom);
                return null;
            }
            catch (ArgumentException erreur)
            {
                return erreur.Message;
            }
        }) { Owner = this }.ShowDialog();
    }

    // =============================================================================================
    //  Glisser-déposer : de la galerie vers l'arbre
    // =============================================================================================

    private void Galerie_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var element = ElementSous<ListBoxItem>(e.OriginalSource);
        _pointDepart = element is null ? null : e.GetPosition(Galerie);
        _clicSurSelection = null;

        // Clic simple sur une vignette déjà sélectionnée parmi plusieurs : on garde la sélection
        // pour pouvoir toutes les glisser. Si on relâche sans glisser, seule celle-ci restera choisie.
        if (element is { IsSelected: true } && Galerie.SelectedItems.Count > 1
            && (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == 0)
        {
            _clicSurSelection = element;
            e.Handled = true;
        }
    }

    private void Galerie_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_clicSurSelection is not null)
        {
            Galerie.SelectedItems.Clear();
            _clicSurSelection.IsSelected = true;
        }
        _pointDepart = null;
        _clicSurSelection = null;
    }

    private void Galerie_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _pointDepart is not { } depart)
            return;
        var deplacement = e.GetPosition(Galerie) - depart;
        if (Math.Abs(deplacement.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(deplacement.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        var elements = Galerie.SelectedItems.Cast<ElementViewModel>().ToList();
        _pointDepart = null;
        _clicSurSelection = null;
        if (elements.Count == 0) return;

        // Deux contenus dans le même glisser-déposer :
        //  • les identifiants des éléments, pour les ranger dans l'arbre d'ArchiThèque ;
        //  • les chemins des fichiers, au format standard de Windows, pour Revit, AutoCAD et Illustrator
        //    (exactement comme un glisser depuis l'Explorateur). Pour un matériau PBR, c'est l'image
        //    « couleur » qui est envoyée (décision J4-1).
        var donnees = new DataObject();
        donnees.SetData(FormatElements, string.Join(",", elements.Select(e => e.Donnees.Id)));
        var fichiers = new System.Collections.Specialized.StringCollection();
        fichiers.AddRange(elements.Select(e => e.Chemin).Where(File.Exists).ToArray());
        if (fichiers.Count > 0)
            donnees.SetFileDropList(fichiers);

        // SÉCURITÉ : seule la COPIE est autorisée, jamais le déplacement. Ainsi, même un dépôt dans
        // l'Explorateur Windows ne peut pas déplacer un fichier d'origine (il en crée une copie).
        _depotInterne = false;
        var effet = DragDrop.DoDragDrop(Galerie, donnees, DragDropEffects.Copy);

        // Déposé dans un logiciel (Revit, AutoCAD, Illustrator…) et non dans l'arbre : « Récemment utilisés ».
        if (effet != DragDropEffects.None && !_depotInterne)
            _vm.MarquerUtilises(elements);
    }

    // ---- Fichiers glissés depuis l'Explorateur (ou le Bureau…) : nouveaux éléments -------------------

    /// <summary>Fichiers venus de l'extérieur, ou <c>null</c> pour un glisser interne (vignettes de la galerie).</summary>
    private static string[]? FichiersExternes(DragEventArgs e) =>
        !e.Data.GetDataPresent(FormatElements) && e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } fichiers
            ? fichiers : null;

    /// <summary>N'importe où dans la fenêtre (arbre, galerie, fiche…), un fichier externe peut être déposé.</summary>
    private void Fenetre_PreviewDragOver(object sender, DragEventArgs e)
    {
        if (FichiersExternes(e) is null) return; // glisser interne : géré par l'arbre
        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
        AfficherVoileDepot(true);
    }

    /// <summary>
    /// Windows signale une « sortie » à chaque passage d'un élément de la fenêtre à un autre : on attend un
    /// instant, et le voile ne disparaît que si aucun survol ne suit (le curseur a vraiment quitté la fenêtre).
    /// </summary>
    private void Fenetre_PreviewDragLeave(object sender, DragEventArgs e)
    {
        if (FichiersExternes(e) is null) return;
        _minuterieSortie ??= CreerMinuterieSortie();
        _minuterieSortie.Stop();
        _minuterieSortie.Start();
    }

    private System.Windows.Threading.DispatcherTimer? _minuterieSortie;

    private System.Windows.Threading.DispatcherTimer CreerMinuterieSortie()
    {
        var minuterie = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        minuterie.Tick += (_, _) =>
        {
            minuterie.Stop();
            AfficherVoileDepot(false);
        };
        return minuterie;
    }

    private bool _voileAffiche;

    /// <summary>Fait apparaître ou disparaître en fondu le voile « Déposez pour ajouter à ArchiThèque ».</summary>
    private void AfficherVoileDepot(bool afficher)
    {
        if (afficher) _minuterieSortie?.Stop();
        if (_voileAffiche == afficher) return;
        _voileAffiche = afficher;

        var fondu = new System.Windows.Media.Animation.DoubleAnimation(afficher ? 1 : 0,
            TimeSpan.FromMilliseconds(afficher ? 120 : 180));
        if (afficher)
            VoileDepot.Visibility = Visibility.Visible;
        else
            fondu.Completed += (_, _) =>
            {
                if (!_voileAffiche) VoileDepot.Visibility = Visibility.Collapsed;
            };
        VoileDepot.BeginAnimation(OpacityProperty, fondu);
    }

    private void Fenetre_PreviewDrop(object sender, DragEventArgs e)
    {
        if (FichiersExternes(e) is not { } sources) return;
        e.Handled = true;
        AfficherVoileDepot(false);
        // Après la fin du dépôt, pour ne pas bloquer l'Explorateur pendant que la fenêtre « Ranger » est ouverte.
        Dispatcher.BeginInvoke(new Action(async () => await ImporterAsync(sources)));
    }

    private bool _importEnCours;

    /// <summary>Fenêtre « Ranger » pour les fichiers compatibles (les .zip sont ouverts), puis copie et indexation.</summary>
    private async Task ImporterAsync(string[] sources)
    {
        if (_importEnCours) return;
        _importEnCours = true;
        try
        {
            var nom = Path.GetFileName(sources[0].TrimEnd(Path.DirectorySeparatorChar));
            _vm.TexteEtat = await ImportFichiers.RangerAsync(this, _vm, sources, ImportFichiers.NouveauDossierTravail(), nom);
        }
        finally
        {
            _importEnCours = false;
        }
    }

    /// <summary>Vrai si le dernier glisser-déposer s'est terminé dans l'arbre d'ArchiThèque.</summary>
    private bool _depotInterne;

    private NoeudViewModel? _cibleSurvolee;

    private void Arbre_DragOver(object sender, DragEventArgs e)
    {
        var noeud = (ElementSous<TreeViewItem>(e.OriginalSource))?.DataContext as NoeudViewModel;
        var valide = noeud is not null && noeud.Type is not (TypeNoeud.Nouveautes or TypeNoeud.Recents) && e.Data.GetDataPresent(FormatElements);
        e.Effects = valide ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
        MettreEnEvidence(valide ? noeud : null);
    }

    private void Arbre_DragLeave(object sender, DragEventArgs e) => MettreEnEvidence(null);

    private void MettreEnEvidence(NoeudViewModel? noeud)
    {
        if (ReferenceEquals(_cibleSurvolee, noeud)) return;
        if (_cibleSurvolee is not null) _cibleSurvolee.EstCibleDepot = false;
        _cibleSurvolee = noeud;
        if (noeud is not null) noeud.EstCibleDepot = true;
    }

    private void Arbre_Drop(object sender, DragEventArgs e)
    {
        _depotInterne = true;
        MettreEnEvidence(null);
        if ((ElementSous<TreeViewItem>(e.OriginalSource))?.DataContext is not NoeudViewModel cible
            || e.Data.GetData(FormatElements) is not string ids
            || _vm.ElementsParIds(ids) is not { Count: > 0 } elements
            || _vm.NoeudSelectionne is not { } source)
            return;

        // Dépôt sur « ★ Favoris » : ajout aux favoris. Sur « Nouveautés » : rien.
        if (cible.Type == TypeNoeud.Favoris)
        {
            _vm.DefinirFavori(elements, true);
            return;
        }
        if (cible.Type is TypeNoeud.Nouveautes or TypeNoeud.Recents)
            return;

        // Glissé depuis Favoris / Nouveautés : les éléments viennent de sections variées.
        if (source.EstSpecial)
        {
            _vm.RangerDepuisVueSpeciale(elements, cible);
            return;
        }

        // Même section : simple rangement dans un dossier.
        if (cible.Section == source.Section)
        {
            _vm.Classer(elements, cible);
            return;
        }

        // Autre section : on demande « Déplacer ici » ou « Ajouter aussi ici » (décision J2b-4).
        var menu = new ContextMenu { Placement = PlacementMode.MousePoint, PlacementTarget = Arbre };
        menu.Items.Add(CreerChoix("Menu.DeplacerIci", () => _vm.DeplacerVersSection(elements, source.Section, cible)));
        menu.Items.Add(CreerChoix("Menu.AjouterAussiIci", () => _vm.AjouterASection(elements, cible)));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreerChoix("Menu.Annuler", () => { }));
        menu.IsOpen = true;
    }

    private static MenuItem CreerChoix(string cle, Action action)
    {
        var choix = new MenuItem { Header = Textes.T(cle) };
        choix.Click += (_, _) => action();
        return choix;
    }

    /// <summary>Remonte l'arbre visuel depuis l'élément cliqué jusqu'au conteneur du type voulu.</summary>
    private static T? ElementSous<T>(object? source) where T : DependencyObject
    {
        var courant = source as DependencyObject;
        while (courant is not null and not T)
            courant = courant is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(courant)
                : LogicalTreeHelper.GetParent(courant);
        return courant as T;
    }
}
