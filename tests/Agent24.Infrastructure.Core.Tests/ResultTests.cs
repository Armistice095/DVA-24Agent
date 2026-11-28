using Agent24.SharedKernel;

namespace Agent24.Infrastructure.Core.Tests;

public class ResultTests
{
    [Fact]
    public void Un_succes_ne_porte_pas_d_erreur()
    {
        var result = Result.Success();

        Assert.True(result.IsSuccess);
        Assert.Equal(Error.None, result.Error);
    }

    [Fact]
    public void Un_echec_porte_son_erreur()
    {
        var error = Error.NotFound("x.absent", "Introuvable");

        var result = Result.Failure(error);

        Assert.True(result.IsFailure);
        Assert.Equal(error, result.Error);
    }

    [Fact]
    public void Lire_la_valeur_d_un_echec_leve_une_exception()
    {
        Result<int> result = Error.Failure("x.ko", "Échec");

        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void Conversion_implicite_depuis_une_valeur()
    {
        Result<int> result = 42;

        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void Un_echec_sans_erreur_est_refuse()
    {
        Assert.Throws<InvalidOperationException>(() => Result.Failure(Error.None));
    }
}
