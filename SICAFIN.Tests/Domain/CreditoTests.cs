using SICAFIN.Domain.Seguridad;
using SICAFIN.Domain.Aportes;
using System.Reflection;
using SICAFIN.Domain.Productos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Creditos.Eventos;

namespace SICAFIN.Tests.Domain;

public sealed class CreditoTests
{
    private static readonly Guid ClienteId = Guid.CreateVersion7();
    private static readonly Guid ProductoId = Guid.CreateVersion7();
    private static readonly Guid SucursalId = Guid.CreateVersion7();

    private static Credito Solicitar(decimal monto = 1200m, int plazo = 12) =>
        Credito.Solicitar("CRE-01-000001", ClienteId, ProductoId, SucursalId, null,
            18m, 6m, 100m, 5000m, 24, requiereGarante: true,
            monto, plazo, new DateOnly(2026, 1, 5));

    private static Credito CreditoAprobado(int baseMoraDias = 360)
    {
        var credito = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, false,
            1200m, 12, new DateOnly(2026, 1, 5), baseMoraDias);
        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        return credito;
    }

    private static Credito CreditoActivo(bool conGarante = false)
    {
        var credito = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, conGarante,
            1200m, 12, new DateOnly(2026, 1, 5));
        if (conGarante)
            credito.AgregarGarante(Guid.CreateVersion7(), "Juan Pérez", "1712345675", 1200m);
        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        credito.Desembolsar("CAJERO1", new DateOnly(2026, 1, 7));
        return credito;
    }

    private static Credito CreditoSolicitado(decimal monto = 1200m) =>
        Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, false,
            monto, 12, new DateOnly(2026, 1, 5));

    /// <summary>Crédito aprobado y desembolsado el mismo día (6 de enero).</summary>
    private static Credito CreditoDesembolsadoAlAprobar(bool conGarante = false)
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

    private static readonly Guid MedioId = Guid.CreateVersion7();

    private static readonly DateOnly F0 = new(2026, 1, 1);

    private static Credito CrearCredito(decimal monto = 1000m, int plazo = 12, decimal mora = 20m)
    {
        return Credito.Solicitar(
            "CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            null, 12m, mora, 1m, 100000m, 360, false, monto, plazo, F0);
    }

    private static Credito CrearCreditoActivo(decimal monto = 1000m, int plazo = 12)
    {
        var c = CrearCredito(monto, plazo);
        c.Aprobar("gerente", F0);
        c.Desembolsar("cajero", F0);
        return c;
    }

    [Fact]
    public void Solicitar_FueraDeRango_Lanza()
    {
        Assert.Contains("El monto debe estar entre", Assert.Throws<DomainException>(() =>
            Solicitar(monto: 50m)).Message);
    }

    [Fact]
    public void Solicitar_TasaTresDecimales_Lanza()
    {
        Assert.Contains("Las tasas admiten máximo", Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001",
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), null,
            18.125m, 6m, 100m, 5000m, 24, false, 1200m, 12, new DateOnly(2026, 1, 5))).Message);
    }

    [Fact]
    public void Aprobar_SinGaranteExigido_Lanza()
    {
        var credito = Solicitar();

        Assert.Contains("El producto exige al menos un garante activo", Assert.Throws<DomainException>(() =>
            credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6))).Message);
    }

    [Fact]
    public void Aprobar_ConGarante_GeneraTabla()
    {
        var credito = Solicitar();
        credito.AgregarGarante(Guid.CreateVersion7(), "Maria Lopez", "1701234567", 1200m);

        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));

        Assert.Equal(EstadoCredito.Aprobado, credito.Estado);
        Assert.Equal(12, credito.Cuotas.Count);
        Assert.Equal(1200m, credito.Cuotas.Sum(c => c.Capital));
        Assert.Equal(new DateOnly(2026, 2, 6), credito.Cuotas[0].Vencimiento);
    }

    [Fact]
    public void Garante_PropioSolicitante_Lanza()
    {
        var credito = Solicitar();

        Assert.Contains("El solicitante no puede ser su propio garante", Assert.Throws<DomainException>(() =>
            credito.AgregarGarante(ClienteId, "Juan Perez", "1101010104", 1200m)).Message);
    }

    [Fact]
    public void Desembolsar_SinAprobar_Lanza()
    {
        var credito = Solicitar();

        Assert.Contains("Solo se desembolsan créditos aprobados", Assert.Throws<DomainException>(() =>
            credito.Desembolsar("CAJERO1", new DateOnly(2026, 1, 7))).Message);
    }

    [Fact]
    public void MoraCuota_Base360_MayorQueBase365()
    {
        var c360 = CreditoAprobado(360);
        var c365 = CreditoAprobado(365);
        var fecha = new DateOnly(2026, 6, 6);

        var m360 = c360.MoraCuota(c360.Cuotas[0], fecha);
        var m365 = c365.MoraCuota(c365.Cuotas[0], fecha);

        Assert.True(m360 > 0m);
        Assert.True(m365 > 0m);
        Assert.True(m360 > m365);
    }

    [Fact]
    public void BaseMora_FueraDe360o365_Lanza()
    {
        Assert.Contains("La base anual de mora es", Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001",
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), null,
            18m, 6m, 100m, 5000m, 24, false, 1200m, 12, new DateOnly(2026, 1, 5), 300)).Message);
    }

    [Fact]
    public void PagoTotal_ConMora_CierraEnPagado()
    {
        var credito = CreditoAprobado(365);
        credito.Desembolsar("CAJERO1", new DateOnly(2026, 1, 7));
        var fecha = new DateOnly(2026, 2, 16);
        var total = credito.TotalAdeudado(fecha);

        credito.AplicarPagoConCargos(total, fecha, Guid.CreateVersion7(), "CAJERO1", true);

        Assert.Equal(EstadoCredito.Pagado, credito.Estado);
    }

    [Fact]
    public void EjecutarGarante_AmortizaDeudaConDesglose()
    {
        var credito = CreditoActivo(conGarante: true);

        var (indice, monto) = credito.EjecutarGarante(0, 500m, "CAJERO1", new DateOnly(2026, 1, 10));

        Assert.Equal(0, indice);
        Assert.Equal(500m, monto);
        Assert.True(credito.SaldoCapital < 1200m);
        Assert.Equal(500m, credito.Garantes[0].MontoEjecutado);
        var cobro = credito.Transacciones.Single(t => t.Tipo == TipoTransaccionCredito.EjecucionGarante);
        Assert.Equal(500m, cobro.Monto);
        Assert.Equal(cobro.Monto - credito.SaldoAFavor,
            cobro.ACapital + cobro.AInteres + cobro.AMora + cobro.ACargo);
    }

    [Fact]
    public void EjecutarGarante_DevuelveElDesgloseConLoQueSeAsienta_YElSobrepagoSeSeparaDelCobro()
    {
        var credito = CreditoActivo(conGarante: true);

        var ejecucion = credito.EjecutarGarante(0, 500m, "CAJERO1", new DateOnly(2026, 1, 10));

        var cobro = credito.Transacciones.Single(t => t.Tipo == TipoTransaccionCredito.EjecucionGarante);
        Assert.Equal(cobro.ACapital, ejecucion.ACapital);
        Assert.Equal(cobro.AInteres, ejecucion.AInteres);
        Assert.Equal(cobro.AMora, ejecucion.AMora);
        Assert.Equal(cobro.ACargo, ejecucion.ACargo);
        Assert.Equal(ejecucion.Monto,
            ejecucion.ACapital + ejecucion.AInteres + ejecucion.AMora + ejecucion.ACargo + ejecucion.Sobrepago);
        Assert.True(ejecucion.ACapital > 0, "El cobro del garante amortiza capital: debe acreditar la cartera.");
    }

    [Fact]
    public void Garante_Ejecutar_DescuentaSaldo()
    {
        var credito = Credito.Solicitar("CRE-01-000002", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 12m, 6m, 100m, 5000m, 12, requiereGarante: true,
            1000m, 12, new DateOnly(2026, 1, 5));
        credito.AgregarGarante(Guid.CreateVersion7(), "Juan Pérez", "1712345675", 500m);
        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        credito.Desembolsar("CAJERO1", new DateOnly(2026, 1, 6));

        credito.EjecutarGarante(0, 200m, "CAJERO1", new DateOnly(2026, 3, 1));

        Assert.Equal(300m, credito.Garantes[0].SaldoGarantia);
        Assert.Equal(EstadoGarante.Activo, credito.Garantes[0].Estado);
        credito.EjecutarGarante(0, 300m, "CAJERO1", new DateOnly(2026, 3, 2));
        Assert.Equal(EstadoGarante.Ejecutado, credito.Garantes[0].Estado);
    }

    [Fact]
    public void Garantia_Avaluo_CalculaCobertura()
    {
        var g = new GarantiaCredito("Moto", 2000m);
        g.RegistrarAvaluo(1500m, new DateOnly(2026, 1, 10), 1000m);
        Assert.Equal(150m, g.CoberturaPorcentaje);
    }

    [Fact]
    public void Desglose_ExcedeMonto_Lanza()
    {
        var tx = new TransaccionCredito(TipoTransaccionCredito.Pago, 100m,
            new DateOnly(2026, 1, 10), "CAJERO1");

        Assert.Contains("El desglose excede el monto de la transacción", Assert.Throws<DomainException>(() => tx.DefinirDesglose(60m, 50m, 0m, 0m)).Message);
    }

    [Fact]
    public void SolicitarReestructura_PublicaEvento()
    {
        var sol = SolicitudReestructura.Solicitar(Guid.CreateVersion7(), TipoReestructura.ExtensionPlazo,
            3, 0, null, "Apoyo", "OFICIAL1", new DateOnly(2026, 2, 1));
        Assert.Contains(sol.Eventos, e => e is ReestructuraSolicitada);
    }

    [Fact]
    public void Reestructura_CuatroOjos_ExigeDistintoAprobador()
    {
        var sol = SolicitudReestructura.Solicitar(Guid.CreateVersion7(), TipoReestructura.ExtensionPlazo,
            3, 0, null, "Baja ventas", "OFICIAL1", new DateOnly(2026, 2, 1));
        Assert.Contains("El aprobador debe ser distinto del solicitante", Assert.Throws<DomainException>(() =>
            sol.Aprobar("OFICIAL1", new DateOnly(2026, 2, 2))).Message);
    }

    [Fact]
    public void Reestructura_ConservaFotoDePendientes()
    {
        var credito = CreditoActivo();
        var solicitud = SolicitudReestructura.Solicitar(credito.Id, TipoReestructura.ExtensionPlazo,
            6, 0, null, "Alivio de cuota", "OFICIAL1", new DateOnly(2026, 2, 1));
        solicitud.Aprobar("GERENTE1", new DateOnly(2026, 2, 2));

        credito.AplicarReestructura(solicitud, new DateOnly(2026, 2, 3));
        solicitud.MarcarAplicada("GERENTE1");

        Assert.Equal(12, credito.CuotasRetiradas.Count);
        Assert.Equal(18, credito.Cuotas.Count);
        Assert.Equal(1200m, credito.Cuotas.Sum(c => c.Capital));
        Assert.Equal("GERENTE1", solicitud.ModificadoPor);
    }

    [Fact]
    public void Reestructura_RegeneraSoloPendientes()
    {
        var credito = CreditoActivo();
        credito.AplicarPago(credito.Cuotas[0].Total, new DateOnly(2026, 2, 6), Guid.CreateVersion7(), "CAJERO1");
        var pagadasAntes = credito.Cuotas.Count(c => c.Estado == EstadoCuota.Pagada);

        var sol = SolicitudReestructura.Solicitar(credito.Id, TipoReestructura.ExtensionPlazo,
            3, 1, null, "Apoyo socio", "OFICIAL1", new DateOnly(2026, 2, 7));
        sol.Aprobar("GERENTE1", new DateOnly(2026, 2, 8));
        credito.AplicarReestructura(sol, new DateOnly(2026, 2, 8));

        Assert.Equal(pagadasAntes, credito.Cuotas.Count(c => c.Estado == EstadoCuota.Pagada));
        Assert.Equal(1, credito.Reestructuras);
        Assert.Equal(EstadoSolicitudReestructura.Aprobada, sol.Estado);
        // 11 pendientes + 3 extra = 14 nuevas + 1 pagada = 15 cuotas.
        Assert.Equal(15, credito.Cuotas.Count);
        Assert.Contains(credito.Transacciones, t => t.Tipo == TipoTransaccionCredito.Reestructura);
    }

    [Fact]
    public void Rechazar_SinUsuario_LanzaDominio()
    {
        var solicitud = SolicitudReestructura.Solicitar(Guid.CreateVersion7(), TipoReestructura.ExtensionPlazo,
            6, 0, null, "Motivo", "OFICIAL1", new DateOnly(2026, 2, 1));

        Assert.Contains("El usuario que rechaza es obligatorio", Assert.Throws<DomainException>(() => solicitud.Rechazar("Motivo", "")).Message);
    }

    [Fact]
    public void HistorialOficial_ExigeCambio()
    {
        var mismo = Guid.CreateVersion7();
        Assert.Contains("El oficial no cambia", Assert.Throws<DomainException>(() =>
            HistorialOficialCredito.Crear(Guid.CreateVersion7(), mismo,
                mismo, new DateOnly(2026, 2, 1), "Rotación", "GERENTE1")).Message);
    }

    [Fact]
    public void Buro_ScoreBajo_ExigeGarante()
    {
        var v = VerificacionBuro.Registrar(Guid.CreateVersion7(), "EQUIFAX", 400,
            new DateOnly(2026, 2, 1), "{}", 600);
        Assert.True(v.ExigeGaranteAdicional);
        var ok = VerificacionBuro.Registrar(Guid.CreateVersion7(), "EQUIFAX", 700,
            new DateOnly(2026, 2, 1), "{}", 600);
        Assert.False(ok.ExigeGaranteAdicional);
    }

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
        var a = CreditoDesembolsadoAlAprobar();
        Assert.Contains("Solo se rechazan créditos solicitados", Assert.Throws<DomainException>(() => a.Rechazar("Tarde", "GERENTE1")).Message);
    }

    [Fact]
    public void Credito_AgregarGarantia_OkYEnAprobado_Lanza()
    {
        var c = CreditoSolicitado();
        c.AgregarGarantia("Moto", 2000m);
        Assert.Single(c.Garantias);
        var a = CreditoDesembolsadoAlAprobar();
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
        var a = CreditoDesembolsadoAlAprobar();
        Assert.Contains("Solo se agregan garantes a créditos solicitados", Assert.Throws<DomainException>(() => a.AgregarGarante(Guid.CreateVersion7(), "X", "1710034065", 100m)).Message);
    }

    [Fact]
    public void Credito_AprobarConDiaHabil_SinUsuario_Lanza()
    {
        var c = CreditoSolicitado();
        Assert.Contains("El usuario que aprueba es obligatorio", Assert.Throws<DomainException>(() =>
            c.AprobarConDiaHabil("  ", new DateOnly(2026, 1, 6), null)).Message);
    }

    [Fact]
    public void Credito_AplicarCargo_CuotaInexistente_Lanza()
    {
        var c = CreditoDesembolsadoAlAprobar();
        Assert.Contains("no existe en la tabla", Assert.Throws<DomainException>(() => c.AplicarCargo(Guid.CreateVersion7(), "X",
            TipoCargoCredito.SeguroDesgravamen, MomentoCargoCredito.Cuota, 5m, cuotaNumero: 99)).Message);
    }

    [Fact]
    public void Credito_ExonerarAnular_IndiceMalo_Lanza()
    {
        var c = CreditoDesembolsadoAlAprobar();
        Assert.Contains("El cargo no existe", Assert.Throws<DomainException>(() => c.ExonerarCargo(5, "X", "cajero", F0)).Message);
        Assert.Contains("El cargo no existe", Assert.Throws<DomainException>(() => c.AnularCargo(-1, "X", F0)).Message);
    }

    [Fact]
    public void Credito_CambiarOficial_OkYSinUsuario_Lanza()
    {
        var c = CreditoDesembolsadoAlAprobar();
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
        var c = CreditoDesembolsadoAlAprobar(conGarante: true);
        Assert.Contains("El garante no existe", Assert.Throws<DomainException>(() => c.EjecutarGarante(9, 100m, "CAJERO1", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("El usuario es obligatorio", Assert.Throws<DomainException>(() => c.EjecutarGarante(0, 100m, "  ", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("El monto a ejecutar debe ser mayor a cero", Assert.Throws<DomainException>(() => c.EjecutarGarante(0, 0m, "CAJERO1", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("El monto admite máximo", Assert.Throws<DomainException>(() => c.EjecutarGarante(0, 10.001m, "CAJERO1", new DateOnly(2026, 2, 1))).Message);
    }

    [Fact]
    public void Credito_ReversarSinPagos_Lanza()
    {
        var c = CreditoDesembolsadoAlAprobar();
        Assert.Contains("Solo se puede reversar el último movimiento si es un pago", Assert.Throws<DomainException>(() =>
            c.ReversarUltimoPago("Nada", "GERENTE1", new DateOnly(2026, 2, 6))).Message);
    }

    [Fact]
    public void Mora_TrasAbonoParcial_CalculaMoraSobreSaldoInsolutoYPreservaMoraAnterior()
    {
        var c = CrearCreditoActivo();
        var q1 = c.Cuotas[0];
        var dia30 = q1.Vencimiento.AddDays(30);
        var mora30 = c.MoraCuota(q1, dia30);

        var abono = mora30 + q1.Interes + Math.Round(q1.Capital / 2, 2);
        c.AplicarPagoConCargos(abono, dia30, MedioId, "cajero");

        var insoluto = q1.Capital - q1.CapitalPagado;
        var dia50 = q1.Vencimiento.AddDays(50);
        var moraCorrecta = Redondeo.ADosDecimales(insoluto * 20m / 100m / 365m * 20);

        Assert.True(insoluto > 0);
        Assert.Equal(moraCorrecta, c.MoraCuota(q1, dia50));
    }

    [Fact]
    public void Sobrepago_ReversarSecuencialmente_PermiteReversarSobrepagoYLuegoPagoOriginal()
    {
        var c = CrearCreditoActivo();
        var deuda = c.TotalAdeudado(F0);

        c.AplicarPagoConCargos(deuda + 10m, F0, MedioId, "cajero", permiteExcedente: true);
        Assert.Equal(2, c.Transacciones.Count(t => t.Tipo is TipoTransaccionCredito.Pago or TipoTransaccionCredito.Sobrepago));

        var revSobrepago = c.ReversarUltimoPago("Error en excedente", "cajero", F0);
        Assert.Equal(10m, revSobrepago.Monto);

        var revPago = c.ReversarUltimoPago("Error en pago original", "cajero", F0);
        Assert.Equal(deuda, revPago.Monto);
    }

    [Fact]
    public void TransaccionCredito_Igualdad_DistinguePorSecuencia()
    {
        var a = new TransaccionCredito(TipoTransaccionCredito.Pago, 10m, F0, "u");
        var b = new TransaccionCredito(TipoTransaccionCredito.Pago, 10m, F0, "u");

        a.EstablecerSecuencia(1);
        b.EstablecerSecuencia(2);

        Assert.NotEqual(a, b);
        Assert.NotEqual(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Credito_ExonerarOUltimoCargo_CierraCreditoSiEstaSaldado()
    {
        var c = CrearCredito();
        c.AplicarCargo(Guid.CreateVersion7(), "Apertura", TipoCargoCredito.Apertura, MomentoCargoCredito.Desembolso, 15m);
        c.Aprobar("gerente", F0);
        c.Desembolsar("cajero", F0);

        var totalCuotas = c.Cuotas.Sum(q => q.SaldoCuota);
        c.AplicarPagoConCargos(totalCuotas, F0, MedioId, "cajero");

        Assert.Equal(EstadoCredito.Activo, c.Estado);
        Assert.Equal(15m, c.TotalAdeudado(F0));

        c.ExonerarCargo(0, "Condonación social", "cajero", F0);

        Assert.Equal(0m, c.TotalAdeudado(F0));
        Assert.Equal(EstadoCredito.Pagado, c.Estado);
    }

    [Fact]
    public void Credito_Rechazar_ExigeUsuarioValidoYRegistraAuditoria()
    {
        var c1 = CrearCredito();
        Assert.Contains("El usuario es obligatorio", Assert.Throws<DomainException>(() => c1.Rechazar("Políticas internas", "")).Message);
        Assert.Contains("El usuario es obligatorio", Assert.Throws<DomainException>(() => c1.Rechazar("Políticas internas", "   ")).Message);

        var c2 = CrearCredito();
        c2.Rechazar("Score insuficiente", "oficial.riesgos");

        Assert.Equal(EstadoCredito.Rechazado, c2.Estado);
        Assert.Equal("oficial.riesgos", c2.RechazadoPor);
        Assert.Equal("Score insuficiente", c2.MotivoRechazo);
    }

    [Fact]
    public void Credito_EjecutarGarante_TopeEnTotalAdeudado_NoGeneraSaldoAFavorAlDeudor()
    {
        var c = CrearCredito(100m, 1);
        c.AgregarGarante(Guid.CreateVersion7(), "Pedro Garante", "1710034065", 5000m);
        c.Aprobar("gerente", F0);
        c.Desembolsar("cajero", F0);

        var deuda = c.TotalAdeudado(F0);

        var ex = Assert.Throws<DomainException>(() => c.EjecutarGarante(0, 1000m, "cajero", F0));
        Assert.Contains("no puede exceder el total adeudado", ex.Message, StringComparison.OrdinalIgnoreCase);

        c.EjecutarGarante(0, deuda, "cajero", F0);

        Assert.Equal(0m, c.SaldoAFavor);
        Assert.Equal(deuda, c.Garantes[0].MontoEjecutado);
        Assert.Equal(EstadoCredito.Pagado, c.Estado);
    }

    [Fact]
    public void Credito_Reestructura_ConservaInteresYMoraVencidaComoCargos()
    {
        var c = CrearCreditoActivo();
        var q1 = c.Cuotas[0];
        var fecha = q1.Vencimiento.AddDays(40);

        var interesVencido = c.Cuotas.Where(q => q.Vencimiento < fecha).Sum(q => q.Interes - q.InteresPagado);
        var moraVencida = c.Cuotas.Where(q => q.Vencimiento < fecha).Sum(q => c.MoraCuota(q, fecha));

        Assert.True(interesVencido > 0);
        Assert.True(moraVencida > 0);

        var sol = SolicitudReestructura.Solicitar(c.Id, TipoReestructura.ExtensionPlazo, 6, 0, null, "Calamidad", "oficial", fecha);
        sol.Aprobar("gerente", fecha);
        c.AplicarReestructura(sol, fecha);

        var cargoInteres = Assert.Single(c.Cargos, cg => cg.Tipo == TipoCargoCredito.InteresDiferido);
        var cargoMora = Assert.Single(c.Cargos, cg => cg.Tipo == TipoCargoCredito.MoraCuota);

        Assert.Equal(interesVencido, cargoInteres.Monto);
        Assert.Equal(moraVencida, cargoMora.Monto);
    }

    [Fact]
    public void CoberturaMinimaGarantias_ExigibleAlAprobarYRegistraAvaluo()
    {
        var c = Credito.Solicitar(
            "CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            null, 12m, 20m, 1m, 100000m, 360, false, 1000m, 12, F0, 365, coberturaMinimaPorcentaje: 120m);

        c.AgregarGarantia("Vehículo", 800m); // Cobertura 80% < 120%
        var ex = Assert.Throws<DomainException>(() => c.Aprobar("gerente", F0));
        Assert.Contains("inferior a la requerida", ex.Message, StringComparison.OrdinalIgnoreCase);

        // Oficial registra avalúo pericial de $1,300 (130% >= 120%)
        c.RegistrarAvaluoGarantia(0, 1300m, F0);
        Assert.Equal(130m, c.Garantias[0].CoberturaPorcentaje);

        c.Aprobar("gerente", F0);
        Assert.Equal(EstadoCredito.Aprobado, c.Estado);
    }

    [Fact]
    public void ReversionParcialMora_RestauraMoraPendientePrevia()
    {
        var c = CrearCreditoActivo();
        var q1 = c.Cuotas[0];
        var dia30 = q1.Vencimiento.AddDays(30);
        var mora30 = c.MoraCuota(q1, dia30);

        // Pago 1: solo mora. Pago 2: mora generada entre día 30 y 50.
        c.AplicarPagoConCargos(mora30, dia30, MedioId, "cajero");
        var dia50 = q1.Vencimiento.AddDays(50);
        var mora20 = c.MoraCuota(q1, dia50);
        Assert.True(mora20 > 0);
        c.AplicarPagoConCargos(mora20, dia50, MedioId, "cajero");

        // Al revertir el pago 2, la mora pendiente vuelve a ser la exigible antes de ese pago.
        c.ReversarUltimoPago("Error operativo", "cajero", dia50);
        Assert.Equal(mora20, c.MoraCuota(q1, dia50));
    }

    [Fact]
    public void TablaDegeneradaCuotasEnCero_SeRechazaEnAprobacion()
    {
        // Tasa 0% + monto ínfimo: el redondeo de la cuota fija agotaría el
        // saldo antes del plazo y dejaría cuotas en cero que bloquearían el cierre.
        var c = Credito.Solicitar(
            "CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            null, 0m, 20m, 1m, 100000m, 360, false, 1m, 36, F0);
        var ex = Assert.Throws<DomainException>(() => c.Aprobar("gerente", F0));
        Assert.Contains("cuotas en cero", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(EstadoCredito.Solicitado, c.Estado);
    }

    [Fact]
    public void Precancelacion_NoIncluyeInteresFuturo()
    {
        var c = CrearCreditoActivo();
        var fecha = c.Cuotas[0].Vencimiento.AddDays(10);

        var precancel = c.TotalPrecancelacion(fecha);
        var total = c.TotalAdeudado(fecha);

        // La precancelación es menor: no cobra el interés por devengar.
        Assert.True(precancel < total);

        var interesVencido = c.Cuotas
            .Where(q => q.Estado == EstadoCuota.Pendiente && fecha > q.Vencimiento)
            .Sum(q => q.Interes - q.InteresPagado);
        var mora = c.Cuotas
            .Where(q => q.Estado == EstadoCuota.Pendiente)
            .Sum(q => c.MoraCuota(q, fecha));
        Assert.Equal(c.SaldoCapital + interesVencido + mora, precancel);
    }

    [Fact]
    public void ReembolsarFavor_DescuentaFavorYDejaRastro()
    {
        var c = CrearCreditoActivo();
        var deuda = c.TotalAdeudado(F0);
        c.AplicarPagoConCargos(deuda + 40m, F0, MedioId, "cajero", permiteExcedente: true);
        Assert.Equal(40m, c.SaldoAFavor);

        var reembolso = c.ReembolsarFavor(25m, F0, "cajero");

        Assert.Equal(15m, c.SaldoAFavor);
        Assert.Equal(TipoTransaccionCredito.ReembolsoFavor, reembolso.Tipo);
        Assert.Equal(25m, reembolso.Monto);
        Assert.Contains("excede el saldo a favor", Assert.Throws<DomainException>(() => c.ReembolsarFavor(16m, F0, "cajero")).Message);
    }

    [Fact]
    public void PagoParcialConExcedente_RegistraPagoYSobrepagoSeparados()
    {
        // Deuda total + excedente: el Pago lleva solo lo imputado y el resto
        // queda como Sobrepago (nunca un Pago con desglose en cero).
        var c = CrearCreditoActivo();
        var deuda = c.TotalAdeudado(F0);
        var r = c.AplicarPagoConCargos(deuda + 25m, F0, MedioId, "cajero", permiteExcedente: true);

        Assert.Equal(25m, r.Sobrepago);
        var pago = Assert.Single(c.Transacciones, t => t.Tipo == TipoTransaccionCredito.Pago);
        var sobre = Assert.Single(c.Transacciones, t => t.Tipo == TipoTransaccionCredito.Sobrepago);
        Assert.Equal(deuda, pago.Monto);
        Assert.Equal(25m, sobre.Monto);
        Assert.Equal(25m, c.SaldoAFavor);
    }

    [Fact]
    public void ExonerarCargo_DejaTransaccionExoneracionConMotivo()
    {
        var c = CrearCredito();
        c.AplicarCargo(Guid.CreateVersion7(), "Apertura", TipoCargoCredito.Apertura, MomentoCargoCredito.Desembolso, 15m);
        c.Aprobar("gerente", F0);
        c.Desembolsar("cajero", F0);

        c.ExonerarCargo(0, "Condonación social", "cajero", F0);

        Assert.Equal(EstadoCargoCredito.Exonerado, c.Cargos[0].Estado);
        var tx = Assert.Single(c.Transacciones, t => t.Tipo == TipoTransaccionCredito.Exoneracion);
        Assert.Equal(15m, tx.Monto);
        Assert.Equal(15m, tx.ACargo);
        Assert.Contains("Solo se exoneran cargos pendientes", Assert.Throws<DomainException>(() => c.ExonerarCargo(0, "Otra", "cajero", F0)).Message);
    }

    [Fact]
    public void AnularCargo_PersisteMotivo()
    {
        var c = CrearCredito();
        c.AplicarCargo(Guid.CreateVersion7(), "Apertura", TipoCargoCredito.Apertura, MomentoCargoCredito.Desembolso, 15m);
        c.Aprobar("gerente", F0);

        c.AnularCargo(0, "Cargo duplicado", F0);

        Assert.Equal(EstadoCargoCredito.Anulado, c.Cargos[0].Estado);
        Assert.Equal("Cargo duplicado", c.Cargos[0].MotivoAnulacion);
        Assert.Contains("Solo se anulan cargos pendientes", Assert.Throws<DomainException>(() => c.AnularCargo(0, "X", F0)).Message);
    }

    [Fact]
    public void GaranteExterno_TopeTresYRetiro()
    {
        var c = CrearCredito();
        c.AgregarGarante(Guid.CreateVersion7(), "Socio Uno", "1710034065", 500m);
        c.AgregarGarante(Guid.Empty, "Juan Externo", "AB123456", 400m, TipoGarante.Externo);
        Assert.Equal(2, c.Garantes.Count(g => g.Estado == EstadoGarante.Activo));

        // Duplicado externo por cédula lanza; tope de 3 activos.
        Assert.Contains("Ese garante externo ya avala este crédito", Assert.Throws<DomainException>(() =>
            c.AgregarGarante(Guid.Empty, "Otro", "AB123456", 100m, TipoGarante.Externo)).Message);
        c.AgregarGarante(Guid.CreateVersion7(), "Socio Dos", "1710034065", 100m);
        Assert.Contains("El crédito admite máximo", Assert.Throws<DomainException>(() =>
            c.AgregarGarante(Guid.CreateVersion7(), "Socio Tres", "1710034065", 100m)).Message);

        // Retiro conserva rastro y libera el cupo.
        c.RetirarGarante(0);
        Assert.Equal(EstadoGarante.Retirado, c.Garantes[0].Estado);
        Assert.Equal(2, c.Garantes.Count(g => g.Estado == EstadoGarante.Activo));
    }

    [Fact]
    public void ReestructuraDesde_SoloReprogramaCuotasPosteriores()
    {
        var c = CrearCreditoActivo();
        // Desde = vencimiento de la cuota 3: las cuotas 1-2 quedan intactas.
        var desde = c.Cuotas[2].Vencimiento;
        var fecha = desde.AddDays(10);
        var sol = SolicitudReestructura.Solicitar(
            c.Id, TipoReestructura.ExtensionPlazo, 6, 0, null, "Calamidad", "oficial", fecha,
            desde: desde, recalcularInteres: false);
        sol.Aprobar("gerente", fecha);
        c.AplicarReestructura(sol, fecha);

        // Las 2 primeras cuotas siguen pendientes con sus números originales.
        Assert.Contains(c.Cuotas, q => q.Numero == 1 && q.Estado == EstadoCuota.Pendiente);
        Assert.Contains(c.Cuotas, q => q.Numero == 2 && q.Estado == EstadoCuota.Pendiente);
        // Las nuevas continúan después del máximo conservado.
        Assert.Equal(18, c.Cuotas.Count);
        Assert.Equal(10, c.CuotasRetiradas.Count);
        Assert.Equal(1000m, c.Cuotas.Sum(q => q.Capital));
    }

    [Fact]
    public void DevengoMensual_SumaInteresDeCuotasVencidasElMes()
    {
        var c = CrearCreditoActivo();
        var primera = c.Cuotas[0];
        var (anio, mes) = (primera.Vencimiento.Year, primera.Vencimiento.Month);

        var esperado = c.Cuotas
            .Where(q => q.Vencimiento.Year == anio && q.Vencimiento.Month == mes)
            .Sum(q => q.Interes - q.InteresPagado);

        Assert.True(esperado > 0);
        Assert.Equal(esperado, c.CalcularDevengoMes(anio, mes));
        Assert.Equal(0m, c.CalcularDevengoMes(2030, 1));

        var devengo = DevengoInteresMensual.Crear(c.Id, anio, mes, esperado);
        Assert.Equal(esperado, devengo.Monto);
        Assert.Contains("El mes del devengo no es válido", Assert.Throws<DomainException>(() => DevengoInteresMensual.Crear(c.Id, anio, 13, 1m)).Message);
    }

    [Fact]
    public void DesembolsoTardio_RegeneraTablaConFechaReal()
    {
        var c = CrearCredito();
        c.Aprobar("gerente", F0);
        var primerVencimientoAprobacion = c.Cuotas[0].Vencimiento;

        var desembolso = F0.AddDays(40);
        c.Desembolsar("cajero", desembolso);

        Assert.Equal(desembolso.AddMonths(1), c.Cuotas[0].Vencimiento);
        Assert.NotEqual(primerVencimientoAprobacion, c.Cuotas[0].Vencimiento);
        Assert.Contains("El desembolso no puede ser anterior a la aprobación", Assert.Throws<DomainException>(() =>
        {
            var otro = CrearCredito();
            otro.Aprobar("gerente", F0);
            otro.Desembolsar("cajero", F0.AddDays(-1));
        }).Message);
    }

    [Fact]
    public void Feriado_TrasladaVencimientoDirecto_AFechaEspecificada()
    {
        // Vencimiento normal: F0 (01/01/2026) + 1 mes = 01/02/2026 (domingo)
        // Feriado con traslado directo al 03/02/2026 (martes)
        var domingo = new DateOnly(2026, 2, 1);
        var martes = new DateOnly(2026, 2, 3);

        var tabla = CalculadoraCredito.TablaFrancesaConVencimientos(
            1000m, 12m, 1, F0,
            esInhabil: f => f == domingo,
            trasladar: true,
            trasladoEspecifico: f => f == domingo ? martes : null);

        Assert.Equal(martes, tabla[0].Vencimiento);
    }

    private static Credito CreditoAl12PorCientoA12Meses()
    {
        var credito = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 12m, 6m, 100m, 5000m, 12, requiereGarante: false,
            1200m, 12, new DateOnly(2026, 1, 5));
        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        credito.Desembolsar("CAJERO1", new DateOnly(2026, 1, 6));
        return credito;
    }

    [Fact]
    public void AplicarCargo_Cuota_EntraEnAdeudado()
    {
        var credito = CreditoAl12PorCientoA12Meses();
        var antes = credito.TotalAdeudado(new DateOnly(2026, 2, 6));

        credito.AplicarCargo(Guid.CreateVersion7(), "Seguro desgravamen",
            TipoCargoCredito.SeguroDesgravamen, MomentoCargoCredito.Cuota, 5.50m, cuotaNumero: 1);

        var despues = credito.TotalAdeudado(new DateOnly(2026, 2, 6));
        Assert.Equal(antes + 5.50m, despues);
    }

    [Fact]
    public void AplicarPagoConCargos_OrdenMoraCargoInteresCapital()
    {
        var credito = CreditoAl12PorCientoA12Meses();
        credito.AplicarCargo(Guid.CreateVersion7(), "Desgravamen",
            TipoCargoCredito.SeguroDesgravamen, MomentoCargoCredito.Cuota, 10m, cuotaNumero: 1);

        var fecha = new DateOnly(2026, 2, 16);
        var mora = credito.MoraCuota(credito.Cuotas[0], fecha);
        var cuota = credito.Cuotas[0];
        var total = cuota.Total + mora + 10m;

        var (aCap, aInt, aMor, aCar, sobre) = credito.AplicarPagoConCargos(
            total, fecha, Guid.CreateVersion7(), "CAJERO1");

        Assert.Equal(0, sobre);
        Assert.Equal(mora, aMor);
        Assert.Equal(10m, aCar);
        Assert.Equal(cuota.Interes, aInt);
        Assert.Equal(cuota.Capital, aCap);
    }

    [Fact]
    public void AplicarPagoConCargos_Excedente_QuedaAFavor()
    {
        var credito = CreditoAl12PorCientoA12Meses();
        var adeudado = credito.TotalAdeudado(new DateOnly(2026, 2, 6));

        var (_, _, _, _, sobre) = credito.AplicarPagoConCargos(
            adeudado + 25m, new DateOnly(2026, 2, 6), Guid.CreateVersion7(), "CAJERO1", permiteExcedente: true);

        Assert.Equal(25m, sobre);
        Assert.Equal(25m, credito.SaldoAFavor);
        Assert.Contains(credito.Transacciones, t => t.Tipo == TipoTransaccionCredito.Sobrepago);
    }

    [Fact]
    public void AplicarPago_Estricto_SobrepagoLanza()
    {
        var credito = CreditoAl12PorCientoA12Meses();
        var adeudado = credito.TotalAdeudado(new DateOnly(2026, 2, 6));

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            credito.AplicarPago(adeudado + 1m, new DateOnly(2026, 2, 6), Guid.CreateVersion7(), "CAJERO1"));
    }

    [Fact]
    public void ReversarUltimoPago_ConCargo_DevuelveAbono()
    {
        var credito = CreditoAl12PorCientoA12Meses();
        credito.AplicarCargo(Guid.CreateVersion7(), "Cobranza",
            TipoCargoCredito.GastoCobranza, MomentoCargoCredito.Cuota, 8m, cuotaNumero: 1);

        var fecha = new DateOnly(2026, 2, 6);
        var total = credito.Cuotas[0].Total + 8m;
        credito.AplicarPagoConCargos(total, fecha, Guid.CreateVersion7(), "CAJERO1");
        Assert.Equal(EstadoCuota.Pagada, credito.Cuotas[0].Estado);

        credito.ReversarUltimoPago("Prueba", "GERENTE1", fecha);

        Assert.Equal(EstadoCuota.Pendiente, credito.Cuotas[0].Estado);
        Assert.Equal(8m, credito.Cargos[0].Saldo);
    }

    [Fact]
    public void DiasMora_CuentaMayorVencido()
    {
        var credito = CreditoAl12PorCientoA12Meses();
        // Cuota 1 vence 2026-02-06.
        Assert.Equal(0, credito.DiasMora(new DateOnly(2026, 2, 6)));
        Assert.Equal(10, credito.DiasMora(new DateOnly(2026, 2, 16)));
    }

    [Fact]
    public void PausaMora_CubreRango()
    {
        var pausa = PausaMora.Crear(Guid.CreateVersion7(),
            new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 10), "Demanda");
        Assert.True(pausa.Cubre(new DateOnly(2026, 2, 5)));
        Assert.False(pausa.Cubre(new DateOnly(2026, 2, 11)));
    }

    [Fact]
    public void AplicarPago_OrdenMoraInteresCapital()
    {
        var credito = CreditoAl12PorCientoA12Meses();
        // Cuota 1 vence 2026-02-06; pago 10 días tarde: hay mora.
        var fechaPago = new DateOnly(2026, 2, 16);
        var moraCuota1 = credito.MoraCuota(credito.Cuotas[0], fechaPago);
        Assert.True(moraCuota1 > 0);

        var cuota1Total = credito.Cuotas[0].Total;
        var (aCap, aInt, aMor) = credito.AplicarPago(cuota1Total + moraCuota1, fechaPago,
            Guid.CreateVersion7(), "CAJERO1");

        Assert.Equal(moraCuota1, aMor);
        Assert.Equal(credito.Cuotas[0].Interes, aInt);
        Assert.Equal(credito.Cuotas[0].Capital, aCap);
        Assert.Equal(EstadoCuota.Pagada, credito.Cuotas[0].Estado);
    }

    [Fact]
    public void AplicarPago_TodoMarcaPagado()
    {
        var credito = CreditoAl12PorCientoA12Meses();
        var total = credito.TotalAdeudado(new DateOnly(2026, 2, 6));

        credito.AplicarPago(total, new DateOnly(2026, 2, 6), Guid.CreateVersion7(), "CAJERO1");

        Assert.Equal(EstadoCredito.Pagado, credito.Estado);
        Assert.IsType<SICAFIN.Domain.Creditos.Eventos.CreditoPagado>(
            credito.Eventos.OfType<SICAFIN.Domain.Creditos.Eventos.CreditoPagado>().Single());
    }

    [Fact]
    public void AplicarPago_GuardaDesgloseEnTransaccion()
    {
        var credito = CreditoAl12PorCientoA12Meses();
        var fechaPago = new DateOnly(2026, 2, 16);
        var mora = credito.MoraCuota(credito.Cuotas[0], fechaPago);

        credito.AplicarPago(credito.Cuotas[0].Total + mora, fechaPago, Guid.CreateVersion7(), "CAJERO1");

        var pago = credito.Transacciones.Last(t => t.Tipo == TipoTransaccionCredito.Pago);
        Assert.Equal(mora, pago.AMora);
        Assert.Equal(credito.Cuotas[0].Interes, pago.AInteres);
        Assert.Equal(credito.Cuotas[0].Capital, pago.ACapital);
    }

    [Fact]
    public void ReversarUltimoPago_ReabreCuotas()
    {
        var credito = CreditoAl12PorCientoA12Meses();
        credito.AplicarPago(credito.Cuotas[0].Total, new DateOnly(2026, 2, 6), Guid.CreateVersion7(), "CAJERO1");
        Assert.Equal(EstadoCuota.Pagada, credito.Cuotas[0].Estado);

        var reversion = credito.ReversarUltimoPago("Digitación errada", "GERENTE1", new DateOnly(2026, 2, 6));

        Assert.Equal(TipoTransaccionCredito.Reversion, reversion.Tipo);
        Assert.Equal(EstadoCuota.Pendiente, credito.Cuotas[0].Estado);
        Assert.Equal(EstadoCredito.Activo, credito.Estado);
        Assert.IsType<SICAFIN.Domain.Creditos.Eventos.PagoCreditoRevertido>(
            credito.Eventos.OfType<SICAFIN.Domain.Creditos.Eventos.PagoCreditoRevertido>().Single());
    }

    [Fact]
    public void ReversarUltimoPago_NoUltimo_Lanza()
    {
        var credito = CreditoAl12PorCientoA12Meses();
        credito.AplicarPago(credito.Cuotas[0].Total, new DateOnly(2026, 2, 6), Guid.CreateVersion7(), "CAJERO1");
        credito.ReversarUltimoPago("Primera reversión", "GERENTE1", new DateOnly(2026, 2, 6));

        // La última entrada ya es la reversión: no hay pago que revertir.
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            credito.ReversarUltimoPago("Otra", "GERENTE1", new DateOnly(2026, 2, 6)));
    }

    [Fact]
    public void ReversarUltimoPago_DeUnCreditoPagado_RestauraGarantesActivos()
    {
        var credito = CreditoActivo(conGarante: true);
        var fecha = new DateOnly(2026, 2, 6);
        var total = credito.TotalAdeudado(fecha);

        credito.AplicarPago(total, fecha, Guid.CreateVersion7(), "CAJERO1");
        Assert.Equal(EstadoCredito.Pagado, credito.Estado);
        Assert.Equal(EstadoGarante.Liberado, credito.Garantes[0].Estado);

        credito.ReversarUltimoPago("Pago aplicado al crédito equivocado", "GERENTE1", fecha);

        Assert.Equal(EstadoCredito.Activo, credito.Estado);
        Assert.Equal(EstadoGarante.Activo, credito.Garantes[0].Estado);
        var ejecucion = credito.EjecutarGarante(0, 100m, "CAJERO1", fecha);
        Assert.Equal(100m, ejecucion.Monto);
    }

    [Fact]
    public void ReversarUltimoPago_ConCargoDeDesembolsoYCargoDeCuota_DeshaceElUltimoCobradoYPermiteVolverAPagar()
    {
        var c = CrearCredito(monto: 200m, plazo: 2);
        c.AplicarCargo(Guid.CreateVersion7(), "Apertura", TipoCargoCredito.Apertura, MomentoCargoCredito.Desembolso, 20m);
        c.Aprobar("gerente", F0);
        c.Desembolsar("cajero", F0);
        c.AplicarCargo(Guid.CreateVersion7(), "Seguro Cuota 1", TipoCargoCredito.SeguroDesgravamen, MomentoCargoCredito.Cuota, 15m, cuotaNumero: 1);

        var pago1 = c.Cuotas[0].Total + 15m;
        c.AplicarPagoConCargos(pago1, F0, MedioId, "cajero");
        Assert.Equal(EstadoCuota.Pagada, c.Cuotas[0].Estado);
        Assert.Equal(EstadoCargoCredito.Pagado, c.Cargos[1].Estado);
        Assert.Equal(EstadoCargoCredito.Pendiente, c.Cargos[0].Estado);

        var pago2 = c.Cuotas[1].Total + 20m;
        c.AplicarPagoConCargos(pago2, F0, MedioId, "cajero");
        Assert.Equal(EstadoCredito.Pagado, c.Estado);

        c.ReversarUltimoPago("Error en segundo pago", "cajero", F0);
        Assert.Equal(EstadoCargoCredito.Pagado, c.Cargos[1].Estado);
        Assert.Equal(20m, c.Cargos[0].Saldo);

        c.AplicarPagoConCargos(pago2, F0, MedioId, "cajero", permiteExcedente: false);
        Assert.Equal(0m, c.SaldoAFavor);
        Assert.Equal(EstadoCredito.Pagado, c.Estado);
    }

    [Fact]
    public void Solicitar_LimitesExactosYValidaciones_RespetanFronteras()
    {
        var okMin = Credito.Solicitar("CRE-01-000001", ClienteId, ProductoId, SucursalId,
            null, 12m, 20m, 100m, 5000m, 24, false, 100m, 1, F0);
        var okMax = Credito.Solicitar("CRE-01-000002", ClienteId, ProductoId, SucursalId,
            null, 12m, 20m, 100m, 5000m, 24, false, 5000m, 24, F0);
        Assert.Equal(100m, okMin.MontoSolicitado);
        Assert.Equal(24, okMax.PlazoMeses);

        Assert.Throws<DomainException>(() => Credito.Solicitar("AHO-01-000001", ClienteId, ProductoId, SucursalId,
            null, 12m, 20m, 100m, 5000m, 24, false, 1000m, 12, F0));
        Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001", Guid.Empty, ProductoId, SucursalId,
            null, 12m, 20m, 100m, 5000m, 24, false, 1000m, 12, F0));
        Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001", ClienteId, Guid.Empty, SucursalId,
            null, 12m, 20m, 100m, 5000m, 24, false, 1000m, 12, F0));
        Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001", ClienteId, ProductoId, Guid.Empty,
            null, 12m, 20m, 100m, 5000m, 24, false, 1000m, 12, F0));
        Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001", ClienteId, ProductoId, SucursalId,
            null, 12m, 20m, 100m, 5000m, 24, false, 5000.01m, 12, F0));
        Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001", ClienteId, ProductoId, SucursalId,
            null, 12m, 20m, 100m, 5000m, 24, false, 1000m, 0, F0));
        Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001", ClienteId, ProductoId, SucursalId,
            null, 12m, 20m, 100m, 5000m, 24, false, 1000m, 25, F0));
        Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001", ClienteId, ProductoId, SucursalId,
            null, 12m, 20m, 0.01m, 5000m, 24, false, 0.05m, 12, F0));
    }

    [Fact]
    public void Aprobar_CoberturaExactaEnMinimo_SeAcepta()
    {
        var c = Credito.Solicitar("CRE-01-000001", ClienteId, ProductoId, SucursalId,
            null, 12m, 20m, 1m, 100000m, 360, false, 1000m, 12, F0, 365, coberturaMinimaPorcentaje: 120m);
        c.AgregarGarantia("Vehículo", 1200m);

        c.Aprobar("gerente", F0);

        Assert.Equal(EstadoCredito.Aprobado, c.Estado);
    }

    [Fact]
    public void TotalPrecancelacion_EnDiaDeVencimientoExacto_NoIncluyeInteresNiMora()
    {
        var c = CrearCreditoActivo();
        var venceQ1 = c.Cuotas[0].Vencimiento;

        Assert.Equal(c.SaldoCapital, c.TotalPrecancelacion(venceQ1));
        Assert.Equal(c.SaldoCapital + c.Cuotas[0].Interes + c.MoraCuota(c.Cuotas[0], venceQ1.AddDays(1)),
            c.TotalPrecancelacion(venceQ1.AddDays(1)));
    }

    [Fact]
    public void AplicarPagoConCargos_SinUsuario_FallaAntesDeMutarCuotas()
    {
        var c = CrearCreditoActivo();
        var saldoInicial = c.SaldoCapital;

        Assert.Throws<DomainException>(() => c.AplicarPagoConCargos(c.Cuotas[0].Total, F0, MedioId, "   "));
        Assert.Equal(saldoInicial, c.SaldoCapital);
        Assert.Equal(0m, c.Cuotas[0].CapitalPagado);
    }

    [Fact]
    public void ReembolsarFavor_MontoExactoYValidaciones()
    {
        var c = CrearCreditoActivo(100m, 1);
        var deuda = c.TotalAdeudado(F0);
        c.AplicarPagoConCargos(deuda + 25m, F0, MedioId, "cajero", permiteExcedente: true);

        Assert.Throws<DomainException>(() => c.ReembolsarFavor(0m, F0, "cajero"));
        Assert.Throws<DomainException>(() => c.ReembolsarFavor(25.01m, F0, "cajero"));
        Assert.Throws<DomainException>(() => c.ReembolsarFavor(10m, F0, "  "));

        c.ReembolsarFavor(25m, F0, "cajero");
        Assert.Equal(0m, c.SaldoAFavor);
    }

    [Fact]
    public void AplicarReestructura_EnFechaVencimientoExacta_NoConvierteEsaCuotaACargosDeMoraOInteres()
    {
        var c = CrearCreditoActivo();
        var venceQ1 = c.Cuotas[0].Vencimiento;
        var sol = SolicitudReestructura.Solicitar(c.Id, TipoReestructura.ExtensionPlazo, 3, 0, null, "Motivo", "oficial", venceQ1);
        sol.Aprobar("gerente", venceQ1);

        c.AplicarReestructura(sol, venceQ1);

        Assert.Empty(c.Cargos);
    }

    [Fact]
    public void ReversarUltimoPago_TrasAbonoPrevioAlDiaOMoraPrevia_RestauraFechaUltimoAbonoYMora()
    {
        // Caso 1: primer pago al día (<= vencimiento), segundo pago en mora y luego reversión.
        var c1 = CrearCreditoActivo();
        var q1 = c1.Cuotas[0];
        var abonoInicial = q1.Interes + 10m;
        c1.AplicarPagoConCargos(abonoInicial, q1.Vencimiento, MedioId, "cajero");
        Assert.Null(q1.FechaUltimoAbono);

        var dia30 = q1.Vencimiento.AddDays(30);
        var mora30 = c1.MoraCuota(q1, dia30);
        c1.AplicarPagoConCargos(mora30 + 5m, dia30, MedioId, "cajero");
        Assert.Equal(dia30, q1.FechaUltimoAbono);

        c1.ReversarUltimoPago("Error en segundo abono", "cajero", dia30);
        Assert.Null(q1.FechaUltimoAbono);
        Assert.Equal(0m, q1.MoraPendienteAnterior);
        Assert.Equal(mora30, c1.MoraCuota(q1, dia30));

        // Caso 2: pago 1 en dia30, pago 2 en dia50, reversión en dia50 debe restaurar FechaUltimoAbono a dia30.
        var c2 = CrearCreditoActivo();
        var q2 = c2.Cuotas[0];
        var m30 = c2.MoraCuota(q2, dia30);
        c2.AplicarPagoConCargos(m30, dia30, MedioId, "cajero");
        var dia40 = q2.Vencimiento.AddDays(40);
        var dia50 = q2.Vencimiento.AddDays(50);
        var m10EnDia40 = c2.MoraCuota(q2, dia40);
        var m20EnDia50 = c2.MoraCuota(q2, dia50);
        c2.AplicarPagoConCargos(m20EnDia50, dia50, MedioId, "cajero");

        c2.ReversarUltimoPago("Error en dia 50", "cajero", dia50);
        Assert.Equal(dia30, q2.FechaUltimoAbono);
        Assert.Equal(0m, c2.MoraCuota(q2, dia30));
        Assert.Equal(m10EnDia40, c2.MoraCuota(q2, dia40));
        Assert.Equal(m20EnDia50, c2.MoraCuota(q2, dia50));
    }
}
