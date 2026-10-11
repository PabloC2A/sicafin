using System.Reflection;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Regresiones de dominio de la auditoría de robustez bancaria (mora, reversos, cliente cerrado, identificadores,
/// fecha valor, garantías, reestructura y devengo). Cada prueba lleva el nombre de la regla que protege; antes se
/// llamaban «CasoNN» por el número del escenario de aquel documento, que no significa nada fuera de él.
/// </summary>
public sealed class VerificacionDominioTests
{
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
    public void AsientoContable_ElReversoSeReversaYElOriginalNoDosVeces()
    {
        // Como en Fineract: el reverso es un asiento manual sin reversar, así que se puede deshacer un reverso hecho
        // por error; lo que no se puede es reversar dos veces el mismo asiento.
        var a = AsientoContable.Crear(1, TipoAsiento.Diario, F0, "Asiento original");
        a.AgregarPartida("1.1.01", 100m, 0m);
        a.AgregarPartida("2.1.01", 0m, 100m);
        a.Publicar();

        var r1 = a.Reversar(2, "Corrección");
        Assert.True(a.EsReversado);
        Assert.Equal(r1.Id, a.AsientoReversoId);

        var exDoble = Assert.Throws<DomainException>(() => a.Reversar(3, "Intento duplicado"));
        Assert.Contains("reversado", exDoble.Message, StringComparison.OrdinalIgnoreCase);

        var r2 = r1.Reversar(4, "El reverso fue un error");
        Assert.True(r1.EsReversado);
        Assert.Equal(r1.Id, r2.AsientoOrigenId);
        Assert.Equal(100m, r2.Partidas.Single(p => p.CuentaCodigo == "1.1.01").Debe);
        Assert.Equal(100m, r2.Partidas.Single(p => p.CuentaCodigo == "2.1.01").Haber);
    }

    [Fact]
    public void Cliente_Cerrado_NoPermiteModificarIdentificadoresNiFamiliares()
    {
        var cli = Cliente.Crear("CLI-01-000001", "1710034065", TipoDocumento.Cedula, "Ana", "Paz",
            Guid.CreateVersion7(), F0, "u");
        cli.Aprobar("u");
        var pas = cli.AgregarIdentificador(TipoDocumento.Pasaporte, "AB123456");
        var fam = cli.AgregarFamiliar("Luis", Parentesco.Hermano);
        var dir = cli.AgregarDireccion(TipoDireccion.Domicilio, "Quito", "Pichincha", "Calle 1");

        cli.Cerrar("u", "Retiro voluntario");

        Assert.Contains("No se puede editar un cliente en estado Cerrado", Assert.Throws<DomainException>(() => cli.DesactivarIdentificador(pas.Id)).Message);
        Assert.Contains("No se puede editar un cliente en estado Cerrado", Assert.Throws<DomainException>(() => cli.ReactivarIdentificador(pas.Id)).Message);
        Assert.Contains("No se puede editar un cliente en estado Cerrado", Assert.Throws<DomainException>(() => cli.EliminarFamiliar(fam.Id)).Message);
        Assert.Contains("No se puede editar un cliente en estado Cerrado", Assert.Throws<DomainException>(() => cli.DesactivarDireccion(dir.Id)).Message);
    }

    [Fact]
    public void ValidadorCedula_DigitosUnicodeNoAscii_SonRechazados()
    {
        Assert.False(ValidadorCedula.EsValida("١٧١٠٠٣٤٠٦٥"));
        Assert.False(ValidadorCedula.EsRucValido("١٧١٠٠٣٤٠٦٥001"));
    }

    [Fact]
    public void Generadores_SignosYEspacios_SonRechazados()
    {
        Assert.False(GeneradorNumeroCliente.EsValido("CLI-+1-+00001"));
        Assert.False(GeneradorNumeroCliente.EsValido("CLI- 1-  0001"));
        Assert.False(GeneradorNumeroCuenta.EsValido("AHO- 1-  0001", "AHO"));
        Assert.False(GeneradorNumeroCuenta.EsValido("AHO-+1-+00001", "AHO"));

        Assert.Contains("El código de sucursal debe ser", Assert.Throws<DomainException>(() => GeneradorNumeroCuenta.Generar("AHO", "0", 1)).Message);
        Assert.Contains("El código de sucursal debe ser", Assert.Throws<DomainException>(() => GeneradorNumeroCuenta.Generar("AHO", "+1", 1)).Message);
        Assert.Contains("El código de sucursal debe ser", Assert.Throws<DomainException>(() => GeneradorNumeroCliente.Generar("0", 1)).Message);
        Assert.Contains("El código de sucursal debe ser", Assert.Throws<DomainException>(() => GeneradorNumeroCliente.Generar("+1", 1)).Message);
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
    public void ValueObjects_PropiedadesEncapsuladas_NoPermitenInitPublicoArbitrario()
    {
        var propMontoCaja = typeof(MovimientoCaja).GetProperty(nameof(MovimientoCaja.Monto));
        Assert.NotNull(propMontoCaja);
        Assert.True(propMontoCaja.SetMethod == null || !propMontoCaja.SetMethod.IsPublic);

        var propMontoAhorro = typeof(MovimientoAhorro).GetProperty(nameof(MovimientoAhorro.Monto));
        Assert.NotNull(propMontoAhorro);
        Assert.True(propMontoAhorro.SetMethod == null || !propMontoAhorro.SetMethod.IsPublic);

        var propTotalAporte = typeof(MovimientoAporte).GetProperty(nameof(MovimientoAporte.Total));
        Assert.NotNull(propTotalAporte);
        Assert.True(propTotalAporte.SetMethod == null || !propTotalAporte.SetMethod.IsPublic);

        var propMontoCargo = typeof(AbonoCargo).GetProperty(nameof(AbonoCargo.Monto));
        Assert.NotNull(propMontoCargo);
        Assert.True(propMontoCargo.SetMethod == null || !propMontoCargo.SetMethod.IsPublic);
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

        c.ExonerarCargo(0, "Condonación social", "cajero");

        Assert.Equal(0m, c.TotalAdeudado(F0));
        Assert.Equal(EstadoCredito.Pagado, c.Estado);
    }

    [Fact]
    public void HijosFinancieros_MutadoresSonInternos_ProtegenEncapsulamiento()
    {
        Assert.Null(typeof(GaranteCredito).GetMethod(nameof(GaranteCredito.Ejecutar), BindingFlags.Public | BindingFlags.Instance));
        Assert.Null(typeof(GaranteCredito).GetMethod(nameof(GaranteCredito.Liberar), BindingFlags.Public | BindingFlags.Instance));
        Assert.Null(typeof(TransaccionCredito).GetMethod(nameof(TransaccionCredito.DefinirDesglose), BindingFlags.Public | BindingFlags.Instance));
        Assert.Null(typeof(CargoCredito).GetMethod(nameof(CargoCredito.AplicarAbono), BindingFlags.Public | BindingFlags.Instance));
        Assert.Null(typeof(IdentificadorCliente).GetMethod(nameof(IdentificadorCliente.Desactivar), BindingFlags.Public | BindingFlags.Instance));

        var mEjecutar = typeof(GaranteCredito).GetMethod(nameof(GaranteCredito.Ejecutar), BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.NotNull(mEjecutar);
        Assert.True(mEjecutar.IsAssembly);
    }

    [Fact]
    public void Rol_PermisosDuplicadosPorMayusculas_SeUnificanSinDuplicados()
    {
        var r = Rol.Crear("Oficial", ["clientes.crear", "CLIENTES.CREAR", "Clientes.Crear"]);
        Assert.Single(r.Permisos);
        Assert.True(r.TienePermiso("CLIENTES.CREAR"));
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
    public void CalculadoraCredito_TablaFrancesaMontoPequeno_CapitalCuotaNoSeVuelveNegativo()
    {
        var tabla = CalculadoraCredito.TablaFrancesa(1m, 0m, 36);

        Assert.Equal(36, tabla.Count);
        Assert.Equal(1m, tabla.Sum(c => c.Capital));
        Assert.All(tabla, c => Assert.True(c.Capital >= 0));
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
    public void Movimientos_FechaValorPorDefecto_UsaFechaLocalNoUtc()
    {
        var localHoy = DateOnly.FromDateTime(DateTime.Now);

        var movCaja = new MovimientoCaja(TipoMovimientoCaja.Entrada, 10m, "cajero");
        Assert.Equal(localHoy, movCaja.FechaValor);

        var movAhorro = new MovimientoAhorro(TipoMovimientoAhorro.Deposito, 10m, "cajero");
        Assert.Equal(localHoy, movAhorro.FechaValor);

        var movAporte = new MovimientoAporte(TipoMovimientoAporte.Compra, 1, 10m, "cajero");
        Assert.Equal(localHoy, movAporte.FechaValor);

        var abonoCargo = new AbonoCargo(TipoAbonoCargo.Pago, 5m, MedioId, "cajero");
        Assert.Equal(localHoy, abonoCargo.FechaValor);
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
        Assert.True(c.Cuotas.Count > 12);
    }

    [Fact]
    public void Asientos_MismoHechoEconomico_CompartenGrupoTransaccion()
    {
        var grupo = Guid.CreateVersion7();
        var a1 = AsientoContable.Crear(1, TipoAsiento.Diario, F0, "Interés", grupoTransaccionId: grupo);
        var a2 = AsientoContable.Crear(2, TipoAsiento.Diario, F0, "Retención", grupoTransaccionId: grupo);
        var a3 = AsientoContable.Crear(3, TipoAsiento.Diario, F0, "Otro");

        Assert.Equal(grupo, a1.GrupoTransaccionId);
        Assert.Equal(a1.GrupoTransaccionId, a2.GrupoTransaccionId);
        Assert.NotEqual(a1.GrupoTransaccionId, a3.GrupoTransaccionId);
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
}
