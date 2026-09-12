using FluentValidation.TestHelper;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Validadores;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Validadores;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Validadores;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Validadores;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Validadores;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Validadores;

namespace SICAFIN.Tests.Application;

public sealed class ValidadoresTests
{
    private const string CedulaValida = "1101010104";
    private const string RucValido = "1101010104001";

    [Fact]
    public void RegistrarClienteValidator_CedulaValida_PasaSinErrores()
    {
        var validator = new RegistrarClienteValidator();
        var comando = new RegistrarCliente(
            NumeroDocumento: CedulaValida,
            TipoDocumento: "Cedula",
            Nombres: "Carlos",
            Apellidos: "Andrade",
            SucursalId: Guid.NewGuid(),
            UsuarioId: "admin",
            Email: "carlos@dominio.com");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("1234567890")]
    [InlineData("1101010105")]
    [InlineData("0000000000")]
    [InlineData("abcdefghij")]
    public void RegistrarClienteValidator_CedulaInvalida_FallaConMensajeEspecifico(string cedulaInvalida)
    {
        var validator = new RegistrarClienteValidator();
        var comando = new RegistrarCliente(
            NumeroDocumento: cedulaInvalida,
            TipoDocumento: "Cedula",
            Nombres: "Carlos",
            Apellidos: "Andrade",
            SucursalId: Guid.NewGuid(),
            UsuarioId: "admin");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.NumeroDocumento)
            .WithErrorMessage("La cédula ecuatoriana no es válida.");
    }

    [Fact]
    public void RegistrarClienteValidator_RucValido_PasaSinErrores()
    {
        var validator = new RegistrarClienteValidator();
        var comando = new RegistrarCliente(
            NumeroDocumento: RucValido,
            TipoDocumento: "Ruc",
            Nombres: "Comercial",
            Apellidos: "S.A.",
            SucursalId: Guid.NewGuid(),
            UsuarioId: "admin");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("1101010105001")] // Cédula interna inválida
    [InlineData("1101010104002")] // No termina en 001 para persona natural
    [InlineData("9999999999999")]
    public void RegistrarClienteValidator_RucInvalido_Falla(string rucInvalido)
    {
        var validator = new RegistrarClienteValidator();
        var comando = new RegistrarCliente(
            NumeroDocumento: rucInvalido,
            TipoDocumento: "Ruc",
            Nombres: "Empresa",
            Apellidos: "Prueba",
            SucursalId: Guid.NewGuid(),
            UsuarioId: "admin");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.NumeroDocumento)
            .WithErrorMessage("El RUC ecuatoriano no es válido.");
    }

    [Fact]
    public void RegistrarClienteValidator_CamposRequeridosVacios_GeneraMultiplesErrores()
    {
        var validator = new RegistrarClienteValidator();
        var comando = new RegistrarCliente(
            NumeroDocumento: "",
            TipoDocumento: "Inexistente",
            Nombres: "",
            Apellidos: "",
            SucursalId: Guid.Empty,
            UsuarioId: "",
            Email: "correo-invalido");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.NumeroDocumento);
        resultado.ShouldHaveValidationErrorFor(x => x.TipoDocumento);
        resultado.ShouldHaveValidationErrorFor(x => x.Nombres);
        resultado.ShouldHaveValidationErrorFor(x => x.Apellidos);
        resultado.ShouldHaveValidationErrorFor(x => x.SucursalId);
        resultado.ShouldHaveValidationErrorFor(x => x.UsuarioId);
        resultado.ShouldHaveValidationErrorFor(x => x.Email);
    }

    [Theory]
    [InlineData("ab", "Clave123", "El código debe tener al menos 3 caracteres.")]
    [InlineData("usuario1", "12345", "La clave debe tener al menos 6 caracteres.")]
    public void RegistrarUsuarioValidator_CamposCasiValidos_FallaReglasLongitud(
        string codigo, string clave, string errorEsperado)
    {
        var validator = new RegistrarUsuarioValidator();
        var comando = new RegistrarUsuario(
            Codigo: codigo,
            Nombres: "Juan Perez",
            ClavePlana: clave,
            RolId: Guid.NewGuid(),
            UsuarioId: "admin");

        var resultado = validator.TestValidate(comando);
        Assert.Contains(resultado.Errors, e => e.ErrorMessage == errorEsperado);
    }

    [Fact]
    public void AbrirTurnoValidator_SaldoInicialNegativo_Falla()
    {
        var validator = new AbrirTurnoValidator();
        var comando = new AbrirTurno(Guid.NewGuid(), Guid.NewGuid(), -50m, "cajero1");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.SaldoInicial)
            .WithErrorMessage("El saldo inicial no puede ser negativo.");
    }

    [Fact]
    public void AbrirTurnoValidator_SaldoCero_EsValido()
    {
        var validator = new AbrirTurnoValidator();
        var comando = new AbrirTurno(Guid.NewGuid(), Guid.NewGuid(), 0m, "cajero1");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("1.1.01.01", true)]
    [InlineData("1.1", true)]
    [InlineData("2", true)]
    [InlineData("1..1", false)]
    [InlineData("ABC", false)]
    [InlineData("1.1.A", false)]
    public void CrearCuentaContableValidator_FormatoCodigoJerarquico(string codigo, bool esperadoValido)
    {
        var validator = new CrearCuentaContableValidator();
        var comando = new CrearCuentaContable(codigo, "Caja General", true, "contador");

        var resultado = validator.TestValidate(comando);
        if (esperadoValido)
        {
            resultado.ShouldNotHaveValidationErrorFor(x => x.Codigo);
        }
        else
        {
            resultado.ShouldHaveValidationErrorFor(x => x.Codigo);
        }
    }

    [Fact]
    public void SolicitarCreditoValidator_MontoCeroONegativo_Falla()
    {
        var validator = new SolicitarCreditoValidator();
        var comando = new SolicitarCredito(Guid.NewGuid(), Guid.NewGuid(), 0m, 12, "oficial");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Monto)
            .WithErrorMessage("El monto solicitado debe ser mayor a cero.");
    }

    [Fact]
    public void PagarCuotaValidator_MontoNegativo_Falla()
    {
        var validator = new PagarCuotaValidator();
        var comando = new PagarCuota(Guid.NewGuid(), -10m, Guid.NewGuid(), "cajero");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Monto)
            .WithErrorMessage("El monto a pagar debe ser mayor a cero.");
    }

    [Fact]
    public void DepositarAhorroValidator_MontoCero_Falla()
    {
        var validator = new DepositarAhorroValidator();
        var comando = new DepositarAhorro(Guid.NewGuid(), 0m, Guid.NewGuid(), "cajero");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Monto)
            .WithErrorMessage("El monto del depósito debe ser mayor a cero.");
    }

    [Fact]
    public void RetirarAhorroValidator_MontoCero_Falla()
    {
        var validator = new RetirarAhorroValidator();
        var comando = new RetirarAhorro(Guid.NewGuid(), 0m, Guid.NewGuid(), "cajero");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Monto)
            .WithErrorMessage("El monto del retiro debe ser mayor a cero.");
    }
}
