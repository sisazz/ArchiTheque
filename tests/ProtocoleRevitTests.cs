using System.IO.Pipes;
using System.Text;
using ArchiTheque.Core;

namespace ArchiTheque.Tests;

/// <summary>
/// Tests du dialogue ArchiThèque ↔ add-in Revit, sans Revit : un faux « Revit » répond sur un canal
/// au nom unique, pour ne jamais interférer avec un vrai Revit ouvert.
/// </summary>
public class ProtocoleRevitTests
{
    [Fact]
    public void Une_demande_garde_toutes_ses_informations()
    {
        var demande = new DemandeRevit(ProtocoleRevit.ActionCharger, @"C:\biblio\revit\Canapé « été ».rfa", "fr");
        Assert.Equal(demande, ProtocoleRevit.Lire<DemandeRevit>(ProtocoleRevit.Ecrire(demande)));
        Assert.Null(ProtocoleRevit.Lire<DemandeRevit>("pas du json"));
    }

    [Theory]
    [InlineData(@"C:\biblio\Chaise.RFA", true)]
    [InlineData(@"\\serveur\biblio\Chaise.rfa", true)] // bibliothèque sur un serveur : permise
    [InlineData(@"C:\biblio\projet.rvt", false)]
    [InlineData("Chaise.rfa", false)]
    [InlineData(null, false)]
    public void Seules_les_familles_au_chemin_complet_sont_acceptees(string? chemin, bool attendu) =>
        Assert.Equal(attendu, ProtocoleRevit.CheminAccepte(chemin));

    [Fact]
    public async Task Sans_Revit_l_envoi_renvoie_null_rapidement()
    {
        var reponse = await ProtocoleRevit.EnvoyerAsync(
            new DemandeRevit(ProtocoleRevit.ActionCharger, "x.rfa", "fr"), $"ArchiTheque.Test.{Guid.NewGuid():N}", delaiMs: 300);
        Assert.Null(reponse);
    }

    [Fact]
    public async Task Un_faux_Revit_recoit_la_demande_et_repond()
    {
        var canal = $"ArchiTheque.Test.{Guid.NewGuid():N}";
        DemandeRevit? recue = null;

        var fauxRevit = Task.Run(async () =>
        {
            using var serveur = new NamedPipeServerStream(canal, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await serveur.WaitForConnectionAsync();
            using var lecteur = new StreamReader(serveur, Encoding.UTF8, leaveOpen: true);
            using var ecrivain = new StreamWriter(serveur, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
            recue = ProtocoleRevit.Lire<DemandeRevit>(await lecteur.ReadLineAsync());
            await ecrivain.WriteLineAsync(ProtocoleRevit.Ecrire(new ReponseRevit(true, "Transmis à Revit.")));
        });

        var demande = new DemandeRevit(ProtocoleRevit.ActionCharger, @"C:\biblio\revit\Chaise.rfa", "fr");
        var reponse = await ProtocoleRevit.EnvoyerAsync(demande, canal, delaiMs: 3000);
        await fauxRevit;

        Assert.Equal(demande, recue);
        Assert.Equal(new ReponseRevit(true, "Transmis à Revit."), reponse);
    }
}
