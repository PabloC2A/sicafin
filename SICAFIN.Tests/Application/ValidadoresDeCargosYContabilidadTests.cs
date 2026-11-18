using FluentValidation;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Validadores;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Validadores;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Validadores;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Validadores;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Reglas de entrada de los comandos de cargos, retención y contabilidad (fases 1 a 3). Los handlers se prueban sin
/// pipeline y el dominio repite casi todo con otro mensaje: sin estas pruebas quitar un rango o un tope de longitud
/// del validador no rompía nada, y hay reglas (p. ej. el largo del motivo) que solo viven aquí.
/// </summary>
public sealed class ValidadoresDeCargosYContabilidadTests
{
    private static readonly Guid Id = Guid.CreateVersion7();

    private static void Falla<T>(IValidator<T> validador, T comando, string fragmento)
    {
        var resultado = validador.Validate(comando);

        Assert.False(resultado.IsValid, $"el validador debía rechazar el comando por «{fragmento}»");
        Assert.Contains(resultado.Errors, e => e.ErrorMessage.Contains(fragmento, StringComparison.OrdinalIgnoreCase));
    }

    private static void Pasa<T>(IValidator<T> validador, T comando)
    {
        var resultado = validador.Validate(comando);

        Assert.True(resultado.IsValid, string.Join("; ", resultado.Errors.Select(e => e.ErrorMessage)));
    }

    // ---- Cargos del catálogo ------------------------------------------------------------------

    [Fact]
    public void CrearCargo_ConTodoEnRegla_Pasa()
    {
        Pasa(new CrearCargoValidator(), new CrearCargo(
            "Mantenimiento", 1.5m, "Ahorro", "Mensual", "admin", TipoCalculo: "Fijo",
            MesCobro: 1, DiaCobro: 15, Intervalo: 1, CuentaIngresoCodigo: "5.4.90.05.15"));
    }

    [Theory]
    [InlineData(0, 15, 1, "mes de cobro")]
    [InlineData(13, 15, 1, "mes de cobro")]
    [InlineData(1, 0, 1, "día de cobro")]
    [InlineData(1, 32, 1, "día de cobro")]
    [InlineData(1, 15, 0, "intervalo")]
    public void CrearCargo_ConElCalendarioFueraDeRango_Falla(int mes, int dia, int intervalo, string fragmento)
    {
        Falla(new CrearCargoValidator(),
            new CrearCargo("Mantenimiento", 1m, "Ahorro", "Mensual", "admin",
                MesCobro: mes, DiaCobro: dia, Intervalo: intervalo),
            fragmento);
    }

    [Fact]
    public void CrearCargo_ConTipoDeCalculoDesconocido_Falla()
    {
        Falla(new CrearCargoValidator(),
            new CrearCargo("Comisión", 1m, "Ahorro", "Retiro", "admin", TipoCalculo: "Raro"),
            "Tipo de cálculo no válido");
    }

    [Fact]
    public void CrearCargo_ConUnaCuentaDeIngresoMasLargaQueElCodigo_Falla()
    {
        Falla(new CrearCargoValidator(),
            new CrearCargo("Comisión", 1m, "Ahorro", "Retiro", "admin", CuentaIngresoCodigo: new string('1', 31)),
            "30 caracteres");
    }

    [Theory]
    [InlineData(0, 15, 1, "mes de cobro")]
    [InlineData(1, 32, 1, "día de cobro")]
    [InlineData(1, 15, 0, "intervalo")]
    public void ActualizarCargo_ConElCalendarioFueraDeRango_Falla(int mes, int dia, int intervalo, string fragmento)
    {
        Falla(new ActualizarCargoValidator(),
            new ActualizarCargo(Id, 2m, "admin", MesCobro: mes, DiaCobro: dia, Intervalo: intervalo),
            fragmento);
    }

    [Fact]
    public void ActualizarCargo_ConMontoNegativoODescripcionLarga_Falla()
    {
        var validador = new ActualizarCargoValidator();

        Falla(validador, new ActualizarCargo(Id, -1m, "admin"), "negativo");
        Falla(validador, new ActualizarCargo(Id, 1m, "admin", Descripcion: new string('x', 201)), "200 caracteres");
        Falla(validador, new ActualizarCargo(Id, 1m, "admin", CuentaIngresoCodigo: new string('1', 31)), "30 caracteres");
        Pasa(validador, new ActualizarCargo(Id, 1m, "admin", Descripcion: "Cuota", MesCobro: 12, DiaCobro: 31, Intervalo: 12));
    }

