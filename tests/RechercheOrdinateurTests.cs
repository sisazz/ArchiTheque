using System.Diagnostics;
using ArchiTheque.Core;

namespace ArchiTheque.Tests;

/// <summary>
/// Tests de la recherche sur l'ordinateur, uniquement dans des dossiers temporaires créés par les tests :
/// les vrais disques ne sont jamais parcourus.
/// </summary>
public sealed class RechercheOrdinateurTests : IDisposable
{
    private readonly string _racine = Path.Combine(Path.GetTempPath(), "ArchiThequeTests", Guid.NewGuid().ToString("N"));
    private static readonly IReadOnlySet<string> Aucun = new HashSet<string>();
    private static readonly FichierConnu[] Rien = [];

    public RechercheOrdinateurTests() => Directory.CreateDirectory(_racine);

    public void Dispose()
    {
        try { Directory.Delete(_racine, recursive: true); } catch (IOException) { }
    }

    private string Creer(string relatif, string contenu = "x")
    {
        var chemin = Path.Combine(_racine, relatif);
        Directory.CreateDirectory(Path.GetDirectoryName(chemin)!);
        File.WriteAllText(chemin, contenu);
        return chemin;
    }

    private IReadOnlyList<FichierTrouve> Chercher(IReadOnlyList<string>? suivis = null) =>
        RechercheOrdinateur.Chercher([_racine], suivis ?? [], Rien, Aucun).Fichiers;

    [Fact]
    public void Seuls_les_fichiers_Revit_et_AutoCAD_sont_gardes()
    {
        Creer("a/chaise.rfa");
        Creer("a/plan.dwg");
        Creer("a/maquette.rvt");
        Creer("a/photo.jpg");
        Creer("a/notes.txt");
        Creer("a/modele.skp");
        Creer("a/._chaise.rfa");

        var noms = Chercher().Select(f => Path.GetFileName(f.Chemin)).ToList();
        Assert.Equal(["chaise.rfa", "maquette.rvt", "plan.dwg"], noms.Order(StringComparer.OrdinalIgnoreCase).ToList());
    }

    [Fact]
    public void La_section_est_deduite_de_l_extension()
    {
        Creer("chaise.rfa");
        Creer("plan.dwg");
        var trouves = Chercher().ToDictionary(f => Path.GetFileName(f.Chemin), f => f.Section);
        Assert.Equal(Section.Revit, trouves["chaise.rfa"]);
        Assert.Equal(Section.AutoCAD, trouves["plan.dwg"]);
    }

    [Fact]
    public void Une_sauvegarde_Revit_est_ecartee()
    {
        Creer("a/chaise.rfa");
        Creer("a/chaise.0001.rfa");
        var noms = Chercher().Select(f => Path.GetFileName(f.Chemin)).ToList();
        Assert.Equal(["chaise.rfa"], noms);
    }

    [Fact]
    public void Un_dossier_cache_est_saute()
    {
        Creer("visible/a.rfa");
        var cache = Path.Combine(_racine, "secret");
        Creer("secret/b.rfa");
        File.SetAttributes(cache, FileAttributes.Directory | FileAttributes.Hidden);

        var noms = Chercher().Select(f => Path.GetFileName(f.Chemin)).ToList();
        Assert.Equal(["a.rfa"], noms);
    }

    [Fact]
    public void Un_dossier_suivi_est_saute()
    {
        Creer("biblio/deja.rfa");
        Creer("autre/neuf.rfa");
        var suivi = Path.Combine(_racine, "biblio");

        var noms = Chercher([suivi]).Select(f => Path.GetFileName(f.Chemin)).ToList();
        Assert.Equal(["neuf.rfa"], noms);
    }

    [Fact]
    public void Une_racine_dans_un_dossier_suivi_ne_donne_rien()
    {
        Creer("biblio/sous/deja.rfa");
        var suivi = Path.Combine(_racine, "biblio");
        var trouves = RechercheOrdinateur.Chercher([Path.Combine(suivi, "sous")], [suivi], Rien, Aucun).Fichiers;
        Assert.Empty(trouves);
    }

