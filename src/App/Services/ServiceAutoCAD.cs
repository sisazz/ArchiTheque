using System.Runtime.InteropServices;
using ArchiTheque.Core;

namespace ArchiTheque.App.Services;

/// <summary>Résultat d'une demande envoyée à AutoCAD.</summary>
public enum ResultatAutoCAD
{
    Envoye,
    AutoCADAbsent,
    AucunDessin,
    AutoCADOccupe,
    Erreur,
    /// <summary>AutoCAD était fermé : il a été lancé avec le dessin.</summary>
    Lance,
    /// <summary>AutoCAD n'est pas installé sur ce PC.</summary>
    Introuvable,
}

/// <summary>
/// Pilote AutoCAD depuis ArchiThèque, par « COM » : le mécanisme standard de Windows qui permet à un
/// programme d'en commander un autre (décision J6-A). Rien n'est installé dans AutoCAD.
/// Fonctionne avec AutoCAD complet (pas avec AutoCAD LT, qui n'offre pas ce pilotage).
/// </summary>
public static class ServiceAutoCAD
{
    [DllImport("ole32.dll", CharSet = CharSet.Unicode)]
    private static extern int CLSIDFromProgID(string progId, out Guid clsid);

    [DllImport("oleaut32.dll")]
    private static extern int GetActiveObject(ref Guid clsid, IntPtr reserve, [MarshalAs(UnmanagedType.IUnknown)] out object objet);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr fenetre);

    /// <summary>Insère le .dwg comme bloc dans le dessin ouvert ; l'utilisateur clique ensuite le point d'insertion.</summary>
    /// <param name="avantEnvoi">Appelé juste avant d'envoyer la commande à AutoCAD (la fenêtre d'ArchiThèque se
    /// réduit alors) : AutoCAD peut ne rendre la main qu'une fois le bloc posé.</param>
    public static (ResultatAutoCAD Resultat, string Detail) Inserer(string chemin, Action? avantEnvoi = null)
    {
        // Trouve l'AutoCAD déjà ouvert (la version la plus récente enregistrée sur ce poste).
        if (CLSIDFromProgID("AutoCAD.Application", out var clsid) != 0
            || GetActiveObject(ref clsid, IntPtr.Zero, out var objet) != 0)
            return (ResultatAutoCAD.AutoCADAbsent, "");

        try
        {
            dynamic autocad = objet;
            if ((int)autocad.Documents.Count == 0)
                return (ResultatAutoCAD.AucunDessin, "");
            if (!(bool)autocad.GetAcadState().IsQuiescent)
                return (ResultatAutoCAD.AutoCADOccupe, "");

            dynamic dessin = autocad.ActiveDocument;
            var blocExiste = BlocExiste(dessin, CommandeAutoCAD.NomBloc(chemin));
            avantEnvoi?.Invoke();
            dessin.SendCommand(CommandeAutoCAD.Insertion(chemin, blocExiste));

            // On passe la main à AutoCAD pour que l'utilisateur clique le point d'insertion.
            try { SetForegroundWindow(new IntPtr((long)autocad.HWND)); } catch (Exception) { /* sans gravité */ }
            return (ResultatAutoCAD.Envoye, "");
        }
        catch (Exception erreur) when (erreur is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or InvalidCastException)
        {
            // Ex. : AutoCAD affiche une boîte de dialogue et refuse momentanément les appels.
            return (ResultatAutoCAD.Erreur, erreur.Message);
        }
        finally
        {
            Marshal.ReleaseComObject(objet);
        }
    }

    /// <summary>
    /// Ouvre le .dwg dans un nouvel onglet d'AutoCAD (ouverture normale : on peut le modifier et l'enregistrer).
    /// S'il est déjà ouvert, son onglet est simplement affiché. Si AutoCAD est fermé, il est lancé avec le dessin.
    /// </summary>
    /// <param name="avantEnvoi">Appelé juste avant de passer la main à AutoCAD (la fenêtre d'ArchiThèque se réduit).</param>
    public static (ResultatAutoCAD Resultat, string Detail) Ouvrir(string chemin, Action? avantEnvoi = null)
    {
        if (CLSIDFromProgID("AutoCAD.Application", out var clsid) != 0
            || GetActiveObject(ref clsid, IntPtr.Zero, out var objet) != 0)
            return Lancer(chemin, avantEnvoi);

        try
        {
            dynamic autocad = objet;
            if (!(bool)autocad.GetAcadState().IsQuiescent)
                return (ResultatAutoCAD.AutoCADOccupe, "");

            avantEnvoi?.Invoke();
            if (DessinDejaOuvert(autocad, chemin) is { } dessin)
                dessin.Activate();
            else
                autocad.Documents.Open(chemin, false);

            try { SetForegroundWindow(new IntPtr((long)autocad.HWND)); } catch (Exception) { /* sans gravité */ }
            return (ResultatAutoCAD.Envoye, "");
        }
        catch (Exception erreur) when (erreur is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or InvalidCastException)
        {
            return (ResultatAutoCAD.Erreur, erreur.Message);
        }
        finally
        {
            Marshal.ReleaseComObject(objet);
        }
    }

    /// <summary>Démarre AutoCAD (la version la plus récente installée) en lui donnant le dessin à ouvrir.</summary>
    private static (ResultatAutoCAD Resultat, string Detail) Lancer(string chemin, Action? avantEnvoi)
    {
        if (LogosLogiciels.Programme(Section.AutoCAD) is not { } acad)
            return (ResultatAutoCAD.Introuvable, "");
        try
        {
            avantEnvoi?.Invoke();
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(acad) { ArgumentList = { chemin } });
            return (ResultatAutoCAD.Lance, "");
        }
        catch (System.ComponentModel.Win32Exception erreur)
        {
            return (ResultatAutoCAD.Erreur, erreur.Message);
        }
    }

    /// <summary>Le dessin s'il est déjà ouvert dans AutoCAD (pour éviter de l'ouvrir deux fois).</summary>
    private static dynamic? DessinDejaOuvert(dynamic autocad, string chemin)
    {
        foreach (var dessin in autocad.Documents)
        {
            try
            {
                if (string.Equals((string)dessin.FullName, chemin, StringComparison.OrdinalIgnoreCase))
                    return dessin;
            }
            catch (COMException) { /* dessin pas encore enregistré : sans nom complet */ }
        }
        return null;
    }

    private static bool BlocExiste(dynamic dessin, string nom)
    {
        try
        {
            dessin.Blocks.Item(nom);
            return true;
        }
        catch (COMException)
        {
            return false; // AutoCAD signale ainsi un bloc absent
        }
    }
}
