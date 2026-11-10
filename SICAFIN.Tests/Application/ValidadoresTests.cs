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
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Validadores;
using SICAFIN.Application.Notificaciones;
using SICAFIN.Application.Notificaciones.Validadores;
using SICAFIN.Application.Personal.Comandos;
using SICAFIN.Application.Personal.Validadores;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Validadores;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Validadores;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Creditos;
using SICAFIN.Application.Contabilidad.Dtos;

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

    [Fact]
    public void RegistrarAsientoManualValidator_AsientoCuadrado_PasaSinErrores()
    {
        var validator = new RegistrarAsientoManualValidator();
        var partidas = new List<SICAFIN.Application.Contabilidad.Dtos.PartidaDto>
        {
            new("1.1.01", 100m, 0m),
            new("2.1.01", 0m, 100m)
        };
        var comando = new RegistrarAsientoManual("Diario", DateOnly.FromDateTime(DateTime.Today), "Asiento test", null, "contador", partidas);

        var resultado = validator.TestValidate(comando);
        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void RegistrarAsientoManualValidator_AsientoDescuadrado_FallaConMensajeEspecifico()
    {
        var validator = new RegistrarAsientoManualValidator();
        var partidas = new List<SICAFIN.Application.Contabilidad.Dtos.PartidaDto>
        {
            new("1.1.01", 100m, 0m),
            new("2.1.01", 0m, 80m)
        };
        var comando = new RegistrarAsientoManual("Diario", DateOnly.FromDateTime(DateTime.Today), "Asiento descuadrado", null, "contador", partidas);

        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Partidas)
            .WithErrorMessage("El asiento contable no está cuadrado. La suma de débitos debe ser igual a la suma de créditos.");
    }

    [Fact]
    public void RegistrarAsientoManualValidator_MenosDeDosPartidas_Falla()
    {
        var validator = new RegistrarAsientoManualValidator();
        var partidas = new List<SICAFIN.Application.Contabilidad.Dtos.PartidaDto>
        {
            new("1.1.01", 100m, 0m)
        };
        var comando = new RegistrarAsientoManual("Diario", DateOnly.FromDateTime(DateTime.Today), "Asiento incompleto", null, "contador", partidas);

        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Partidas)
            .WithErrorMessage("El asiento debe tener al menos dos partidas contables.");
    }

    [Theory]
    [InlineData(2026, 0, false)]
    [InlineData(2026, 13, false)]
    [InlineData(1999, 5, false)]
    [InlineData(2105, 5, false)]
    [InlineData(2026, 9, true)]
    public void AbrirPeriodoValidator_RangosAnioMes(int anio, int mes, bool esperadoValido)
    {
        var validator = new AbrirPeriodoValidator();
        var comando = new AbrirPeriodo(anio, mes, "contador");

        var resultado = validator.TestValidate(comando);
        if (esperadoValido)
        {
            resultado.ShouldNotHaveAnyValidationErrors();
        }
        else
        {
            Assert.NotEmpty(resultado.Errors);
        }
    }

    [Fact]
    public void ComprarCertificadosValidator_CertificadosCeroONegativo_Falla()
    {
        var validator = new SICAFIN.Application.Aportes.Validadores.ComprarCertificadosValidator();
        var comando = new SICAFIN.Application.Aportes.Comandos.ComprarCertificados(
            Guid.NewGuid(), 0, Guid.NewGuid(), "socio1");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Certificados)
            .WithErrorMessage("La cantidad de certificados debe ser mayor a cero.");
    }

    [Fact]
    public void ComprarCertificadosValidator_DatosCorrectos_Pasa()
    {
        var validator = new SICAFIN.Application.Aportes.Validadores.ComprarCertificadosValidator();
        var comando = new SICAFIN.Application.Aportes.Comandos.ComprarCertificados(
            Guid.NewGuid(), 5, Guid.NewGuid(), "socio1");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void CrearProductoCreditoValidator_MontoMaximoMenorQueMinimo_Falla()
    {
        var validator = new SICAFIN.Application.Productos.Validadores.CrearProductoCreditoValidator();
        var comando = new SICAFIN.Application.Productos.Comandos.CrearProductoCredito(
            Nombre: "Crédito Micro",
            TasaInteresAnual: 15.5m,
            MontoMinimo: 1000m,
            MontoMaximo: 500m, // Inconsistente
            PlazoMaximoMeses: 36,
            UsuarioId: "admin");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.MontoMaximo)
            .WithErrorMessage("El monto máximo debe ser mayor o igual al monto mínimo.");
    }

    [Fact]
    public void CambiarClaveValidator_ClaveNuevaCorta_Falla()
    {
        var validator = new SICAFIN.Application.Seguridad.Validadores.CambiarClaveValidator();
        var comando = new SICAFIN.Application.Seguridad.Comandos.CambiarClave(
            Guid.NewGuid(), "ClaveAnterior123", "123");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.ClaveNuevaPlana)
            .WithErrorMessage("La clave nueva debe tener al menos 6 caracteres.");
    }

    [Fact]
    public void CrearPersonalValidator_CedulaInvalida_Falla()
    {
        var validator = new SICAFIN.Application.Personal.Validadores.CrearPersonalValidator();
        var comando = new SICAFIN.Application.Personal.Comandos.CrearPersonal(
            Nombres: "Ana",
            Apellidos: "Lopez",
            Cedula: "1101010105", // Invalida
            Celular: "0999999999",
            SucursalId: Guid.NewGuid(),
            EsOficialCredito: true,
            UsuarioId: "admin");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Cedula)
            .WithErrorMessage("La cédula ecuatoriana no es válida.");
    }

    [Fact]
    public void CrearPersonalValidator_CedulaValida_Pasa()
    {
        var validator = new SICAFIN.Application.Personal.Validadores.CrearPersonalValidator();
        var comando = new SICAFIN.Application.Personal.Comandos.CrearPersonal(
            Nombres: "Ana",
            Apellidos: "Lopez",
            Cedula: CedulaValida,
            Celular: "0999999999",
            SucursalId: Guid.NewGuid(),
            EsOficialCredito: true,
            UsuarioId: "admin");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("US", false)]
    [InlineData("USDD", false)]
    [InlineData("USD", true)]
    public void CrearMonedaValidator_CodigoIsoLongitud(string codigo, bool esperadoValido)
    {
        var validator = new SICAFIN.Application.Catalogos.Validadores.CrearMonedaValidator();
        var comando = new SICAFIN.Application.Catalogos.Comandos.CrearMoneda(
            codigo, "Dólar", 2, 1m, "admin");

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
    public void CerrarTurnoValidator_SaldoConteoNegativo_Falla()
    {
        var validator = new SICAFIN.Application.Caja.Validadores.CerrarTurnoValidator();
        var comando = new SICAFIN.Application.Caja.Comandos.CerrarTurno(Guid.NewGuid(), -1m, "cajero");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.SaldoConteo)
            .WithErrorMessage("El saldo final de conteo no puede ser negativo.");
    }

    [Fact]
    public void PagarCargoValidator_MontoCeroONegativo_Falla()
    {
        var validator = new SICAFIN.Application.Clientes.Validadores.PagarCargoValidator();
        var comando = new SICAFIN.Application.Clientes.Comandos.PagarCargo(
            Guid.NewGuid(), 0m, Guid.NewGuid(), "cajero");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Monto)
            .WithErrorMessage("El monto del pago debe ser mayor a cero.");
    }

    [Fact]
    public void AgregarGaranteValidator_MontoGarantiaCero_Falla()
    {
        var validator = new SICAFIN.Application.Creditos.Validadores.AgregarGaranteValidator();
        var comando = new SICAFIN.Application.Creditos.Comandos.AgregarGarante(
            Guid.NewGuid(), Guid.NewGuid(), 0m, "oficial");

        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.MontoGarantia)
            .WithErrorMessage("El monto de la garantía debe ser mayor a cero.");
    }

    [Fact]
    public void AprobarClienteValidator_DatosValidos_PasaSinErrores()
    {
        var validator = new AprobarClienteValidator();
        var resultado = validator.TestValidate(new AprobarCliente(Guid.NewGuid(), "admin"));
        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void AprobarClienteValidator_SinUsuario_Falla()
    {
        var validator = new AprobarClienteValidator();
        var resultado = validator.TestValidate(new AprobarCliente(Guid.NewGuid(), ""));
        resultado.ShouldHaveValidationErrorFor(x => x.UsuarioId);
    }

    [Fact]
    public void RechazarClienteValidator_SinMotivo_Falla()
    {
        var validator = new RechazarClienteValidator();
        var resultado = validator.TestValidate(new RechazarCliente(Guid.NewGuid(), "admin", ""));
        resultado.ShouldHaveValidationErrorFor(x => x.Motivo);
    }

    [Fact]
    public void AnularCargoValidator_SinMotivo_Falla()
    {
        var validator = new AnularCargoValidator();
        var resultado = validator.TestValidate(new AnularCargo(Guid.NewGuid(), "", "admin"));
        resultado.ShouldHaveValidationErrorFor(x => x.Motivo);
    }

    [Fact]
    public void ExonerarCargoValidator_MontoCeroONegativo_Falla()
    {
        var validator = new ExonerarCargoValidator();
        var resultado = validator.TestValidate(new ExonerarCargo(Guid.NewGuid(), 0m, "Exoneración", Guid.NewGuid(), "admin"));
        resultado.ShouldHaveValidationErrorFor(x => x.Monto);
    }

    [Fact]
    public void CrearFeriadoValidator_RangoInvertido_Falla()
    {
        var validator = new CrearFeriadoValidator();
        var comando = new CrearFeriado("Año Nuevo", new DateOnly(2026, 1, 5), new DateOnly(2026, 1, 1), "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Hasta);
    }

    [Fact]
    public void CrearRangoMoraValidator_PorcentajeInvalido_Falla()
    {
        var validator = new CrearRangoMoraValidator();
        var comando = new CrearRangoMora("R1", "0-30", 1, 30, 150m, Guid.NewGuid(), "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.ProvisionPorcentaje);
    }

    [Fact]
    public void CrearMapeoRolCreditoValidator_SinCuenta_Falla()
    {
        var validator = new CrearMapeoRolCreditoValidator();
        var comando = new CrearMapeoRolCredito(
            Guid.NewGuid(), SICAFIN.Domain.Contabilidad.RolContableCredito.CarteraDeCreditos, "", null, "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.CuentaCodigo);
    }

    [Fact]
    public void CrearMapeoRolAporteValidator_RolInvalido_Falla()
    {
        var validator = new CrearMapeoRolAporteValidator();
        var comando = new CrearMapeoRolAporte(
            Guid.NewGuid(), (SICAFIN.Domain.Contabilidad.RolContableAporte)99, "3.1.03.05.05", null, "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Rol);
    }

    [Fact]
    public void SolicitarReestructuraValidator_MotivoVacio_Falla()
    {
        var validator = new SolicitarReestructuraValidator();
        var comando = new SolicitarReestructura(Guid.NewGuid(), SICAFIN.Domain.Creditos.TipoReestructura.ExtensionPlazo, 6, 0, null, "", "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Motivo);
    }

    [Fact]
    public void EjecutarGaranteValidator_MontoCero_Falla()
    {
        var validator = new EjecutarGaranteValidator();
        var comando = new EjecutarGarante(Guid.NewGuid(), 0, 0m, Guid.NewGuid(), "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Monto);
    }

    [Fact]
    public void ActualizarProductoCreditoValidator_MontoMaximoMenorQueMinimo_Falla()
    {
        var validator = new ActualizarProductoCreditoValidator();
        var comando = new ActualizarProductoCredito(Guid.NewGuid(), 15m, 1000m, 500m, 24, "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.MontoMaximo);
    }

    [Fact]
    public void BloquearUsuarioValidator_SinMotivo_Falla()
    {
        var validator = new BloquearUsuarioValidator();
        var comando = new BloquearUsuario(Guid.NewGuid(), "admin", "");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Motivo);
    }

    [Fact]
    public void MarcarNotificacionLeidaValidator_GuidVacio_Falla()
    {
        var validator = new MarcarNotificacionLeidaValidator();
        var comando = new MarcarNotificacionLeida(Guid.Empty, "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.NotificacionId);
    }

    [Fact]
    public void DepositarAhorroValidator_MontoConMasDeDosDecimales_Falla()
    {
        var validator = new DepositarAhorroValidator();
        var comando = new DepositarAhorro(Guid.NewGuid(), 100.123m, Guid.NewGuid(), "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Monto);
    }

    [Fact]
    public void DepositarAhorroValidator_MontoConDosDecimales_Pasa()
    {
        var validator = new DepositarAhorroValidator();
        var comando = new DepositarAhorro(Guid.NewGuid(), 100.25m, Guid.NewGuid(), "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldNotHaveValidationErrorFor(x => x.Monto);
    }

    [Fact]
    public void RetirarAhorroValidator_MontoConMasDeDosDecimales_Falla()
    {
        var validator = new RetirarAhorroValidator();
        var comando = new RetirarAhorro(Guid.NewGuid(), 50.999m, Guid.NewGuid(), "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Monto);
    }

    [Fact]
    public void RegistrarMovimientoTurnoValidator_TipoInvalido_Falla()
    {
        var validator = new RegistrarMovimientoTurnoValidator();
        var comando = new RegistrarMovimientoTurno(Guid.NewGuid(), "Invalido", 10m, "admin", "Detalle");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Tipo);
    }

    [Fact]
    public void RegistrarMovimientoTurnoValidator_MontoConMasDeDosDecimales_Falla()
    {
        var validator = new RegistrarMovimientoTurnoValidator();
        var comando = new RegistrarMovimientoTurno(Guid.NewGuid(), "Entrada", 10.555m, "admin", "Detalle");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Monto);
    }

    [Fact]
    public void CrearCargoValidator_AplicaAInvalido_Falla()
    {
        var validator = new CrearCargoValidator();
        var comando = new CrearCargo("Cargo X", 10m, "Invalido", "Apertura", "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.AplicaA);
    }

    [Fact]
    public void CrearCargoValidator_MomentoInvalido_Falla()
    {
        var validator = new CrearCargoValidator();
        var comando = new CrearCargo("Cargo X", 10m, "Ahorro", "Invalido", "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Momento);
    }

    [Fact]
    public void CrearServicioExternoValidator_TipoInvalido_Falla()
    {
        var validator = new CrearServicioExternoValidator();
        var comando = new CrearServicioExterno("Servicio X", "Paloma", "http://x", null, "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Tipo);
    }

    [Fact]
    public void AgregarDireccionValidator_TipoInvalido_Falla()
    {
        var validator = new AgregarDireccionValidator();
        var comando = new AgregarDireccion(Guid.NewGuid(), "Invalido", "Quito", "Pichincha", "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Tipo);
    }

    [Fact]
    public void AgregarFamiliarValidator_ParentescoInvalido_Falla()
    {
        var validator = new AgregarFamiliarValidator();
        var comando = new AgregarFamiliar(Guid.NewGuid(), "Juan", "Invalido", "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Parentesco);
    }

    [Fact]
    public void CrearProductoAhorroValidator_TipoInvalido_Falla()
    {
        var validator = new CrearProductoAhorroValidator();
        var comando = new CrearProductoAhorro("Prod A", "Invalido", 5m, "admin", NombreCorto: "T001");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Tipo);
    }

    [Fact]
    public void CrearRolValidator_PermisosVacios_Falla()
    {
        var validator = new CrearRolValidator();
        var comando = new CrearRol("Rol Admin", "Desc", new List<string>(), "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Permisos);
    }

    [Fact]
    public void RegistrarAsientoManualValidator_PartidaConDebeYHaberSimultaneos_Falla()
    {
        var validator = new RegistrarAsientoManualValidator();
        var comando = new RegistrarAsientoManual(
            "Diario",
            DateOnly.FromDateTime(DateTime.Today),
            "Asiento manual",
            null,
            "admin",
            [new PartidaDto("1.1.01", 10m, 10m), new PartidaDto("1.1.02", 0m, 20m)]);
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor("Partidas[0]");
    }

    [Fact]
    public void RegistrarAsientoManualValidator_PartidaConMasDeDosDecimales_Falla()
    {
        var validator = new RegistrarAsientoManualValidator();
        var comando = new RegistrarAsientoManual(
            "Diario",
            DateOnly.FromDateTime(DateTime.Today),
            "Asiento manual",
            null,
            "admin",
            [new PartidaDto("1.1.01", 10.123m, 0m), new PartidaDto("1.1.02", 0m, 10.123m)]);
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor("Partidas[0].Debe");
    }

    [Fact]
    public void SolicitarReestructuraValidator_TipoInvalido_Falla()
    {
        var validator = new SolicitarReestructuraValidator();
        var comando = new SolicitarReestructura(
            Guid.NewGuid(),
            (TipoReestructura)999,
            0,
            0,
            null,
            "Motivo de prueba",
            "admin");
        var resultado = validator.TestValidate(comando);
        resultado.ShouldHaveValidationErrorFor(x => x.Tipo);
    }
}
