namespace ArchiTheque.Core;

/// <summary>
/// Lecteur minimal de « fichiers composés » Microsoft (format OLE / CFB), utilisé par Revit
/// pour ses .rfa et .rvt. Un tel fichier contient plusieurs « flux » nommés, à la manière d'un
/// mini système de fichiers ; la miniature de Revit est rangée dans le flux « RevitPreview4.0 ».
/// Lecture seule : le fichier n'est jamais modifié.
/// </summary>
public static class FichierCompose
{
    private const ulong Signature = 0xE11AB1A1E011CFD0;
    private const uint FinDeChaine = 0xFFFFFFFA; // au-delà : marqueurs spéciaux (fin, libre…)

    /// <summary>Renvoie le contenu du flux demandé, ou <c>null</c> s'il est absent ou illisible.</summary>
    public static byte[]? LireFlux(string chemin, string nomFlux)
    {
        try
        {
            using var fichier = new FileStream(chemin, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return LireFlux(fichier, nomFlux);
        }
        catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException
                                           or EndOfStreamException or ArgumentException)
        {
            return null;
        }
    }

    private static byte[]? LireFlux(FileStream fichier, string nomFlux)
    {
        var lecteur = new BinaryReader(fichier);

        // --- En-tête (512 octets) ---
        if (fichier.Length < 512 || lecteur.ReadUInt64() != Signature)
            return null;
        fichier.Position = 30;
        int tailleSecteur = 1 << lecteur.ReadUInt16();
        int tailleMiniSecteur = 1 << lecteur.ReadUInt16();
        fichier.Position = 44;
        uint nbSecteursFat = lecteur.ReadUInt32();
        uint premierSecteurRepertoire = lecteur.ReadUInt32();
        fichier.Position = 56;
        uint seuilMiniFlux = lecteur.ReadUInt32();
        uint premierSecteurMiniFat = lecteur.ReadUInt32();
        lecteur.ReadUInt32(); // nombre de secteurs mini-FAT (non nécessaire)
        uint premierSecteurDifat = lecteur.ReadUInt32();
        uint nbSecteursDifat = lecteur.ReadUInt32();

        // --- Liste des secteurs qui composent la table d'allocation (DIFAT) ---
        var secteursFat = new List<uint>();
        for (int i = 0; i < 109; i++)
            secteursFat.Add(lecteur.ReadUInt32());
        var secteurDifat = premierSecteurDifat;
        for (uint i = 0; i < nbSecteursDifat && secteurDifat < FinDeChaine; i++)
        {
            fichier.Position = (secteurDifat + 1L) * tailleSecteur;
            for (int j = 0; j < tailleSecteur / 4 - 1; j++)
                secteursFat.Add(lecteur.ReadUInt32());
            secteurDifat = lecteur.ReadUInt32();
        }

        // --- Table d'allocation (FAT) : pour chaque secteur, le secteur suivant ---
        var fat = new List<uint>();
        foreach (var secteur in secteursFat.Take((int)nbSecteursFat))
        {
            if (secteur >= FinDeChaine) continue;
            fichier.Position = (secteur + 1L) * tailleSecteur;
            for (int j = 0; j < tailleSecteur / 4; j++)
                fat.Add(lecteur.ReadUInt32());
        }

        // Lit une chaîne de secteurs en suivant la FAT (avec garde-fou contre les boucles).
        byte[] LireChaine(uint depart, long? taille)
        {
            using var tampon = new MemoryStream();
            var secteur = depart;
            for (int garde = 0; secteur < FinDeChaine && secteur < fat.Count && garde <= fat.Count; garde++)
            {
                fichier.Position = (secteur + 1L) * tailleSecteur;
                var bloc = lecteur.ReadBytes(tailleSecteur);
                tampon.Write(bloc);
                if (taille is not null && tampon.Length >= taille) break;
                secteur = fat[(int)secteur];
            }
            var donnees = tampon.ToArray();
            return taille is not null && donnees.Length > taille ? donnees[..(int)taille] : donnees;
        }

        // --- Répertoire : entrées de 128 octets décrivant chaque flux ---
        var repertoire = LireChaine(premierSecteurRepertoire, null);
        uint departMiniFlux = 0;
        long tailleMiniFlux = 0;
        for (int position = 0; position + 128 <= repertoire.Length; position += 128)
        {
            var entree = repertoire.AsSpan(position, 128);
            int longueurNom = BitConverter.ToUInt16(entree[64..66]);
            byte type = entree[66];
            uint depart = BitConverter.ToUInt32(entree[116..120]);
            long taille = (long)BitConverter.ToUInt64(entree[120..128]);
            if (tailleSecteur == 512) taille &= 0xFFFFFFFF; // version 3 : seuls 32 bits sont valides

            if (type == 5) // entrée racine : elle porte le « mini-flux » des petits flux
            {
                departMiniFlux = depart;
                tailleMiniFlux = taille;
                continue;
            }
            if (type != 2 || longueurNom < 2 || longueurNom > 64) continue;

            var nom = System.Text.Encoding.Unicode.GetString(entree[..(longueurNom - 2)]);
            if (!string.Equals(nom, nomFlux, StringComparison.OrdinalIgnoreCase)) continue;

            if (taille >= seuilMiniFlux)
                return LireChaine(depart, taille);

            // Petit flux : il est rangé dans le mini-flux, découpé en mini-secteurs.
            var miniFlux = LireChaine(departMiniFlux, tailleMiniFlux);
            var miniFat = LireChaine(premierSecteurMiniFat, null);
            using var resultat = new MemoryStream();
            var miniSecteur = depart;
            for (int garde = 0; miniSecteur < FinDeChaine && resultat.Length < taille && garde < miniFat.Length / 4; garde++)
            {
                long debut = (long)miniSecteur * tailleMiniSecteur;
                if (debut + tailleMiniSecteur > miniFlux.Length) break;
                resultat.Write(miniFlux, (int)debut, tailleMiniSecteur);
                miniSecteur = BitConverter.ToUInt32(miniFat, (int)miniSecteur * 4);
            }
            var octets = resultat.ToArray();
            return octets.Length > taille ? octets[..(int)taille] : octets;
        }
        return null;
    }
}
