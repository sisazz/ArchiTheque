using System.Windows;
using System.Windows.Media;
using ArchiTheque.Core;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace ArchiTheque.App.Services;

/// <summary>Applique le thème clair, sombre ou « comme Windows » à toute l'application.</summary>
public static class ServiceTheme
{
    private static bool _suiviInstalle;

    public static void Appliquer(ThemeChoisi theme, Window fenetrePrincipale)
    {
        // Les couleurs propres à ArchiThèque suivent chaque changement de thème (y compris celui de Windows).
        if (!_suiviInstalle)
        {
            ApplicationThemeManager.Changed += (themeActuel, _) => MettreAJourCouleurs(themeActuel);
            _suiviInstalle = true;
        }

        if (theme == ThemeChoisi.CommeWindows)
        {
            // Suit le réglage de Windows, y compris s'il change pendant que le logiciel est ouvert.
            ApplicationThemeManager.ApplySystemTheme(true);
            SystemThemeWatcher.Watch(fenetrePrincipale, WindowBackdropType.Mica, true);
        }
        else
        {
            SystemThemeWatcher.UnWatch(fenetrePrincipale);
            ApplicationThemeManager.Apply(
                theme == ThemeChoisi.Sombre ? ApplicationTheme.Dark : ApplicationTheme.Light,
                WindowBackdropType.Mica, true);
        }
        MettreAJourCouleurs(ApplicationThemeManager.GetAppTheme());
    }

    /// <summary>
    /// Couleurs de survol et de sélection des vignettes de la galerie :
    /// thème clair → fond légèrement assombri ; thème sombre → fond éclairci (option E validée).
    /// </summary>
    private static void MettreAJourCouleurs(ApplicationTheme theme)
    {
        var sombre = theme == ApplicationTheme.Dark;
        var ressources = Application.Current.Resources;
        ressources["FondSurvolVignette"] = Pinceau(sombre ? "#12FFFFFF" : "#0D000000");
        ressources["FondSelectionVignette"] = Pinceau(sombre ? "#2EFFFFFF" : "#1F000000");

        // Bouton « Supprimer » de la fiche : bordeaux doux, proche du fond (option B validée).
        ressources["FondBoutonSupprimer"] = Pinceau(sombre ? "#4A2826" : "#F2D3CF");
        ressources["FondBoutonSupprimerSurvol"] = Pinceau(sombre ? "#57302D" : "#EDC6C1");
        ressources["FondBoutonSupprimerAppui"] = Pinceau(sombre ? "#3F2220" : "#E6B8B2");
        ressources["TexteBoutonSupprimer"] = Pinceau(sombre ? "#F4C7C2" : "#8A2018");
    }

    private static SolidColorBrush Pinceau(string couleur)
    {
        var pinceau = new SolidColorBrush((Color)ColorConverter.ConvertFromString(couleur));
        pinceau.Freeze();
        return pinceau;
    }
}