    // ---- Cargos de la cuenta --------------------------------------------------------------------

    [Fact]
    public void AsignarCargoACuentaAhorro_ExigeCuentaCargoYUsuario()
    {
        var validador = new AsignarCargoACuentaAhorroValidator();

        Pasa(validador, new AsignarCargoACuentaAhorro(Id, Id, "admin"));
        Falla(validador, new AsignarCargoACuentaAhorro(Guid.Empty, Id, "admin"), "cuenta es obligatoria");
        Falla(validador, new AsignarCargoACuentaAhorro(Id, Guid.Empty, "admin"), "cargo es obligatorio");
        Falla(validador, new AsignarCargoACuentaAhorro(Id, Id, ""), "usuario");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void AsignarCargoACuentaAhorro_ConUnValorNoPositivo_Falla(string valor)
    {
        Falla(new AsignarCargoACuentaAhorroValidator(),
            new AsignarCargoACuentaAhorro(Id, Id, "admin",
                Valor: decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture)),
            "valor del cargo");
    }

    [Theory]
    [InlineData(13, 15, 1, "mes de cobro")]
    [InlineData(1, 0, 1, "día de cobro")]
    [InlineData(1, 15, 0, "intervalo")]
    public void AsignarCargoACuentaAhorro_ConElCalendarioFueraDeRango_Falla(int mes, int dia, int intervalo, string fragmento)
    {
        Falla(new AsignarCargoACuentaAhorroValidator(),
            new AsignarCargoACuentaAhorro(Id, Id, "admin", MesCobro: mes, DiaCobro: dia, Intervalo: intervalo),
            fragmento);
    }

    [Fact]
    public void PagarCargoCuentaAhorro_ElMontoEsOpcionalPeroPositivo()
    {
        var validador = new PagarCargoCuentaAhorroValidator();

        Pasa(validador, new PagarCargoCuentaAhorro(Id, "admin"));
        Pasa(validador, new PagarCargoCuentaAhorro(Id, "admin", 0.01m));
        Falla(validador, new PagarCargoCuentaAhorro(Id, "admin", 0m), "mayor a cero");
        Falla(validador, new PagarCargoCuentaAhorro(Guid.Empty, "admin"), "cargo de la cuenta");
    }

    [Fact]
    public void ExonerarCargoCuentaAhorro_ExigeMotivoYLimitaSuLargo()
    {
        var validador = new ExonerarCargoCuentaAhorroValidator();

        Pasa(validador, new ExonerarCargoCuentaAhorro(Id, "Socio histórico", "admin"));
        Falla(validador, new ExonerarCargoCuentaAhorro(Id, "", "admin"), "exige motivo");
        Falla(validador, new ExonerarCargoCuentaAhorro(Id, new string('m', 501), "admin"), "500 caracteres");
    }

    [Fact]
    public void InactivarYCobrarVencidos_ExigenSuIdentificadorYElUsuario()
    {
        Falla(new InactivarCargoCuentaAhorroValidator(), new InactivarCargoCuentaAhorro(Guid.Empty, "admin"),
            "cargo de la cuenta");
        Falla(new InactivarCargoCuentaAhorroValidator(), new InactivarCargoCuentaAhorro(Id, ""), "usuario");
        Falla(new PagarCargosVencidosAhorroValidator(), new PagarCargosVencidosAhorro(""), "usuario");
        Pasa(new PagarCargosVencidosAhorroValidator(), new PagarCargosVencidosAhorro("admin"));
    }

    // ---- Cargos del producto y retención --------------------------------------------------------

    [Fact]
    public void AsociarYQuitarCargoDeProducto_ExigenProductoCargoYUsuario()
    {
        var asociar = new AsociarCargoAProductoAhorroValidator();
        var quitar = new QuitarCargoDeProductoAhorroValidator();

        Pasa(asociar, new AsociarCargoAProductoAhorro(Id, Id, "admin"));
        Falla(asociar, new AsociarCargoAProductoAhorro(Guid.Empty, Id, "admin"), "producto");
        Falla(asociar, new AsociarCargoAProductoAhorro(Id, Guid.Empty, "admin"), "cargo");
        Falla(asociar, new AsociarCargoAProductoAhorro(Id, Id, ""), "usuario");
        Falla(quitar, new QuitarCargoDeProductoAhorro(Guid.Empty, Id, "admin"), "producto");
        Falla(quitar, new QuitarCargoDeProductoAhorro(Id, Guid.Empty, "admin"), "cargo");
    }

