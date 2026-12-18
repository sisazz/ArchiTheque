using ArchiTheque.Core;

namespace ArchiTheque.Tests;

/// <summary>Vérifie la commande envoyée à AutoCAD (jalon J6), sans AutoCAD.</summary>
public class CommandeAutoCADTests
{
    [Fact]
    public void Un_nouveau_bloc_est_insere_depuis_son_fichier()
    {
        var commande = CommandeAutoCAD.Insertion(@"C:\biblio\bibliothèques autocad\canapé d'angle.dwg", blocExiste: false);
        Assert.Equal("(command \"_.-INSERT\" \"C:/biblio/bibliothèques autocad/canapé d'angle.dwg\" \"_S\" 1 \"_R\" 0 pause) ", commande);
    }

    [Fact]
    public void Un_bloc_deja_present_est_insere_par_son_nom_sans_redefinition()
    {
        var commande = CommandeAutoCAD.Insertion(@"C:\biblio\table.dwg", blocExiste: true);
        Assert.Equal("(command \"_.-INSERT\" \"table\" \"_S\" 1 \"_R\" 0 pause) ", commande);
    }

    [Fact]
    public void Le_nom_du_bloc_est_le_nom_du_fichier()
    {
        Assert.Equal("植物设计图例", CommandeAutoCAD.NomBloc(@"C:\biblio\植物设计图例.dwg"));
    }
}
