using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Fase 4: bordes que bajaban cobertura (Periodo 58%, Cliente 64%, Caja, RangoMora, Interés).
/// </summary>
public sealed class Fase4BordesTests
{
    private static readonly Guid SucursalId = Guid.CreateVersion7();
    private static int _sec;
    private static string NuevoNumero() =>
        GeneradorNumeroCliente.Generar("01", Interlocked.Increment(ref _sec) + 700000);

    private static Cliente NuevoCliente(string cedula = "1101010104") =>
        Cliente.Crear(NuevoNumero(), cedula, TipoDocumento.Cedula, "Juan", "Perez",
            SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA");

    // --- PeriodoContable: Reabrir + Contiene + validaciones ---

    [Fact]
    public void Periodo_Crear_AnioMesInvalido_Lanza()
    {
        Assert.Contains("El año del período no es válido", Assert.Throws<DomainException>(() => PeriodoContable.Crear(1999, 5)).Message);
        Assert.Contains("El mes del período no es válido", Assert.Throws<DomainException>(() => PeriodoContable.Crear(2026, 0)).Message);
        Assert.Contains("El mes del período no es válido", Assert.Throws<DomainException>(() => PeriodoContable.Crear(2026, 13)).Message);
    }

    [Fact]
    public void Periodo_Contiene_FiltraPorAnioMes()
    {
        var p = PeriodoContable.Crear(2026, 2);
        Assert.True(p.Contiene(new DateOnly(2026, 2, 1)));
        Assert.True(p.Contiene(new DateOnly(2026, 2, 28)));
        Assert.False(p.Contiene(new DateOnly(2026, 3, 1)));
        Assert.False(p.Contiene(new DateOnly(2025, 2, 1)));
    }

    [Fact]
    public void Periodo_Cerrar_SinUsuario_Lanza()
    {
        var p = PeriodoContable.Crear(2026, 2);
        Assert.Contains("El usuario que cierra es obligatorio", Assert.Throws<DomainException>(() => p.Cerrar("  ")).Message);
    }

    [Fact]
    public void Periodo_Reabrir_OkLimpiaCierre()
    {
        var p = PeriodoContable.Crear(2026, 2);
        p.Cerrar("CONTADOR1");
        Assert.False(p.Abierto);

        p.Reabrir("CONTADOR1");

        Assert.True(p.Abierto);
        Assert.Null(p.FechaCierre);
        Assert.Null(p.CerradoPor);
    }

    [Fact]
    public void Periodo_Reabrir_AbiertoOSinUsuario_Lanza()
    {
        var abierto = PeriodoContable.Crear(2026, 2);
        Assert.Contains("ya está abierto", Assert.Throws<DomainException>(() => abierto.Reabrir("CONTADOR1")).Message);

        var cerrado = PeriodoContable.Crear(2026, 2);
        cerrado.Cerrar("CONTADOR1");
        Assert.Contains("El usuario que reabre es obligatorio", Assert.Throws<DomainException>(() => cerrado.Reabrir("  ")).Message);
    }

    // --- CalculadoraInteres: negativos + cero ---

    [Fact]
    public void Interes_SaldoNegativo_Lanza()
    {
        Assert.Contains("El saldo no puede ser negativo", Assert.Throws<DomainException>(() => CalculadoraInteres.InteresPeriodo(-1m, 2.5m, 30)).Message);
    }

    [Fact]
    public void Interes_TasaNegativa_Lanza()
    {
        Assert.Contains("La tasa no puede ser negativa", Assert.Throws<DomainException>(() => CalculadoraInteres.InteresPeriodo(1000m, -1m, 30)).Message);
    }

    [Fact]
    public void Interes_DiasNegativos_Lanza()
    {
        Assert.Contains("Los días no pueden ser negativos", Assert.Throws<DomainException>(() => CalculadoraInteres.InteresPeriodo(1000m, 2.5m, -1)).Message);
    }

    [Fact]
    public void Interes_CeroDias_OSaldoCero_RetornaCero()
    {
        Assert.Equal(0m, CalculadoraInteres.InteresPeriodo(1000m, 2.5m, 0));
        Assert.Equal(0m, CalculadoraInteres.InteresPeriodo(0m, 2.5m, 30));
    }

    // --- Caja: Desactivar / Reactivar / validaciones ---

    [Fact]
    public void Caja_Crear_NombreOSucursalVacia_Lanza()
    {
        Assert.Contains("El nombre de la caja es obligatorio", Assert.Throws<DomainException>(() => Caja.Crear("  ", SucursalId)).Message);
        Assert.Contains("La sucursal es obligatoria", Assert.Throws<DomainException>(() => Caja.Crear("Ventanilla", Guid.Empty)).Message);
    }

    [Fact]
    public void Caja_DesactivarYReactivar_Eventos()
    {
        var caja = Caja.Crear("Ventanilla 1", SucursalId);
        caja.Desactivar("Mantenimiento");
        Assert.False(caja.Activa);

        caja.Desactivar(); // idempotente, no duplica evento
        caja.Reactivar();
        Assert.True(caja.Activa);
    }

    // --- RangoMora: ActualizarProvision ---

    [Fact]
    public void Rango_ActualizarProvision_Ok()
    {
        var r = RangoMora.Crear("A1", "Normal", 0, 0, 1m, Guid.CreateVersion7());
        r.ActualizarProvision(2.5m);
        Assert.Equal(2.5m, r.ProvisionPorcentaje);
    }

    [Fact]
    public void Rango_ActualizarProvision_FueraDeRangoOTresDecimales_Lanza()
    {
        var r = RangoMora.Crear("A1", "Normal", 0, 0, 1m, Guid.CreateVersion7());
        Assert.Contains("La provisión debe estar entre", Assert.Throws<DomainException>(() => r.ActualizarProvision(-1m)).Message);
        Assert.Contains("La provisión debe estar entre", Assert.Throws<DomainException>(() => r.ActualizarProvision(101m)).Message);
        Assert.Contains("La provisión admite máximo", Assert.Throws<DomainException>(() => r.ActualizarProvision(1.111m)).Message);
    }

    [Fact]
    public void Rango_Crear_CodigoVacioOProvisionInvalida_Lanza()
    {
        Assert.Contains("El código del rango es obligatorio", Assert.Throws<DomainException>(() => RangoMora.Crear("", "X", 0, 5, 1m, Guid.CreateVersion7())).Message);
        Assert.Contains("La provisión debe estar entre", Assert.Throws<DomainException>(() => RangoMora.Crear("A1", "X", 0, 5, 150m, Guid.CreateVersion7())).Message);
        Assert.Contains("El rango debe pertenecer a una canasta", Assert.Throws<DomainException>(() => RangoMora.Crear("A1", "X", 0, 5, 1m, Guid.Empty)).Message);
    }

    // --- Cliente: Retirar + ediciones relacionadas ---

    [Fact]
    public void Cliente_Retirar_DesdeActivo_Ok()
    {
        var c = NuevoCliente();
        c.Aprobar("USER_PRUEBA");
        c.Retirar("USER_PRUEBA", "A solicitud");

        Assert.Equal(EstadoCliente.Retirado, c.Estado);
        Assert.True(c.EstaRetirado);
    }

    [Fact]
    public void Cliente_Retirar_DesdePendiente_Lanza()
    {
        var c = NuevoCliente();
        Assert.Contains("Solo se pueden retirar clientes activos o suspendidos", Assert.Throws<DomainException>(() => c.Retirar("USER_PRUEBA")).Message);
    }

    [Fact]
    public void Cliente_Retirar_SinUsuario_Lanza()
    {
        var c = NuevoCliente();
        c.Aprobar("USER_PRUEBA");
        Assert.Contains("El ID del usuario es obligatorio", Assert.Throws<DomainException>(() => c.Retirar("  ")).Message);
    }

    [Fact]
    public void Cliente_ActualizarFamiliar_YEliminar_Ok()
    {
        var c = NuevoCliente();
        var f = c.AgregarFamiliar("Maria", Parentesco.ReferenciaPersonal, apellidos: "Lopez");

        c.ActualizarFamiliar(f.Id, "Maria Elena", Parentesco.Hermano, "Lopez", "0999999999",
            null, null, false, "Comerciante");

        Assert.Equal("Maria Elena", f.Nombres);
        Assert.Equal(Parentesco.Hermano, f.Parentesco);

        c.EliminarFamiliar(f.Id);
        Assert.Empty(c.Familiares);
    }

    [Fact]
    public void Cliente_EliminarFamiliar_Inexistente_Lanza()
    {
        var c = NuevoCliente();
        Assert.Contains("El familiar/referencia no pertenece a este cliente", Assert.Throws<DomainException>(() => c.EliminarFamiliar(Guid.CreateVersion7())).Message);
    }

    [Fact]
    public void Cliente_DesactivarYReactivar_Identificador_Ok()
    {
        var c = NuevoCliente();
        var extra = c.AgregarIdentificador(TipoDocumento.Pasaporte, "ABC123456");

        c.DesactivarIdentificador(extra.Id);
        Assert.False(extra.EstaActivo);

        c.ReactivarIdentificador(extra.Id);
        Assert.True(extra.EstaActivo);
    }

    [Fact]
    public void Cliente_ActualizarIdentificador_Ok()
    {
        var c = NuevoCliente();
        var extra = c.AgregarIdentificador(TipoDocumento.Pasaporte, "ABC123456");

        c.ActualizarIdentificador(extra.Id, TipoDocumento.Pasaporte, "XYZ987654", "Actualizado", null, null);

        Assert.Equal("XYZ987654", extra.Numero);
    }

    [Fact]
    public void Cliente_ActualizarDireccion_YDesactivar_Ok()
    {
        var c = NuevoCliente();
        var d = c.AgregarDireccion(TipoDireccion.Domicilio, "Quito", "Pichincha", calle: "Av. 1");

        c.ActualizarDireccion(d.Id, TipoDireccion.Domicilio, "Cuenca", "Azuay", "Calle 2", null, null, null, null);
        Assert.Equal("Cuenca", d.Ciudad);

        c.DesactivarDireccion(d.Id);
        Assert.False(d.EsActiva);
    }

    [Fact]
    public void Cliente_ObtenerUltimoCambio_YTiempoEnEstado_Ok()
    {
        var c = NuevoCliente();
        Assert.NotNull(c.ObtenerUltimoCambioEstado());

        c.Aprobar("USER_PRUEBA");
        var ultimo = c.ObtenerUltimoCambioEstado();
        Assert.NotNull(ultimo);
        Assert.Equal(EstadoCliente.Activo, ultimo!.EstadoNuevo);
        Assert.True(c.ObtenerTiempoEnEstadoActual() >= TimeSpan.Zero);
    }

    [Fact]
    public void Familiar_Edad_SinNacimiento_Null_YConNacimiento_RangoValido()
    {
        var c = NuevoCliente();
        var sinFecha = c.AgregarFamiliar("Ana", Parentesco.Hijo);
        Assert.Null(sinFecha.Edad);

        var hace20 = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-20));
        var conFecha = c.AgregarFamiliar("Luis", Parentesco.Hijo, fechaNacimiento: hace20);
        Assert.NotNull(conFecha.Edad);
        Assert.InRange(conFecha.Edad!.Value, 19, 21);
    }
}