    [Fact]
    public void ActualizarRetencion_ExigeLaCuentaOElProductoYElUsuario()
    {
        var cuenta = new ActualizarRetencionCuentaAhorroValidator();
        var producto = new ActualizarRetencionProductoAhorroValidator();

        Pasa(cuenta, new ActualizarRetencionCuentaAhorro(Id, false, "admin"));
        Falla(cuenta, new ActualizarRetencionCuentaAhorro(Guid.Empty, false, "admin"), "cuenta");
        Falla(cuenta, new ActualizarRetencionCuentaAhorro(Id, true, ""), "usuario");
        Pasa(producto, new ActualizarRetencionProductoAhorro(Id, true, null, "admin"));
        Falla(producto, new ActualizarRetencionProductoAhorro(Guid.Empty, true, null, "admin"), "producto");
        Falla(producto, new ActualizarRetencionProductoAhorro(Id, true, null, ""), "usuario");
    }

    // ---- Mapeos y cierres contables -----------------------------------------------------------------

    [Fact]
    public void CrearMapeoRolProducto_RechazaUnRolFueraDelEnumYUnaCuentaLarga()
    {
        var validador = new CrearMapeoRolProductoValidator();

        Pasa(validador, new CrearMapeoRolProducto(Id, RolContableAhorro.Control, "2.1.01.35.05", null, "admin"));
        Falla(validador, new CrearMapeoRolProducto(Id, (RolContableAhorro)99, "2.1.01.35.05", null, "admin"),
            "rol contable no es válido");
        Falla(validador, new CrearMapeoRolProducto(Id, RolContableAhorro.Control, new string('1', 16), null, "admin"),
            "15 caracteres");
        Falla(validador, new CrearMapeoRolProducto(Guid.Empty, RolContableAhorro.Control, "2.1.01.35.05", null, "admin"),
            "producto");
    }

    [Fact]
    public void ActualizarMapeoRolProducto_ExigeMapeoYCuenta()
    {
        var validador = new ActualizarMapeoRolProductoValidator();

        Pasa(validador, new ActualizarMapeoRolProducto(Id, "2.1.01.35.05", "admin"));
        Falla(validador, new ActualizarMapeoRolProducto(Guid.Empty, "2.1.01.35.05", "admin"), "mapeo");
        Falla(validador, new ActualizarMapeoRolProducto(Id, "", "admin"), "cuenta contable");
        Falla(validador, new ActualizarMapeoRolProducto(Id, new string('1', 16), "admin"), "15 caracteres");
    }

    [Fact]
    public void MapeosDeActividadFinanciera_ValidanActividadCuentaYUsuario()
    {
        var crear = new CrearMapeoActividadFinancieraValidator();
        var actualizar = new ActualizarMapeoActividadFinancieraValidator();
        var eliminar = new EliminarMapeoActividadFinancieraValidator();

        Pasa(crear, new CrearMapeoActividadFinanciera(ActividadFinanciera.EfectivoVentanilla, "1.1.01.05.05", "admin"));
        Falla(crear, new CrearMapeoActividadFinanciera((ActividadFinanciera)7, "1.1.01.05.05", "admin"),
            "actividad financiera no es válida");
        Falla(crear, new CrearMapeoActividadFinanciera(ActividadFinanciera.EfectivoVentanilla, "", "admin"),
            "cuenta contable");
        Falla(actualizar, new ActualizarMapeoActividadFinanciera(Guid.Empty, "1.1.01.05.05", "admin"), "mapeo");
        Falla(actualizar, new ActualizarMapeoActividadFinanciera(Id, new string('1', 16), "admin"), "15 caracteres");
        Falla(eliminar, new EliminarMapeoActividadFinanciera(Guid.Empty, "admin"), "mapeo");
        Falla(eliminar, new EliminarMapeoActividadFinanciera(Id, ""), "usuario");
    }

