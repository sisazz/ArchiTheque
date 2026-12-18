using System.Runtime.InteropServices;
using System.Text;

namespace ArchiTheque.App.Services;

/// <summary>Un compte d'un site (BiblioCAD, BIMobject…) : identifiant interne (stable), e-mail et mot de passe.</summary>
public sealed record CompteSite(string Id, string Email, string MotDePasse);

/// <summary>
/// Garde les comptes des sites dans le « Gestionnaire d'identification » de Windows
/// (Panneau de configuration → Gestionnaire d'identification → Informations d'identification Windows,
/// entrées « ArchiThèque:BiblioCAD:… », « ArchiThèque:BIMobject:… »). Windows les chiffre pour votre
/// session : rien n'est écrit en clair sur le disque, et ArchiThèque n'envoie chaque compte qu'à son site.
/// </summary>
public static class CoffreIdentifiants
{
    private static string Prefixe(string site) => $"ArchiThèque:{site}:";
    private const string AncienneCible = "ArchiThèque:BiblioCAD"; // un seul compte, avant les comptes multiples
    private const int TypeGenerique = 1;        // CRED_TYPE_GENERIC
    private const int PersistanceLocale = 2;    // CRED_PERSIST_LOCAL_MACHINE : ce PC, votre compte Windows
    private const int ErreurIntrouvable = 1168; // ERROR_NOT_FOUND

    /// <summary>Tous les comptes enregistrés pour ce site, triés par e-mail.</summary>
    public static IReadOnlyList<CompteSite> Lister(string site)
    {
        if (site == SiteWeb.BiblioCAD.Nom) MigrerAncienCompte();
        var prefixe = Prefixe(site);
        var comptes = new List<CompteSite>();
        if (!CredEnumerate(prefixe + "*", 0, out var nombre, out var tableau))
            return comptes;
        try
        {
            for (int i = 0; i < nombre; i++)
            {
                var identifiant = Marshal.PtrToStructure<Credential>(Marshal.ReadIntPtr(tableau, i * IntPtr.Size));
                comptes.Add(new CompteSite(identifiant.TargetName[prefixe.Length..],
                    identifiant.UserName ?? "", LireMotDePasse(identifiant)));
            }
        }
        finally
        {
            CredFree(tableau);
        }
        return comptes.OrderBy(c => c.Email, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Enregistre (ou remplace) un compte.</summary>
    public static void Enregistrer(string site, CompteSite compte) =>
        Ecrire(Prefixe(site) + compte.Id, compte.Email, compte.MotDePasse);

    /// <summary>Supprime un compte du coffre de Windows.</summary>
    public static void Supprimer(string site, string id) => Effacer(Prefixe(site) + id);

    /// <summary>Nouvel identifiant interne pour un compte.</summary>
    public static string NouvelId() => Guid.NewGuid().ToString("N")[..12];

    /// <summary>L'ancien compte unique devient un compte de la liste (une seule fois).</summary>
    private static void MigrerAncienCompte()
    {
        if (!CredRead(AncienneCible, TypeGenerique, 0, out var pointeur)) return;
        try
        {
            var ancien = Marshal.PtrToStructure<Credential>(pointeur);
            Ecrire(Prefixe(SiteWeb.BiblioCAD.Nom) + NouvelId(), ancien.UserName ?? "", LireMotDePasse(ancien));
        }
        finally
        {
            CredFree(pointeur);
        }
        Effacer(AncienneCible);
    }

    private static string LireMotDePasse(Credential identifiant) =>
        identifiant.CredentialBlobSize > 0
            ? Marshal.PtrToStringUni(identifiant.CredentialBlob, identifiant.CredentialBlobSize / 2)
            : "";

    private static void Ecrire(string cible, string email, string motDePasse)
    {
        var octets = Encoding.Unicode.GetBytes(motDePasse);
        var blob = Marshal.AllocHGlobal(Math.Max(octets.Length, 1));
        try
        {
            Marshal.Copy(octets, 0, blob, octets.Length);
            var identifiant = new Credential
            {
                Type = TypeGenerique,
                TargetName = cible,
                UserName = email,
                CredentialBlob = blob,
                CredentialBlobSize = octets.Length,
                Persist = PersistanceLocale,
            };
            if (!CredWrite(ref identifiant, 0))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
        finally
        {
            // Efface la copie du mot de passe en mémoire avant de la libérer.
            Marshal.Copy(new byte[octets.Length], 0, blob, octets.Length);
            Marshal.FreeHGlobal(blob);
            Array.Clear(octets);
        }
    }

    private static void Effacer(string cible)
    {
        if (!CredDelete(cible, TypeGenerique, 0) && Marshal.GetLastWin32Error() != ErreurIntrouvable)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }

    // ---- Fonctions de Windows (advapi32.dll) ---------------------------------------------------

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Credential
    {
        public int Flags;
        public int Type;
        public string TargetName;
        public string? Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public int CredentialBlobSize;
        public IntPtr CredentialBlob;
        public int Persist;
        public int AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias;
        public string? UserName;
    }

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredRead(string target, int type, int flags, out IntPtr credential);

    [DllImport("advapi32.dll", EntryPoint = "CredEnumerateW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredEnumerate(string filter, int flags, out int count, out IntPtr credentials);

    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredWrite(ref Credential credential, int flags);

    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredDelete(string target, int type, int flags);

    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr buffer);
}