    [Fact]
    public void Les_fichiers_deja_enregistres_et_ceux_d_Autodesk_ne_sont_pas_affiches()
    {
        var connu = Creer("a/connu.rfa", "12345");
        Creer("a/connu renomme.rfa", "12345");       // même contenu, autre nom : déjà enregistré
        Creer("a/autre contenu.rfa", "54321");       // même taille, autre contenu : affiché
        Creer("b/connu.rfa", "99999");               // même nom et même taille, autre contenu : affiché
        Creer("a/sans empreinte.rfa", "1234567");    // empreinte inconnue : le nom et la taille suffisent
        Creer("a/Porte Autodesk.rfa", "123");
        Creer("a/porte autodesk modifiee.rfa", "1234");
        Creer("installation/RVT/Porte Autodesk.rfa", "123");

        FichierConnu[] connus = [new("connu.rfa", 5, Empreinte.Calculer(connu)), new("sans empreinte.rfa", 7, "")];
        var autodesk = RechercheOrdinateur.FichiersAutodesk([Path.Combine(_racine, "installation"), Path.Combine(_racine, "absent")]);
        var resultat = RechercheOrdinateur.Chercher([Path.Combine(_racine, "a"), Path.Combine(_racine, "b")], [], connus, autodesk);

        Assert.Equal(["autre contenu.rfa", "porte autodesk modifiee.rfa", "connu.rfa"], resultat.Fichiers.Select(f => Path.GetFileName(f.Chemin)));
        Assert.Equal(4, resultat.Masques);
    }

    [Fact]
    public void Les_doubles_sont_signales()
    {
        Creer("a/nouveau.rfa", "123");
        Creer("b/Nouveau.RFA", "123"); // même nom (casse différente) et même taille que a/nouveau.rfa
        Creer("c/autre.dwg", "1");

        var trouves = Chercher().ToDictionary(f => f.Chemin.Substring(_racine.Length + 1).Replace('\\', '/'), f => f.EnDouble);

        Assert.False(trouves["a/nouveau.rfa"]);
        Assert.True(trouves["b/Nouveau.RFA"]);
        Assert.False(trouves["c/autre.dwg"]);
    }

    [Fact]
    public void La_cle_ignore_la_casse_du_nom()
    {
        Assert.Equal(RechercheOrdinateur.Cle("Chaise.RFA", 10), RechercheOrdinateur.Cle("chaise.rfa", 10));
        Assert.NotEqual(RechercheOrdinateur.Cle("chaise.rfa", 10), RechercheOrdinateur.Cle("chaise.rfa", 11));
    }

    [Fact]
    public void Une_jonction_n_est_pas_suivie()
    {
        Creer("vrai/dedans.rfa");
        var jonction = Path.Combine(_racine, "lien");
        var cible = Path.Combine(_racine, "vrai");

        var psi = new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{jonction}\" \"{cible}\"")
        { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        using (var p = Process.Start(psi)!) { p.WaitForExit(); }
        Assert.True(Directory.Exists(jonction), "la jonction n'a pas pu être créée");

        try
        {
            var chemins = Chercher().Select(f => f.Chemin).ToList();
            Assert.Single(chemins);
            Assert.DoesNotContain(chemins, c => c.Contains(Path.DirectorySeparatorChar + "lien" + Path.DirectorySeparatorChar));
        }
        finally
        {
            // Supprime le lien seul (jamais son contenu).
            Directory.Delete(jonction, recursive: false);
        }
        Assert.True(File.Exists(Path.Combine(cible, "dedans.rfa")));
    }

    [Fact]
    public void Des_racines_qui_se_recouvrent_ne_listent_qu_une_fois()
    {
        Creer("a/sous/x.rfa");
        var trouves = RechercheOrdinateur.Chercher([_racine, Path.Combine(_racine, "a"), _racine], [], Rien, Aucun).Fichiers;
        Assert.Single(trouves);
    }

    [Fact]
    public void Une_annulation_immediate_ne_leve_rien_et_renvoie_une_liste()
    {
        Creer("a/x.rfa");
        using var source = new CancellationTokenSource();
        source.Cancel();
        var trouves = RechercheOrdinateur.Chercher([_racine], [], Rien, Aucun, null, source.Token).Fichiers;
        Assert.Empty(trouves);
    }

    [Fact]
    public void La_copie_n_ecrase_rien_et_l_original_reste_intact()
    {
        var source = Creer("src/bloc.rfa", "contenu original");
        var destination = Path.Combine(_racine, "dest");
        Directory.CreateDirectory(destination);
        var existant = Path.Combine(destination, "bloc.rfa");
        File.WriteAllText(existant, "ancien");

        var copie = RechercheOrdinateur.CopierEtVerifier(source, destination);

        Assert.NotEqual(existant, copie);
        Assert.Equal("ancien", File.ReadAllText(existant));
        Assert.Equal("contenu original", File.ReadAllText(copie));
        Assert.Equal("contenu original", File.ReadAllText(source));
    }
}
