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
        Assert.Contains("El nombre del proceso es obligatorio", Assert.Throws<DomainException>(() => ProcesoProgramado.Crear("  ", "0 22 * * *")).Message);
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
        Assert.Contains("La expresión cron debe tener", Assert.Throws<DomainException>(() => p.ActualizarCron("no-cron")).Message);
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
        Assert.Contains("El nombre del parámetro es obligatorio", Assert.Throws<DomainException>(() => p.DefinirParametro("  ", "1", null)).Message);
    }

    [Fact]
    public void Ejecucion_Iniciar_SinProceso_Lanza()
    {
        Assert.Contains("La ejecución debe pertenecer a un proceso", Assert.Throws<DomainException>(() => EjecucionProceso.Iniciar(Guid.Empty)).Message);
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
        Assert.Contains("El nombre de la cuenta es obligatorio", Assert.Throws<DomainException>(() => CuentaContable.Crear("1.1.01", "  ", true)).Message);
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
        Assert.Contains("El nombre de la cuenta es obligatorio", Assert.Throws<DomainException>(() => c.ActualizarNombre("  ")).Message);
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
    public void Cuenta_DesactivarYReactivar_CambiaLaBandera()
    {
        var c = CuentaContable.Crear("1.1.01", "Caja", true);

        c.Desactivar();
        Assert.False(c.Activa);

        c.Reactivar();
        Assert.True(c.Activa);
    }

    [Fact]
    public void Cuenta_AdmiteAsientoManualPorOmisionYSePuedeApagar()
    {
        var c = CuentaContable.Crear("2.1.01.35.05", "Ahorros", true);
        Assert.True(c.PermiteAsientoManual);

        c.PermitirAsientoManual(false);
        Assert.False(c.PermiteAsientoManual);

        Assert.False(CuentaContable.Crear("1.1.01.05.05", "Caja", true, permiteAsientoManual: false).PermiteAsientoManual);
    }

    // --- Credito: Solicitar validaciones ---

    [Fact]
    public void Credito_Solicitar_NumeroMalo_Lanza()
    {
        Assert.Contains("El número de crédito no tiene un formato válido", Assert.Throws<DomainException>(() => Credito.Solicitar("MALO", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, false,
            1200m, 12, new DateOnly(2026, 1, 5))).Message);
    }

    [Fact]
    public void Credito_Solicitar_IdsVacios_Lanza()
    {
        Assert.Contains("El cliente es obligatorio", Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001", Guid.Empty,
            Guid.CreateVersion7(), Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, false,
            1200m, 12, new DateOnly(2026, 1, 5))).Message);
        Assert.Contains("El producto es obligatorio", Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(),
            Guid.Empty, Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, false,
            1200m, 12, new DateOnly(2026, 1, 5))).Message);
        Assert.Contains("La sucursal es obligatoria", Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.Empty, null, 18m, 6m, 100m, 5000m, 24, false,
            1200m, 12, new DateOnly(2026, 1, 5))).Message);
    }

    [Fact]
    public void Credito_Solicitar_MontoTresDecimalesYPlazoCero_Lanza()
    {
        Assert.Contains("El monto admite máximo", Assert.Throws<DomainException>(() => CreditoSolicitado(monto: 100.001m)).Message);
        Assert.Contains("El plazo debe estar entre", Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, false,
            1200m, 0, new DateOnly(2026, 1, 5))).Message);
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
        Assert.Contains("El motivo del rechazo es obligatorio", Assert.Throws<DomainException>(() => c.Rechazar("  ", "GERENTE1")).Message);
        var a = CreditoActivo();
        Assert.Contains("Solo se rechazan créditos solicitados", Assert.Throws<DomainException>(() => a.Rechazar("Tarde", "GERENTE1")).Message);
    }

    [Fact]
    public void Credito_AgregarGarantia_OkYEnAprobado_Lanza()
    {
        var c = CreditoSolicitado();
        c.AgregarGarantia("Moto", 2000m);
        Assert.Single(c.Garantias);
        var a = CreditoActivo();
        Assert.Contains("Solo se agregan garantías a créditos solicitados", Assert.Throws<DomainException>(() => a.AgregarGarantia("Moto", 2000m)).Message);
    }

    [Fact]
    public void Credito_AgregarGarante_DuplicadoYEnAprobado_Lanza()
    {
        var c = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, false,
            1200m, 12, new DateOnly(2026, 1, 5));
        var gid = Guid.CreateVersion7();
        c.AgregarGarante(gid, "Juan", "1710034065", 500m);
        Assert.Contains("Ese socio ya es garante de este crédito", Assert.Throws<DomainException>(() => c.AgregarGarante(gid, "Juan", "1710034065", 500m)).Message);
        var a = CreditoActivo();
        Assert.Contains("Solo se agregan garantes a créditos solicitados", Assert.Throws<DomainException>(() => a.AgregarGarante(Guid.CreateVersion7(), "X", "1710034065", 100m)).Message);
    }

    [Fact]
    public void Credito_AprobarConDiaHabil_SinUsuario_Lanza()
    {
        var c = CreditoSolicitado();
        Assert.Contains("El usuario que aprueba es obligatorio", Assert.Throws<DomainException>(() =>
            c.AprobarConDiaHabil("  ", new DateOnly(2026, 1, 6), null)).Message);
    }

    // --- Credito: cargos / oficial / garante ---

    [Fact]
    public void Credito_AplicarCargo_CuotaInexistente_Lanza()
    {
        var c = CreditoActivo();
        Assert.Contains("no existe en la tabla", Assert.Throws<DomainException>(() => c.AplicarCargo(Guid.CreateVersion7(), "X",
            TipoCargoCredito.SeguroDesgravamen, MomentoCargoCredito.Cuota, 5m, cuotaNumero: 99)).Message);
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
        Assert.Contains("El cargo no existe", Assert.Throws<DomainException>(() => c.ExonerarCargo(5, "X", "cajero")).Message);
        Assert.Contains("El cargo no existe", Assert.Throws<DomainException>(() => c.AnularCargo(-1, "X")).Message);
    }

    [Fact]
    public void Credito_CambiarOficial_OkYSinUsuario_Lanza()
    {
        var c = CreditoActivo();
        var nuevo = Guid.CreateVersion7();
        c.CambiarOficial(nuevo, "GERENTE1");
        Assert.Equal(nuevo, c.OficialId);
        Assert.Contains("El usuario es obligatorio", Assert.Throws<DomainException>(() => c.CambiarOficial(nuevo, "  ")).Message);
        var s = CreditoSolicitado();
        Assert.Contains("Solo se reasigna cartera vigente", Assert.Throws<DomainException>(() => s.CambiarOficial(nuevo, "GERENTE1")).Message);
    }

    [Fact]
    public void Credito_EjecutarGarante_Errores_Lanza()
    {
        var s = CreditoSolicitado();
        Assert.Contains("Solo se ejecuta garante en créditos activos", Assert.Throws<DomainException>(() => s.EjecutarGarante(0, 100m, "CAJERO1", new DateOnly(2026, 2, 1))).Message);
        var c = CreditoActivo(conGarante: true);
        Assert.Contains("El garante no existe", Assert.Throws<DomainException>(() => c.EjecutarGarante(9, 100m, "CAJERO1", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("El usuario es obligatorio", Assert.Throws<DomainException>(() => c.EjecutarGarante(0, 100m, "  ", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("El monto a ejecutar debe ser mayor a cero", Assert.Throws<DomainException>(() => c.EjecutarGarante(0, 0m, "CAJERO1", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("El monto admite máximo", Assert.Throws<DomainException>(() => c.EjecutarGarante(0, 10.001m, "CAJERO1", new DateOnly(2026, 2, 1))).Message);
    }

    [Fact]
    public void Credito_ReversarSinPagos_Lanza()
    {
        var c = CreditoActivo();
        Assert.Contains("Solo se puede reversar el último movimiento si es un pago", Assert.Throws<DomainException>(() =>
            c.ReversarUltimoPago("Nada", "GERENTE1", new DateOnly(2026, 2, 6))).Message);
    }

    // --- CuentaAhorro ---

    [Fact]
    public void Ahorro_Abrir_Validaciones_Lanza()
    {
        Assert.Contains("El número de cuenta no tiene un formato válido", Assert.Throws<DomainException>(() => CuentaAhorro.Abrir("MALO", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 2.5m, new DateOnly(2026, 1, 1))).Message);
        Assert.Contains("El cliente es obligatorio", Assert.Throws<DomainException>(() => CuentaAhorro.Abrir("AHO-01-000001", Guid.Empty,
            Guid.CreateVersion7(), Guid.CreateVersion7(), 2.5m, new DateOnly(2026, 1, 1))).Message);
        Assert.Contains("El producto es obligatorio", Assert.Throws<DomainException>(() => CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(),
            Guid.Empty, Guid.CreateVersion7(), 2.5m, new DateOnly(2026, 1, 1))).Message);
        Assert.Contains("La sucursal es obligatoria", Assert.Throws<DomainException>(() => CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.Empty, 2.5m, new DateOnly(2026, 1, 1))).Message);
        Assert.Contains("La tasa pactada debe estar entre", Assert.Throws<DomainException>(() => AbrirAhorro(tasa: 101m)).Message);
        Assert.Contains("El plazo del depósito debe ser mayor a cero días", Assert.Throws<DomainException>(() => AbrirAhorro(plazo: 0)).Message);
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
        dpf.Depositar(500m, dpf.FechaApertura, "CAJERO1");
        Assert.Contains("no admite retiros anticipados", Assert.Throws<DomainException>(() => dpf.Retirar(100m, new DateOnly(2026, 1, 15), "CAJERO1")).Message);
        dpf.Retirar(100m, new DateOnly(2026, 5, 1), "CAJERO1");
        Assert.Equal(400m, dpf.Saldo);
    }

    [Fact]
    public void Ahorro_Abonar_OkYCasosBorde()
    {
        // 1000 × 2,5 % / 365 × 30 días = 2,05: el interés sale del devengo, no de un monto dado.
        var c = AbrirAhorro();
        c.Depositar(1000m, c.FechaApertura, "CAJERO1");
        var corte = new DateOnly(2026, 1, 31);
        c.Devengar(corte);
        var abono = c.Abonar(corte, corte, "SISTEMA");
        Assert.Equal(2.05m, abono!.Monto);
        Assert.Equal(1002.05m, c.Saldo);

        // Sin interés causado no hay abono, pero el corte avanza para no abonar el periodo otra vez.
        var vacia = AbrirAhorro();
        vacia.Devengar(corte);
        Assert.Null(vacia.Abonar(corte, corte, "SISTEMA"));
        Assert.Equal(corte, vacia.FechaUltimoInteres);
    }

    [Fact]
    public void Ahorro_OperarEnCerrada_Lanza()
    {
        var c = AbrirAhorro();
        c.Cerrar(c.FechaApertura, "CAJERO1");
        Assert.Equal(EstadoCuentaAhorro.Cerrada, c.Estado);
        Assert.Contains("La cuenta está cerrada; no admite operaciones", Assert.Throws<DomainException>(() => c.Depositar(10m, c.FechaApertura, "CAJERO1")).Message);
        Assert.Contains("La cuenta está cerrada; no admite operaciones", Assert.Throws<DomainException>(() => c.Abonar(new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 1), "SISTEMA")).Message);
        Assert.Contains("La cuenta está cerrada; no admite operaciones", Assert.Throws<DomainException>(() => c.AplicarCargo(1m, c.FechaApertura, "CAJERO1")).Message);
        Assert.Contains("La cuenta está cerrada; no admite operaciones", Assert.Throws<DomainException>(() => c.Cerrar(c.FechaApertura, "CAJERO1")).Message);
    }

    [Fact]
    public void Ahorro_Cargo_YRetencion_TresDecimales_Lanza()
    {
        var c = AbrirAhorro();
        c.Depositar(100m, c.FechaApertura, "CAJERO1");
        Assert.Contains("El cargo admite máximo", Assert.Throws<DomainException>(() => c.AplicarCargo(1.111m, c.FechaApertura, "CAJERO1")).Message);
        Assert.Contains("La retención admite máximo", Assert.Throws<DomainException>(() => c.AplicarRetencion(1.111m, c.FechaApertura, "CAJERO1")).Message);
        Assert.Contains("Saldo insuficiente para la retención", Assert.Throws<DomainException>(() => c.AplicarRetencion(500m, c.FechaApertura, "CAJERO1")).Message);
    }

    [Fact]
    public void Ahorro_Cerrar_SinUsuario_Lanza()
    {
        var c = AbrirAhorro();
        Assert.Contains("El usuario que cierra es obligatorio", Assert.Throws<DomainException>(() => c.Cerrar(c.FechaApertura, "  ")).Message);
    }

    // --- Productos ---

    [Fact]
    public void ProductoCredito_HabilitarYDesactivar_Ok()
    {
        var p = ProductoCredito.Crear("Ord", 18m, 100m, 5000m, 24);
        Assert.False(p.Activo); // nace sin habilitar
        p.Habilitar();
        Assert.True(p.Activo);
        p.Habilitar(); // idempotente
        p.Desactivar("Fin de vigencia");
        Assert.False(p.Activo);
        p.Desactivar(); // idempotente
        p.Habilitar();
        Assert.True(p.Activo);
    }

    [Fact]
    public void ProductoCredito_Crear_Validaciones_Lanza()
    {
        Assert.Contains("El nombre del producto es obligatorio", Assert.Throws<DomainException>(() => ProductoCredito.Crear("  ", 18m, 100m, 5000m, 24)).Message);
        Assert.Contains("La tasa de interés debe estar entre", Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 101m, 100m, 5000m, 24)).Message);
        Assert.Contains("La tasa de interés admite máximo", Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18.111m, 100m, 5000m, 24)).Message);
        Assert.Contains("La base anual de mora es", Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 100m, 5000m, 24, baseMoraAnualDias: 300)).Message);
        Assert.Contains("El monto mínimo debe ser mayor a cero", Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 0m, 5000m, 24)).Message);
        Assert.Contains("Los montos admiten máximo", Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 100.001m, 5000m, 24)).Message);
        Assert.Contains("El plazo máximo debe ser mayor a cero meses", Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 100m, 5000m, 0)).Message);
        Assert.Contains("La cobertura debe estar entre", Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 100m, 5000m, 24, coberturaMinimaPorcentaje: 600m)).Message);
        Assert.Contains("La cobertura admite máximo", Assert.Throws<DomainException>(() => ProductoCredito.Crear("X", 18m, 100m, 5000m, 24, coberturaMinimaPorcentaje: 1.111m)).Message);
    }

    [Fact]
    public void ProductoCredito_Actualizar_TasaMala_Lanza()
    {
        var p = ProductoCredito.Crear("Ord", 18m, 100m, 5000m, 24);
        Assert.Contains("La tasa de interés debe estar entre", Assert.Throws<DomainException>(() => p.Actualizar(-1m, 100m, 5000m, 24)).Message);
        Assert.Contains("La base anual de mora es", Assert.Throws<DomainException>(() => p.Actualizar(18m, 100m, 5000m, 24, baseMoraAnualDias: 300)).Message);
    }

    [Fact]
    public void ProductoAhorro_ActualizarDesactivarHabilitar_Ok()
    {
        var p = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2.5m);
        p.ActualizarTasa(3m);
        Assert.Equal(3m, p.TasaInteresAnual);
        Assert.Contains("La tasa anual debe estar entre", Assert.Throws<DomainException>(() => p.ActualizarTasa(101m)).Message);
        Assert.False(p.Activo); // nace sin habilitar
        p.Habilitar();
        Assert.True(p.Activo);
        p.Desactivar("Fin");
        Assert.False(p.Activo);
        p.Desactivar();
        p.Habilitar();
        Assert.True(p.Activo);
        Assert.Contains("El nombre del producto es obligatorio", Assert.Throws<DomainException>(() => ProductoAhorro.Crear("  ", "PROD", TipoProductoAhorro.Vista, 2m)).Message);
        Assert.Contains("El saldo mínimo de apertura no puede ser negativo", Assert.Throws<DomainException>(() => ProductoAhorro.Crear("X", "X", TipoProductoAhorro.Vista, 2m, terminos: TerminosAhorro.Crear(saldoMinimoApertura: -1m))).Message);
    }

    [Fact]
    public void ProductoAporte_ActualizarHabilitarDesactivar_Ok()
    {
        var p = ProductoAporte.Crear("Aporte", 10m);
        Assert.False(p.Activo); // nace sin habilitar
        p.ActualizarValor(12m);
        Assert.Equal(12m, p.ValorNominal);
        p.Habilitar();
        Assert.True(p.Activo);
        p.Habilitar(); // idempotente
        p.Desactivar("Fin");
        Assert.False(p.Activo);
        p.Desactivar();
        p.Habilitar();
        Assert.True(p.Activo);
    }

    // --- DireccionCliente ---

    [Fact]
    public void Direccion_Crear_Validaciones_Lanza()
    {
        Assert.Contains("El cliente es obligatorio", Assert.Throws<DomainException>(() => new DireccionCliente(Guid.Empty, TipoDireccion.Domicilio, "Quito", "Pichincha")).Message);
        Assert.Contains("La ciudad/cantón es obligatoria", Assert.Throws<DomainException>(() => new DireccionCliente(Guid.CreateVersion7(), TipoDireccion.Domicilio, "  ", "Pichincha")).Message);
        Assert.Contains("La provincia es obligatoria", Assert.Throws<DomainException>(() => new DireccionCliente(Guid.CreateVersion7(), TipoDireccion.Domicilio, "Quito", "  ")).Message);
    }

    [Fact]
    public void Direccion_DesactivadaSePuedeReactivar()
    {
        var c = NuevoCliente();
        var d = c.AgregarDireccion(TipoDireccion.Domicilio, "Quito", "Pichincha", calle: "Av. 1");
        c.DesactivarDireccion(d.Id);
        Assert.False(d.EsActiva);
        d.Reactivar();
        Assert.True(d.EsActiva);
    }

    // La cadena que las listas muestran para una dirección.
    [Fact]
    public void Direccion_ToString_MuestraCiudadYProvincia()
    {
        var simple = new DireccionCliente(Guid.CreateVersion7(), TipoDireccion.Negocio, "Cuenca", "Azuay");

        Assert.Equal("Cuenca, Azuay", simple.ToString());
    }

    [Fact]
    public void Direccion_Actualizar_CiudadVacia_Lanza()
    {
        var c = NuevoCliente();
        var d = c.AgregarDireccion(TipoDireccion.Domicilio, "Quito", "Pichincha", calle: "Av. 1");
        Assert.Contains("Ciudad y provincia son obligatorias", Assert.Throws<DomainException>(() =>
            c.ActualizarDireccion(d.Id, TipoDireccion.Domicilio, "  ", "Pichincha", null, null, null, null, null)).Message);
    }

    // --- Cliente: Actualizar / transiciones / documentos ---

    [Fact]
    public void Cliente_Actualizar_EnCerrado_Lanza()
    {
        var c = ClienteActivo();
        c.Cerrar("USER_PRUEBA");
        Assert.Contains("No se puede actualizar un cliente en estado Cerrado", Assert.Throws<DomainException>(() => c.Actualizar("Ana", "Torres")).Message);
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
        Assert.Contains("El ID del usuario aprobador es obligatorio", Assert.Throws<DomainException>(() => c.Aprobar("  ")).Message);
        c.Aprobar("USER_PRUEBA");
        Assert.Contains("Solo se pueden aprobar clientes en estado Pendiente", Assert.Throws<DomainException>(() => c.Aprobar("USER_PRUEBA")).Message);
    }

    [Fact]
    public void Cliente_Rechazar_SinUsuarioYSinMotivo_Lanza()
    {
        var c = NuevoCliente();
        Assert.Contains("El ID del usuario que rechaza es obligatorio", Assert.Throws<DomainException>(() => c.Rechazar("  ", "Motivo")).Message);
        Assert.Contains("El motivo del rechazo es obligatorio", Assert.Throws<DomainException>(() => c.Rechazar("USER_PRUEBA", "  ")).Message);
        var a = ClienteActivo();
        Assert.Contains("Solo se pueden rechazar clientes en estado Pendiente", Assert.Throws<DomainException>(() => a.Rechazar("USER_PRUEBA", "Tarde")).Message);
    }

    [Fact]
    public void Cliente_Cerrar_Suspender_Reactivar_Errores_Lanza()
    {
        var p = NuevoCliente();
        Assert.Contains("Solo se pueden cerrar clientes activos o suspendidos", Assert.Throws<DomainException>(() => p.Cerrar("  ")).Message);
        Assert.Contains("Solo se pueden suspender clientes activos", Assert.Throws<DomainException>(() => p.Suspender("USER_PRUEBA")).Message);
        Assert.Contains("El ID del usuario es obligatorio", Assert.Throws<DomainException>(() => ClienteActivo().Suspender("  ")).Message);
        var a = ClienteActivo();
        Assert.Contains("Solo se pueden reactivar clientes suspendidos", Assert.Throws<DomainException>(() => a.Reactivar("USER_PRUEBA")).Message);
    }

    [Fact]
    public void Cliente_Crear_DocumentosInvalidos_Lanza()
    {
        Assert.Contains("El número de documento es obligatorio", Assert.Throws<DomainException>(() => Cliente.Crear(NuevoNumero(), "  ",
            TipoDocumento.Cedula, "Juan", "Perez", SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA")).Message);
        Assert.Contains("El RUC no es válido", Assert.Throws<DomainException>(() => Cliente.Crear(NuevoNumero(), "1234567890123",
            TipoDocumento.Ruc, "Juan", "Perez", SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA")).Message);
        Assert.Contains("El pasaporte debe tener entre", Assert.Throws<DomainException>(() => Cliente.Crear(NuevoNumero(), "AB",
            TipoDocumento.Pasaporte, "Juan", "Perez", SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA")).Message);
        Assert.Contains("Los apellidos son obligatorios", Assert.Throws<DomainException>(() => Cliente.Crear(NuevoNumero(), "1101010104",
            TipoDocumento.Cedula, "Juan", "  ", SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA")).Message);
    }

    [Fact]
    public void Cliente_Crear_PasaporteValido_Ok()
    {
        var c = Cliente.Crear(NuevoNumero(), "ABC123456", TipoDocumento.Pasaporte, "Juan", "Perez",
            SucursalId, new DateOnly(1990, 1, 1), "USER_PRUEBA");
        Assert.Equal("ABC123456", c.NumeroDocumento);
    }
}
