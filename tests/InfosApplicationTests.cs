using ArchiTheque.Core;

namespace ArchiTheque.Tests;

/// <summary>
/// Premier test automatique : il vérifie simplement que la chaîne de test fonctionne.
/// Les vrais tests (indexation, doublons…) arriveront au jalon J1.
/// </summary>
public class InfosApplicationTests
{
    [Fact]
    public void Le_titre_contient_le_nom_et_la_version()
    {
        Assert.Equal("ArchiThèque 1.0.1", InfosApplication.Titre);
    }
}
