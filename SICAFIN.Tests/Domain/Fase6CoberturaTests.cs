using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Fase 6: bordes para llevar Domain a 80%+ (ProcesoProgramado, CuentaContable,
/// Credito, CuentaAhorro, Productos, DireccionCliente, Cliente).
/// </summary>
public sealed class Fase6CoberturaTests
{
    private static readonly Guid SucursalId = Guid.CreateVersion7();
    private static int _sec;
    private static string NuevoNumero() =>
        GeneradorNumeroCliente.Generar("01", Interlocked.Increment(ref _sec) + 800000);

    private static Cliente NuevoCliente(string cedula = "1101010104") =>
        Cliente.Crear(NuevoNumero(), cedula, TipoDocumento.Cedula, "Juan", "Perez",
            SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA");

    private static Cliente ClienteActivo()
    {
        var c = NuevoCliente();
        c.Aprobar("USER_PRUEBA");
        return c;
    }

    private static Credito CreditoSolicitado(decimal monto = 1200m) =>
        Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, false,
            monto, 12, new DateOnly(2026, 1, 5));

    private static Credito CreditoActivo(bool conGarante = false)
    {
        var c = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, conGarante,
            1200m, 12, new DateOnly(2026, 1, 5));
        if (conGarante)
            c.AgregarGarante(Guid.CreateVersion7(), "Juan Pérez", "1710034065", 1200m);
        c.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        c.Desembolsar("CAJERO1", new DateOnly(2026, 1, 6));
        return c;
    }

    private static CuentaAhorro AbrirAhorro(decimal tasa = 2.5m, int? plazo = null) =>
        CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), tasa, new DateOnly(2026, 1, 1), plazo);

    // --- ProcesoProgramado ---

    [Fact]
    public void Proceso_Crear_SinNombre_Lanza()
    {
        Assert.Throws<DomainException>(() => ProcesoProgramado.Crear("  ", "0 22 * * *"));
    }

    [Fact]
    public void Proceso_ActualizarCron_OkYProxima()
    {
        var p = ProcesoProgramado.Crear("MORA", "0 22 * * *");
        var proxima = new DateTime(2026, 2, 2, 22, 0, 0, DateTimeKind.Utc);
        p.ActualizarCron("30 23 * * *", proxima);
        Assert.Equal("30 23 * * *", p.ExpresionCron);
        Assert.Equal(proxima, p.ProximaEjecucion);
    }

    [Fact]
    public void Proceso_ActualizarCron_Invalido_Lanza()
    {
        var p = ProcesoProgramado.Crear("MORA", "0 22 * * *");
        Assert.Throws<DomainException>(() => p.ActualizarCron("no-cron"));
    }

    [Fact]
    public void Proceso_DesactivarYActivar_CambianFlag()
    {
        var p = ProcesoProgramado.Crear("MORA", "0 22 * * *");
        p.Desactivar();
        Assert.False(p.Activo);
        p.Activar();
        Assert.True(p.Activo);
    }

    [Fact]
    public void Proceso_QuitarParametro_OkYValorNull()
    {
        var p = ProcesoProgramado.Crear("MORA", "0 22 * * *");
        p.DefinirParametro("tol", "2", null);
        p.QuitarParametro("TOL");
        Assert.Empty(p.Parametros);
        Assert.Null(p.ValorParametro("tol"));
        Assert.Null(p.ValorParametro("inexistente"));
    }

    [Fact]
    public void Proceso_DefinirParametro_SinNombre_Lanza()
    {
        var p = ProcesoProgramado.Crear("MORA", "0 22 * * *");
        Assert.Throws<DomainException>(() => p.DefinirParametro("  ", "1", null));
    }

    [Fact]
    public void Ejecucion_Iniciar_SinProceso_Lanza()
    {
        Assert.Throws<DomainException>(() => EjecucionProceso.Iniciar(Guid.Empty));
    }

    [Fact]
    public void Ejecucion_FinalizarOk_ConNota()
    {
        var e = EjecucionProceso.Iniciar(Guid.CreateVersion7());
        e.Finalizar(true, "nota");
        Assert.Equal(EstadoEjecucion.Ok, e.Estado);
        Assert.Equal("nota", e.Error);
    }

    // --- CuentaContable ---

    [Fact]
    public void Cuenta_Crear_SinNombre_Lanza()
    {
        Assert.Throws<DomainException>(() => CuentaContable.Crear("1.1.01", "  ", true));
    }

    [Fact]
    public void Cuenta_CodigoPadre_RaizYSubnivel()
    {
        Assert.Equal(string.Empty, CuentaContable.Crear("1", "Grupo", false).CodigoPadre());
        Assert.Equal("2.1.01", CuentaContable.Crear("2.1.01.35", "Cuenta", true).CodigoPadre());
    }

    [Fact]
    public void Cuenta_ActualizarNombre_Vacio_Lanza()
    {
        var c = CuentaContable.Crear("1.1.01", "Caja", true);
        Assert.Throws<DomainException>(() => c.ActualizarNombre("  "));
    }

    [Fact]
    public void Cuenta_ActualizarNombre_NullConservaDescripcion()
    {
        var c = CuentaContable.Crear("1.1.01", "Caja", true, "Desc");
        c.ActualizarNombre("Efectivo", null);
        Assert.Equal("Efectivo", c.Nombre);
        Assert.Equal("Desc", c.Descripcion);
    }

    [Fact]
    public void Cuenta_Desactivar_OkYConMovimientos_Lanza()
    {
        var c = CuentaContable.Crear("1.1.01", "Caja", true);
        c.Desactivar();
        Assert.False(c.Activa);
        var d = CuentaContable.Crear("1.1.02", "Banco", true);
        Assert.Throws<DomainException>(() => d.Desactivar(tieneMovimientos: true));
    }

    // --- Credito: Solicitar validaciones ---

    [Fact]
    public void Credito_Solicitar_NumeroMalo_Lanza()
    {
        Assert.Throws<DomainException>(() => Credito.Solicitar("MALO", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, false,
            1200m, 12, new DateOnly(2026, 1, 5)));
    }

    [Fact]
    public void Credito_Solicitar_IdsVacios_Lanza()
    {
        Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001", Guid.Empty,
            Guid.CreateVersion7(), Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, false,
            1200m, 12, new DateOnly(2026, 1, 5)));
        Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(),
            Guid.Empty, Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, false,
            1200m, 12, new DateOnly(2026, 1, 5)));
        Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.Empty, null, 18m, 6m, 100m, 5000m, 24, false,
            1200m, 12, new DateOnly(2026, 1, 5)));
    }

    [Fact]
    public void Credito_Solicitar_MontoTresDecimalesYPlazoCero_Lanza()
    {
        Assert.Throws<DomainException>(() => CreditoSolicitado(monto: 100.001m));
        Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, false,
            1200m, 0, new DateOnly(2026, 1, 5)));
    }

    // --- Credito: Rechazar / Garantia / Garante ---

    [Fact]
    public void Credito_Rechazar_OkConMotivo()
    {
        var c = CreditoSolicitado();
        c.Rechazar("Sin capacidad", "GERENTE1");
        Assert.Equal(EstadoCredito.Rechazado, c.Estado);
        Assert.Equal("Sin capacidad", c.MotivoRechazo);
    }

    [Fact]
    public void Credito_Rechazar_SinMotivoYEnAprobado_Lanza()
    {
        var c = CreditoSolicitado();
        Assert.Throws<DomainException>(() => c.Rechazar("  ", "GERENTE1"));
        var a = CreditoActivo();
        Assert.Throws<DomainException>(() => a.Rechazar("Tarde", "GERENTE1"));
    }

    [Fact]
    public void Credito_AgregarGarantia_OkYEnAprobado_Lanza()
    {
        var c = CreditoSolicitado();
        c.AgregarGarantia("Moto", 2000m);
        Assert.Single(c.Garantias);
        var a = CreditoActivo();
        Assert.Throws<DomainException>(() => a.AgregarGarantia("Moto", 2000m));
    }

    [Fact]
    public void Credito_AgregarGarante_DuplicadoYEnAprobado_Lanza()
    {
        var c = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, false,
            1200m, 12, new DateOnly(2026, 1, 5));
        var gid = Guid.CreateVersion7();
        c.AgregarGarante(gid, "Juan", "1710034065", 500m);
        Assert.Throws<DomainException>(() => c.AgregarGarante(gid, "Juan", "1710034065", 500m));
        var a = CreditoActivo();
        Assert.Throws<DomainException>(() => a.AgregarGarante(Guid.CreateVersion7(), "X", "1710034065", 100m));
    }

    [Fact]
    public void Credito_AprobarConDiaHabil_SinUsuario_Lanza()
    {
        var c = CreditoSolicitado();
        Assert.Throws<DomainException>(() =>
            c.AprobarConDiaHabil("  ", new DateOnly(2026, 1, 6), null));
    }

    // --- Credito: cargos / oficial / garante ---

    [Fact]
    public void Credito_AplicarCargo_CuotaInexistente_Lanza()
    {
        var c = CreditoActivo();
        Assert.Throws<DomainException>(() => c.AplicarCargo(Guid.CreateVersion7(), "X",
            TipoCargoCredito.SeguroDesgravamen, MomentoCargoCredito.Cuota, 5m, cuotaNumero: 99));
    }

    [Fact]
    public void Credito_ExonerarYAnularCargo_Ok()
    {
        var c = CreditoActivo();
        c.AplicarCargo(Guid.CreateVersion7(), "Seguro", TipoCargoCredito.SeguroDesgravamen,
            MomentoCargoCredito.Cuota, 10m, cuotaNumero: 1);
        c.ExonerarCargo(0, "Condonación", "cajero");
        Assert.Equal(EstadoCargoCredito.Exonerado, c.Cargos[0].Estado);
        c.AplicarCargo(Guid.CreateVersion7(), "Otro", TipoCargoCredito.GastoCobranza,
            MomentoCargoCredito.Cuota, 5m, cuotaNumero: 2);
        c.AnularCargo(1, "Duplicado");
        Assert.Equal(EstadoCargoCredito.Anulado, c.Cargos[1].Estado);
    }

    [Fact]
    public void Credito_ExonerarAnular_IndiceMalo_Lanza()
    {
        var c = CreditoActivo();
        Assert.Throws<DomainException>(() => c.ExonerarCargo(5, "X", "cajero"));
        Assert.Throws<DomainException>(() => c.AnularCargo(-1, "X"));
    }

    [Fact]
    public void Credito_CambiarOficial_OkYSinUsuario_Lanza()
    {
        var c = CreditoActivo();
        var nuevo = Guid.CreateVersion7();
        c.CambiarOficial(nuevo, "GERENTE1");
        Assert.Equal(nuevo, c.OficialId);
        Assert.Throws<DomainException>(() => c.CambiarOficial(nuevo, "  "));
        var s = CreditoSolicitado();
        Assert.Throws<DomainException>(() => s.CambiarOficial(nuevo, "GERENTE1"));
    }

    [Fact]
    public void Credito_EjecutarGarante_Errores_Lanza()
    {
        var s = CreditoSolicitado();
        Assert.Throws<DomainException>(() => s.EjecutarGarante(0, 100m, "CAJERO1", new DateOnly(2026, 2, 1)));
        var c = CreditoActivo(conGarante: true);
        Assert.Throws<DomainException>(() => c.EjecutarGarante(9, 100m, "CAJERO1", new DateOnly(2026, 2, 1)));
        Assert.Throws<DomainException>(() => c.EjecutarGarante(0, 100m, "  ", new DateOnly(2026, 2, 1)));
        Assert.Throws<DomainException>(() => c.EjecutarGarante(0, 0m, "CAJERO1", new DateOnly(2026, 2, 1)));
        Assert.Throws<DomainException>(() => c.EjecutarGarante(0, 10.001m, "CAJERO1", new DateOnly(2026, 2, 1)));
    }

    [Fact]
    public void Credito_ReversarSinPagos_Lanza()
    {
        var c = CreditoActivo();
        Assert.Throws<DomainException>(() =>
            c.ReversarUltimoPago("Nada", "GERENTE1", new DateOnly(2026, 2, 6)));
    }

    // --- CuentaAhorro ---

    [Fact]
    public void Ahorro_Abrir_Validaciones_Lanza()
    {
        Assert.Throws<DomainException>(() => CuentaAhorro.Abrir("MALO", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 2.5m, new DateOnly(2026, 1, 1)));
        Assert.Throws<DomainException>(() => CuentaAhorro.Abrir("AHO-01-000001", Guid.Empty,
            Guid.CreateVersion7(), Guid.CreateVersion7(), 2.5m, new DateOnly(2026, 1, 1)));
        Assert.Throws<DomainException>(() => CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(),
            Guid.Empty, Guid.CreateVersion7(), 2.5m, new DateOnly(2026, 1, 1)));
        Assert.Throws<DomainException>(() => CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.Empty, 2.5m, new DateOnly(2026, 1, 1)));
        Assert.Throws<DomainException>(() => AbrirAhorro(tasa: 101m));
        Assert.Throws<DomainException>(() => AbrirAhorro(plazo: 0));
    }

    [Fact]
    public void Ahorro_DPF_VencimientoYVencida()
    {
        var dpf = AbrirAhorro(plazo: 90);
        Assert.True(dpf.EsPlazoFijo);
        Assert.Equal(new DateOnly(2026, 1, 1).AddDays(90), dpf.FechaVencimiento);
        Assert.False(dpf.EstaVencida(new DateOnly(2026, 1, 15)));
        Assert.True(dpf.EstaVencida(new DateOnly(2026, 5, 1)));
        Assert.False(AbrirAhorro().EstaVencida(new DateOnly(2030, 1, 1)));
    }

    [Fact]
    public void Ahorro_RetirarDPF_Anticipado_Lanza_YVencido_Ok()
    {
        var dpf = AbrirAhorro(plazo: 90);
        dpf.Depositar(500m, "CAJERO1");
        Assert.Throws<DomainException>(() => dpf.Retirar(100m, "CAJERO1",
            fechaHoy: new DateOnly(2026, 1, 15)));
        dpf.Retirar(100m, "CAJERO1", fechaHoy: new DateOnly(2026, 5, 1));
        Assert.Equal(400m, dpf.Saldo);
    }

    [Fact]
    public void Ahorro_AplicarInteres_OkYCasosBorde()
    {
        var c = AbrirAhorro();
        c.Depositar(1000m, "CAJERO1");
        c.AplicarInteres(2.05m, new DateOnly(2026, 2, 1), "SISTEMA");
        Assert.Equal(1002.05m, c.Saldo);
        Assert.Throws<DomainException>(() => c.AplicarInteres(0m, new DateOnly(2026, 3, 1), "SISTEMA"));
        Assert.Throws<DomainException>(() => c.AplicarInteres(1.111m, new DateOnly(2026, 3, 1), "SISTEMA"));
    }

    [Fact]
    public void Ahorro_OperarEnCerrada_Lanza()
    {
        var c = AbrirAhorro();
        c.Cerrar("CAJERO1");
        Assert.Equal(EstadoCuentaAhorro.Cerrada, c.Estado);
        Assert.Throws<DomainException>(() => c.Depositar(10m, "CAJERO1"));
        Assert.Throws<DomainException>(() => c.AplicarInteres(1m, new DateOnly(2026, 2, 1), "SISTEMA"));
        Assert.Throws<DomainException>(() => c.AplicarCargo(1m, "CAJERO1"));
        Assert.Throws<DomainException>(() => c.Cerrar("CAJERO1"));
    }

    [Fact]
    public void Ahorro_Cargo_YRetencion_TresDecimales_Lanza()
    {
        var c = AbrirAhorro();
        c.Depositar(100m, "CAJERO1");
        Assert.Throws<DomainException>(() => c.AplicarCargo(1.111m, "CAJERO1"));
        Assert.Throws<DomainException>(() => c.AplicarRetencion(1.111m, "CAJERO1"));
        Assert.Throws<DomainException>(() => c.AplicarRetencion(500m, "CAJERO1"));
    }

    [Fact]
    public void Ahorro_Cerrar_SinUsuario_Lanza()
    {
        var c = AbrirAhorro();
        Assert.Throws<DomainException>(() => c.Cerrar("  "));
    }

    // --- Productos ---

    [Fact]
    public void ProductoCredito_DesactivarYReactivar_Ok()
    {
        var p = ProductoCredito.Crear("Ord", 18m, 100m, 5000m, 24);
        p.Desactivar("Fin de vigencia");
        Assert.False(p.Activo);
        p.Desactivar(); // idempotente
        p.Reactivar();
        Assert.True(p.Activo);
    }

    [Fact]
    public void ProductoCredito_Crear_Validaciones_Lanza()
    {
        Assert.Throws<DomainException>(() => ProductoCredito.Crear("  ", 18m, 100m, 5000m, 24));
        Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 101m, 100m, 5000m, 24));
        Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18.111m, 100m, 5000m, 24));
        Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 100m, 5000m, 24, baseMoraAnualDias: 300));
        Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 0m, 5000m, 24));
        Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 100.001m, 5000m, 24));
        Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 100m, 5000m, 0));
        Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 100m, 5000m, 24, coberturaMinimaPorcentaje: 600m));
        Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 100m, 5000m, 24, coberturaMinimaPorcentaje: 1.111m));
    }

    [Fact]
    public void ProductoCredito_Actualizar_TasaMala_Lanza()
    {
        var p = ProductoCredito.Crear("Ord", 18m, 100m, 5000m, 24);
        Assert.Throws<DomainException>(() => p.Actualizar(-1m, 100m, 5000m, 24));
        Assert.Throws<DomainException>(() => p.Actualizar(18m, 100m, 5000m, 24, baseMoraAnualDias: 300));
    }

    [Fact]
    public void ProductoAhorro_ActualizarDesactivarReactivar_Ok()
    {
        var p = ProductoAhorro.Crear("Vista", TipoProductoAhorro.Vista, 2.5m);
        p.ActualizarTasa(3m);
        Assert.Equal(3m, p.TasaInteresAnual);
        Assert.Throws<DomainException>(() => p.ActualizarTasa(101m));
        p.Desactivar("Fin");
        Assert.False(p.Activo);
        p.Desactivar();
        p.Reactivar();
        Assert.True(p.Activo);
        Assert.Throws<DomainException>(() => ProductoAhorro.Crear("  ", TipoProductoAhorro.Vista, 2m));
        Assert.Throws<DomainException>(() => ProductoAhorro.Crear("X", TipoProductoAhorro.Vista, 2m, saldoMinimoApertura: -1m));
    }

    [Fact]
    public void ProductoAporte_ActualizarDesactivarReactivar_Ok()
    {
        var p = ProductoAporte.Crear("Aporte", 10m);
        p.ActualizarValor(12m);
        Assert.Equal(12m, p.ValorNominal);
        p.Desactivar("Fin");
        Assert.False(p.Activo);
        p.Desactivar();
        p.Reactivar();
        Assert.True(p.Activo);
    }

    // --- DireccionCliente ---

    [Fact]
    public void Direccion_Crear_Validaciones_Lanza()
    {
        Assert.Throws<DomainException>(() => new DireccionCliente(Guid.Empty, TipoDireccion.Domicilio, "Quito", "Pichincha"));
        Assert.Throws<DomainException>(() => new DireccionCliente(Guid.CreateVersion7(), TipoDireccion.Domicilio, "  ", "Pichincha"));
        Assert.Throws<DomainException>(() => new DireccionCliente(Guid.CreateVersion7(), TipoDireccion.Domicilio, "Quito", "  "));
    }

    [Fact]
    public void Direccion_ReactivarYToString_Ok()
    {
        var c = NuevoCliente();
        var d = c.AgregarDireccion(TipoDireccion.Domicilio, "Quito", "Pichincha", calle: "Av. 1");
        c.DesactivarDireccion(d.Id);
        Assert.False(d.EsActiva);
        d.Reactivar();
        Assert.True(d.EsActiva);
        Assert.Contains("Quito", d.ToString());
        var simple = new DireccionCliente(Guid.CreateVersion7(), TipoDireccion.Negocio, "Cuenca", "Azuay");
        Assert.Equal("Cuenca, Azuay", simple.ToString());
    }

    [Fact]
    public void Direccion_Actualizar_CiudadVacia_Lanza()
    {
        var c = NuevoCliente();
        var d = c.AgregarDireccion(TipoDireccion.Domicilio, "Quito", "Pichincha", calle: "Av. 1");
        Assert.Throws<DomainException>(() =>
            c.ActualizarDireccion(d.Id, TipoDireccion.Domicilio, "  ", "Pichincha", null, null, null, null, null));
    }

    // --- Cliente: Actualizar / transiciones / documentos ---

    [Fact]
    public void Cliente_Actualizar_EnCerrado_Lanza()
    {
        var c = ClienteActivo();
        c.Cerrar("USER_PRUEBA");
        Assert.Throws<DomainException>(() => c.Actualizar("Ana", "Torres"));
    }

    [Fact]
    public void Cliente_Actualizar_ConDireccion_CreaYDomicilia()
    {
        var c = NuevoCliente();
        c.Actualizar("Ana", "Torres", direccion: new Direccion("Av. 1", "123", "Quito", "Pichincha"));
        Assert.Equal("Ana", c.Nombres);
        Assert.NotNull(c.Direccion);
        c.Actualizar("Ana", "Torres", direccion: new Direccion("Av. 2", "456", "Cuenca", "Azuay"));
        Assert.Equal("Cuenca", c.Direccion!.Ciudad);
        c.Actualizar("Ana", "Torres");
        Assert.Null(c.Direccion);
    }

    [Fact]
    public void Cliente_Aprobar_DosVecesYSinUsuario_Lanza()
    {
        var c = NuevoCliente();
        Assert.Throws<DomainException>(() => c.Aprobar("  "));
        c.Aprobar("USER_PRUEBA");
        Assert.Throws<DomainException>(() => c.Aprobar("USER_PRUEBA"));
    }

    [Fact]
    public void Cliente_Rechazar_SinUsuarioYSinMotivo_Lanza()
    {
        var c = NuevoCliente();
        Assert.Throws<DomainException>(() => c.Rechazar("  ", "Motivo"));
        Assert.Throws<DomainException>(() => c.Rechazar("USER_PRUEBA", "  "));
        var a = ClienteActivo();
        Assert.Throws<DomainException>(() => a.Rechazar("USER_PRUEBA", "Tarde"));
    }

    [Fact]
    public void Cliente_Cerrar_Suspender_Reactivar_Errores_Lanza()
    {
        var p = NuevoCliente();
        Assert.Throws<DomainException>(() => p.Cerrar("  "));
        Assert.Throws<DomainException>(() => p.Suspender("USER_PRUEBA"));
        Assert.Throws<DomainException>(() => ClienteActivo().Suspender("  "));
        var a = ClienteActivo();
        Assert.Throws<DomainException>(() => a.Reactivar("USER_PRUEBA"));
    }

    [Fact]
    public void Cliente_Crear_DocumentosInvalidos_Lanza()
    {
        Assert.Throws<DomainException>(() => Cliente.Crear(NuevoNumero(), "  ",
            TipoDocumento.Cedula, "Juan", "Perez", SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA"));
        Assert.Throws<DomainException>(() => Cliente.Crear(NuevoNumero(), "1234567890123",
            TipoDocumento.Ruc, "Juan", "Perez", SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA"));
        Assert.Throws<DomainException>(() => Cliente.Crear(NuevoNumero(), "AB",
            TipoDocumento.Pasaporte, "Juan", "Perez", SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA"));
        Assert.Throws<DomainException>(() => Cliente.Crear(NuevoNumero(), "1101010104",
            TipoDocumento.Cedula, "Juan", "  ", SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA"));
    }

    [Fact]
    public void Cliente_Crear_PasaporteValido_Ok()
    {
        var c = Cliente.Crear(NuevoNumero(), "ABC123456", TipoDocumento.Pasaporte, "Juan", "Perez",
            SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA");
        Assert.Equal("ABC123456", c.NumeroDocumento);
    }
}
