using System.Text.RegularExpressions;
using ArchiTheque.Core;

// Un test change la langue (réglage global) : on exécute les tests l'un après l'autre.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace ArchiTheque.Tests;

/// <summary>Vérifie que toutes les clés de texte utilisées existent dans les deux langues.</summary>
public class TextesTests
{
    /// <summary>Dossier « src » du projet, retrouvé depuis le dossier des tests compilés.</summary>
    private static readonly string DossierSource =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, @"..\..\..\..\src"));

    [Fact]
    public void Chaque_cle_utilisee_dans_le_code_existe()
    {
        // Repère « Textes.T("Cle" » dans le C# et « {loc:T Cle} » dans les fenêtres XAML.
        var motifCs = new Regex(@"Textes\.T\(\s*""([^""]+)""");
        var motifXaml = new Regex(@"\{loc:T\s+([\w.]+)\}");
        var connues = Textes.Cles.ToHashSet();
        var manquantes = new List<string>();

        foreach (var fichier in Directory.EnumerateFiles(DossierSource, "*.*", SearchOption.AllDirectories)
                     .Where(f => (f.EndsWith(".cs") || f.EndsWith(".xaml")) && !f.Contains(@"\obj\") && !f.Contains(@"\bin\")))
        {
            var contenu = File.ReadAllText(fichier);
            var cles = motifCs.Matches(contenu).Concat(motifXaml.Matches(contenu)).Select(m => m.Groups[1].Value);
            manquantes.AddRange(cles.Where(c => !connues.Contains(c)).Select(c => $"{Path.GetFileName(fichier)} : {c}"));
        }

        Assert.Empty(manquantes);
    }

    [Fact]
    public void Le_texte_change_avec_la_langue()
    {
        try
        {
            Textes.Langue = LangueChoisie.Anglais;
            Assert.Equal("To sort", Section.AClasser.Libelle());
            Assert.Equal("1.5 MB", Textes.Taille(1572864));
            Textes.Langue = LangueChoisie.Francais;
            Assert.Equal("À classer", Section.AClasser.Libelle());
            Assert.Equal("1,5 Mo", Textes.Taille(1572864));
        }
        finally
        {
            Textes.Langue = LangueChoisie.Francais;
        }
    }
}
