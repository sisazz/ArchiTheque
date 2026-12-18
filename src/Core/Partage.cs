using System.IO.Compression;
using System.Text.Json;

namespace ArchiTheque.Core;

/// <summary>Un élément à partager, à l'endroit de l'arbre où il a été choisi (section et dossier virtuel).</summary>
public sealed record ElementAPartager(RessourceResume Ressource, Section Section, long? DossierId);

/// <summary>Ce qui a été mis dans le .zip partagé.</summary>
public sealed record ResultatPartage(int Elements, int Fichiers, long Taille, int Manquants);

/// <summary>
/// Partage d'éléments : un .zip avec des COPIES des fichiers, rangées comme l'arbre d'ArchiThèque
/// (Revit\Portes\…, AutoCAD\Mobilier\…), plus une fiche d'infos (noms, tags, descriptions, source).
/// Le .zip s'ouvre sans ArchiThèque. Les fichiers d'origine ne sont jamais modifiés ni déplacés.
/// </summary>
public static class Partage
{
    /// <summary>Fiche d'infos placée à la racine du .zip.</summary>
    public const string NomFiche = "architheque-partage.json";

    /// <summary>Dossier du .zip pour une section et un dossier virtuel (ex. « Revit/Portes/Intérieures »).</summary>
    public static string DossierDansZip(Section section, long? dossierId, IReadOnlyDictionary<long, Dossier> dossiers)
    {
        var parties = new List<string>();
        for (var courant = dossierId; courant is not null && dossiers.TryGetValue(courant.Value, out var dossier); courant = dossier.ParentId)
            parties.Insert(0, NomValide(dossier.Nom));
        parties.Insert(0, NomValide(section.Libelle()));
        return string.Join('/', parties);
    }

    /// <summary>
    /// Crée le .zip (le remplace s'il existe). Un élément choisi à deux endroits de l'arbre y figure deux fois,
    /// comme dans l'arbre. Les fichiers disparus du disque sont comptés comme « manquants » et sautés.
    /// </summary>
    /// <param name="progression">Appelé après chaque élément, avec le nombre d'éléments traités.</param>
    public static ResultatPartage Creer(string cheminZip, IReadOnlyList<ElementAPartager> elements,
        IReadOnlyDictionary<long, Dossier> dossiers, Action<int>? progression = null)
    {
        var fiche = new List<object>();
        var nomsPris = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int fichiers = 0, manquants = 0, traites = 0, partages = 0;
        long taille = 0;

        if (File.Exists(cheminZip)) File.Delete(cheminZip);
        try
        {
            using (var zip = ZipFile.Open(cheminZip, ZipArchiveMode.Create))
            {
                foreach (var element in elements)
                {
                    var ressource = element.Ressource;
                    var dossier = DossierDansZip(element.Section, element.DossierId, dossiers);
                    if (!File.Exists(ressource.Chemin))
                    {
                        manquants++;
                        progression?.Invoke(++traites);
                        continue;
                    }

                    // Le fichier lui-même, puis, pour un matériau PBR, ses autres images (dans le même dossier).
                    var chemins = ressource.Maps.Select(m => m.Chemin).Prepend(ressource.Chemin)
                        .Distinct(StringComparer.OrdinalIgnoreCase).Where(File.Exists).ToList();
                    var places = new List<string>();
                    foreach (var chemin in chemins)
                    {
                        var dansZip = NomLibre(dossier, Path.GetFileName(chemin), nomsPris);
                        zip.CreateEntryFromFile(chemin, dansZip, CompressionLevel.Fastest);
                        places.Add(dansZip);
                        fichiers++;
                        taille += new FileInfo(chemin).Length;
                    }

                    fiche.Add(new
                    {
                        fichier = places[0],
                        nom = ressource.NomPersonnalise ?? ressource.Nom,
                        section = element.Section.Code(),
                        dossier,
                        description = ressource.Description,
                        tags = ressource.Tags,
                        source = ressource.Source,
                        maps = places.Skip(1).ToList(),
                    });
                    partages++;
                    progression?.Invoke(++traites);
                }

                var entree = zip.CreateEntry(NomFiche);
                using var flux = entree.Open();
                JsonSerializer.Serialize(flux, new
                {
                    logiciel = "ArchiThèque",
                    version = 1,
                    date = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                    elements = fiche,
                }, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            }
            return new ResultatPartage(partages, fichiers, taille, manquants);
        }
        catch
        {
            // .zip incomplet : on ne le laisse pas traîner.
            try { File.Delete(cheminZip); } catch (IOException) { }
            throw;
        }
    }

    /// <summary>Nom libre dans ce dossier du .zip : « porte.rfa », sinon « porte (2).rfa »…</summary>
    private static string NomLibre(string dossier, string nom, HashSet<string> pris)
    {
        var baseNom = Path.GetFileNameWithoutExtension(nom);
        var extension = Path.GetExtension(nom);
        var candidat = $"{dossier}/{nom}";
        for (var n = 2; !pris.Add(candidat); n++)
            candidat = $"{dossier}/{baseNom} ({n}){extension}";
        return candidat;
    }

    /// <summary>Retire les caractères interdits dans un nom de dossier Windows.</summary>
    private static string NomValide(string nom)
    {
        var propre = string.Concat(nom.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim().TrimEnd('.');
        return propre.Length == 0 ? "_" : propre;
    }
}