    [Fact]
    public void EliminarCierreContable_ExigeElCierreYElUsuario()
    {
        var validador = new EliminarCierreContableValidator();

        Pasa(validador, new EliminarCierreContable(Id, "admin"));
        Falla(validador, new EliminarCierreContable(Guid.Empty, "admin"), "cierre");
        Falla(validador, new EliminarCierreContable(Id, ""), "usuario");
    }

    [Fact]
    public void ActualizarCuentaContable_ExigeAlMenosUnDatoYRespetaLosLargos()
    {
        var validador = new ActualizarCuentaContableValidator();

        Pasa(validador, new ActualizarCuentaContable("2.1.01.35.05", "admin", PermiteAsientoManual: false));
        Pasa(validador, new ActualizarCuentaContable("2.1.01.35.05", "admin", Nombre: "Ahorros", Descripcion: ""));
        Falla(validador, new ActualizarCuentaContable("2.1.01.35.05", "admin"), "al menos un dato");
        Falla(validador, new ActualizarCuentaContable("", "admin", Nombre: "Ahorros"), "código");
        Falla(validador, new ActualizarCuentaContable("2.1.01.35.05", "", Nombre: "Ahorros"), "usuario");
        Falla(validador, new ActualizarCuentaContable("2.1.01.35.05", "admin", Nombre: ""), "no puede quedar vacío");
        Falla(validador, new ActualizarCuentaContable("2.1.01.35.05", "admin", Nombre: new string('N', 151)), "150");
        Falla(validador, new ActualizarCuentaContable("2.1.01.35.05", "admin", Descripcion: new string('D', 501)), "500");
    }

    [Fact]
    public void ReactivarCuentaContable_ExigeLaCuentaYElUsuario()
    {
        var validador = new ReactivarCuentaContableValidator();

        Pasa(validador, new ReactivarCuentaContable("2.1.01.35.05", "admin"));
        Falla(validador, new ReactivarCuentaContable("", "admin"), "código");
        Falla(validador, new ReactivarCuentaContable("2.1.01.35.05", ""), "usuario");
    }

    [Fact]
    public void NuevosValidadores_CapitalizacionProcesoMapeosYVinculoPersonal_ValidanObligatorios()
    {
        var cap = new CapitalizarInteresConRetencionValidator();
        Pasa(cap, new CapitalizarInteresConRetencion(Id, "admin"));
        Falla(cap, new CapitalizarInteresConRetencion(Guid.Empty, "admin"), "cuenta");
        Falla(cap, new CapitalizarInteresConRetencion(Id, ""), "usuario");

        var proc = new EjecutarProcesoProgramadoValidator();
        Pasa(proc, new EjecutarProcesoProgramado(Id, "admin"));
        Falla(proc, new EjecutarProcesoProgramado(Guid.Empty, "admin"), "proceso");
        Falla(proc, new EjecutarProcesoProgramado(Id, ""), "usuario");

        var map = new GuardarMapeosContablesProductoValidator();
        CuentaRolContable[] cuentas = [new("Control", "2.1.01.35.05")];
        Pasa(map, new GuardarMapeosContablesProducto(Id, "Ahorro", cuentas, "admin"));
        Falla(map, new GuardarMapeosContablesProducto(Guid.Empty, "Ahorro", cuentas, "admin"), "producto");
        Falla(map, new GuardarMapeosContablesProducto(Id, "Invalido", cuentas, "admin"), "tipo");
        Falla(map, new GuardarMapeosContablesProducto(Id, "Ahorro", [], "admin"), "al menos una cuenta");
        Falla(map, new GuardarMapeosContablesProducto(Id, "Ahorro", [new("", "2.1.01")], "admin"), "rol");
        Falla(map, new GuardarMapeosContablesProducto(Id, "Ahorro", [new("Control", "")], "admin"), "código");

        var vinc = new SICAFIN.Application.Personal.Validadores.VincularUsuarioPersonalValidator();
        Pasa(vinc, new SICAFIN.Application.Personal.Comandos.VincularUsuarioPersonal(Id, Id, "admin"));
        Falla(vinc, new SICAFIN.Application.Personal.Comandos.VincularUsuarioPersonal(Guid.Empty, Id, "admin"), "empleado");
        Falla(vinc, new SICAFIN.Application.Personal.Comandos.VincularUsuarioPersonal(Id, Guid.Empty, "admin"), "vincular");
        Falla(vinc, new SICAFIN.Application.Personal.Comandos.VincularUsuarioPersonal(Id, Id, ""), "usuario");
    }
}
