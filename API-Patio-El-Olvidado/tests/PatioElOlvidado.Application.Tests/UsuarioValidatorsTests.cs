using PatioElOlvidado.Application.DTOs.Usuarios;
using PatioElOlvidado.Application.Validators;

namespace PatioElOlvidado.Application.Tests;

public class UsuarioValidatorsTests
{
    private readonly CreateUsuarioRequestValidator _create = new();
    private readonly UpdateUsuarioRequestValidator _update = new();

    [Theory]
    [InlineData("Ana")]
    [InlineData("Juan1")]
    [InlineData("A1bc")]
    [InlineData("Franco_Prueba")]
    public void Create_NombreInvalido_Falla(string nombre)
    {
        var result = _create.Validate(Create(nombre));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == "Nombre");
    }

    [Theory]
    [InlineData("Juan")]
    [InlineData("José")]
    [InlineData("Ana María")]
    public void Create_NombreValido_Pasa(string nombre)
    {
        var result = _create.Validate(Create(nombre));
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Create_TarifaCero_Falla()
    {
        var req = Create("Juan");
        req.TarifaHora = 0;
        var result = _create.Validate(req);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == "TarifaHora");
    }

    [Fact]
    public void Create_TelefonoLargo_Falla()
    {
        var req = Create("Juan");
        req.Telefono = new string('1', 31);
        var result = _create.Validate(req);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == "Telefono");
    }

    [Fact]
    public void Update_NombreConNumeros_Falla()
    {
        var result = _update.Validate(new UpdateUsuarioRequest
        {
            Nombre = "Juan2",
            Email = "juan@patioelolvidado.local",
            RolId = 1,
        });
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("números"));
    }

    private static CreateUsuarioRequest Create(string nombre) => new()
    {
        Nombre = nombre,
        Email = "nuevo@patioelolvidado.local",
        Password = "Prueba123!",
        RolId = 1,
    };
}
