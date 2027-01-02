using System.Numerics;
using FsCheck.Xunit;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Aportaciones;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Fondos;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Dominio.Productos;
using SICAFIN.Dominio.Recaudacion;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Dominio.Reportes;
using SICAFIN.Dominio.RiesgoCrediticio;
using SICAFIN.Dominio.Tesoreria;

namespace SICAFIN.Pruebas.Dominio.Comun;

[Trait("Categoria", "Dominio")]
public sealed class PropiedadesIntegridadPruebas
{
    private static readonly DateOnly Fecha = new(2026, 11, 16);

    [Property(MaxTest = 400)]
    public bool NominalQuedaEntreFronterasExactasDeRedondeo(int semilla, byte frecuencia)
    {
        int[] frecuencias = [1, 2, 4, 12, 24, 52, 360, 365, 366];
        var periodos = frecuencias[frecuencia % frecuencias.Length];
        var efectiva = (long)((unchecked((uint)semilla) * 2654435761UL) % (Tasa.MaximoMillonesimas + 1UL));
        var nominal = Tasa.DeMillonesimas(efectiva).ATasaNominalAnual(periodos).Valor.Millonesimas;

        // Oráculo racional independiente de las potencias decimales del dominio.
        BigInteger denominador = 2_000_000L * periodos;
        var objetivo = (1_000_000 + efectiva) * BigInteger.Pow(denominador, periodos);
        BigInteger Frontera(int lado) =>
            1_000_000 * BigInteger.Pow(denominador + (2 * nominal) + lado, periodos);
        return Frontera(-1) <= objetivo && objetivo < Frontera(1);
    }

    [Property(MaxTest = 300)]
    public bool IndicadoresSonInvariantesAlOrdenYLaParticion(ushort a, ushort b, ushort c, ushort d)
    {
        var uno = new CorteIndicadorCartera(a, b, c, d);
        var dos = new CorteIndicadorCartera(c, d, a, b);
        var total = new CorteIndicadorCartera(a + c, b + d, a + c, b + d);
        var esperado = RevisionCartera.CalcularIndicadores([total]);
        return esperado == RevisionCartera.CalcularIndicadores([uno, dos])
            && esperado == RevisionCartera.CalcularIndicadores([dos, uno]);
    }

    [Property(MaxTest = 250)]
    public bool UnaVersionAjenaNuncaModificaElDiario(ushort centavos)
    {
        var id = Guid.CreateVersion7();
        var producto = Guid.CreateVersion7();
        var version = Guid.CreateVersion7();
        var cuenta = CuentaAhorro.Reconstruir(id, Guid.CreateVersion7(), "001", "V", "DA", Fecha, Monto(100),
            default, default, default, null, EstadoCuentaAhorro.Activa, null, null, producto,
            versionProductoId: version);
        var ajena = Guid.CreateVersion7();
        var monto = Monto(1L + centavos);
        var deposito = cuenta.Depositar(Guid.CreateVersion7(), Guid.CreateVersion7(), ajena, monto, Fecha);
        var retiro = cuenta.Retirar(Guid.CreateVersion7(), Guid.CreateVersion7(), ajena, Monto(1), Fecha,
            cuenta.SaldoDisponible, Dinero.Cero);

        return deposito.EsFallo && retiro.EsFallo && cuenta.SaldoContable == Monto(100)
            && cuenta.Movimientos.Count == 0 && cuenta.UltimaSecuenciaMovimiento == 0;
    }

    [Property(MaxTest = 300)]
    public bool AhorroSigueModeloDeSaldosYDiario(byte[] pasos)
    {
        var id = Guid.CreateVersion7();
        var componente = Guid.CreateVersion7();
        var cuenta = CuentaAhorro.Reconstruir(id, Guid.CreateVersion7(), "001", "V", "DA", Fecha, Monto(100),
            default, default, default, null, EstadoCuentaAhorro.Activa, null, null,
            productoId: Guid.CreateVersion7(), versionProductoId: componente);
        long saldo = 100, retenido = 0;
        var secuencia = 0;
        foreach (var paso in pasos)
        {
            var importe = 1 + (paso / 4);
            var disponible = saldo - retenido;
            switch (paso % 4)
            {
                case 0:
                    var deposito = cuenta.Depositar(Guid.CreateVersion7(), Guid.CreateVersion7(), componente, Monto(importe), Fecha);
                    if (deposito.EsFallo)
                    {
                        return false;
                    }
                    saldo += importe;
                    secuencia++;
                    break;
                case 1:
                    var retiro = cuenta.Retirar(Guid.CreateVersion7(), Guid.CreateVersion7(), componente, Monto(importe), Fecha, Monto(saldo), default);
                    if (retiro.EsExito != (importe <= disponible))
                    {
                        return false;
                    }
                    if (retiro.EsExito)
                    {
                        saldo -= importe;
                        secuencia++;
                    }

                    break;
                case 2:
                    var bloqueo = cuenta.Bloquear(Monto(importe), Monto(saldo));
                    if (bloqueo.EsFallo || bloqueo.Valor.LimitadoAlDisponible != (importe > disponible))
                    {
                        return false;
                    }
                    retenido += Math.Min(importe, disponible);
                    break;
                default:
                    var liberar = cuenta.Liberar(Monto(importe));
                    if (liberar.EsExito != (importe <= retenido))
                    {
                        return false;
                    }
                    if (liberar.EsExito)
                    {
                        retenido -= importe;
                    }
                    break;
            }

            if (cuenta.SaldoContable != Monto(saldo) || cuenta.SaldoBloqueado != Monto(retenido)
                || cuenta.SaldoDisponible != Monto(saldo - retenido) || cuenta.Contrato?.VersionProductoId != componente
                || cuenta.UltimaSecuenciaMovimiento != secuencia || cuenta.Movimientos.Count != secuencia
                || (secuencia > 0 && cuenta.Movimientos[^1].SecuenciaMovimiento != secuencia))
            {
                return false;
            }
        }

        return true;
    }

    [Property(MaxTest = 250)]
    public bool ConciliarConservaLaDiferenciaAlDividirYPermutar(ushort x, ushort y, ushort libro)
    {
        var cuenta = CuentaInstitucional.Crear(Guid.CreateVersion7(), "001", "AHORROS", "A", Guid.CreateVersion7()).Valor;
        var tx = Guid.CreateVersion7();
        MovimientoBancario Deposito(int valor) => cuenta.RegistrarMovimiento("DEPOSITO", Fecha, Monto(valor), transaccionId: tx).Valor;
        var a = Deposito(x + 1);
        var b = Deposito(y + 1);
        var linea = new MovimientoContableCuenta(Guid.CreateVersion7(), tx, Fecha, Monto(libro + 1), default, null, "D");
        var diferencia = Math.Abs(x + y + 1 - libro);
        bool Coincide(params MovimientoBancario[] movimientos)
        {
            var partidas = CuentaInstitucional.CalcularPartidasConciliatorias(movimientos, [linea]);
            return diferencia == 0 ? partidas.Count == 0 : partidas.Count == 1 && partidas[0].Valor == Monto(diferencia);
        }

        return Coincide(a, b) && Coincide(b, a) && Coincide(Deposito(x + y + 2));
    }

    [Fact]
    public void ManualRechazaCriteriosAjenosYDuplicados()
    {
        var version = Guid.CreateVersion7();
        var nivel = NivelAprobacion.Crear(Guid.CreateVersion7(), version, default, null, NivelRiesgoAprobacion.Bajo,
            Guid.CreateVersion7(), 1, DateTimeOffset.UnixEpoch).Valor;
        CriterioTasa Criterio(Guid id) => CriterioTasa.Rehidratar(Guid.CreateVersion7(), Guid.CreateVersion7(), id,
            0, null, 0, null, "GQ", "PRODUCCION", 100_000, DateTimeOffset.UnixEpoch);
        Resultado<VersionManualCredito> Crear(params CriterioTasa[] criterios) => VersionManualCredito.Crear(
            version, Guid.CreateVersion7(), 1, Guid.CreateVersion7(), Fecha, [nivel], criteriosTasa: criterios);

        var propio = Criterio(version);
        Assert.True(Crear(Criterio(Guid.CreateVersion7())).EsFallo);
        Assert.True(Crear(propio, propio).EsFallo);
        Assert.Same(propio, Assert.Single(Crear(propio).Valor.CriteriosTasa));
    }

    [Fact]
    public void SegmentoNoHeredaTasasDeOtroSegmentoNiAceptaTasasNegativas()
    {
        var id = Guid.CreateVersion7();
        var tasa = TasaMaxima.Crear(Guid.CreateVersion7(), id, Guid.CreateVersion7(), Tasa.DePorcentaje(5),
            Fecha, null, DateTimeOffset.UnixEpoch).Valor;
        Assert.True(SegmentoCredito.Crear(Guid.CreateVersion7(), "001", "Prueba", [tasa]).EsFallo);
        var segmento = SegmentoCredito.Crear(id, "001", "Prueba", [tasa]).Valor;
        Assert.True(segmento.VerificarTasaPermitida(Tasa.DeMillonesimas(-1), Fecha).EsFallo);
        Assert.True(segmento.FijarTasaMaxima(tasa.TasaMaximaId, Tasa.DePorcentaje(2), Fecha.AddDays(1),
            Guid.CreateVersion7(), DateTimeOffset.UnixEpoch).EsFallo);
        Assert.Null(Assert.Single(segmento.TasasMaximas).VigenteHasta);
    }

    [Fact]
    public void RechazarMovimientoAnteriorALaAperturaConservaElDiario()
    {
        var id = Guid.CreateVersion7();
        var componente = Guid.CreateVersion7();
        var cuenta = CuentaAhorro.Reconstruir(id, Guid.CreateVersion7(), "001", "V", "DA", Fecha, Monto(100),
            default, default, default, null, EstadoCuentaAhorro.Activa, null, null,
            productoId: Guid.CreateVersion7(), versionProductoId: componente);
        var anterior = Fecha.AddDays(-1);
        Assert.True(cuenta.Depositar(Guid.CreateVersion7(), Guid.CreateVersion7(), componente, Monto(10), anterior).EsFallo);
        Assert.True(cuenta.Retirar(Guid.CreateVersion7(), Guid.CreateVersion7(), componente, Monto(10), anterior, Monto(100), default).EsFallo);
        Assert.True(cuenta.Inactivar(Fecha, int.MaxValue).EsFallo);
        Assert.Equal(Monto(100), cuenta.SaldoContable);
        Assert.Equal(componente, cuenta.Contrato!.VersionProductoId);
        Assert.Empty(cuenta.Movimientos);
    }

    [Fact]
    public void CapacitacionNoComparteLaColeccionDelRepositorio()
    {
        var asistentes = new List<AsistenciaCapacitacion>();
        var capacitacion = CapacitacionPla.Reconstruir(Guid.CreateVersion7(), Guid.CreateVersion7(), "Riesgo", Fecha, 2, asistentes);
        asistentes.Add(AsistenciaCapacitacion.Reconstruir(capacitacion.CapacitacionId, Guid.CreateVersion7(), true));
        Assert.Empty(capacitacion.Asistentes);
    }

    [Fact]
    public void FabricasRechazanEstadosQueNoSePuedenSerializar()
    {
        Assert.True(Feriado.Crear(Guid.CreateVersion7(), Fecha, "Feriado", (AmbitoFeriado)99, Fecha).EsFallo);
        Assert.True(ObligacionReporte.Crear(Guid.CreateVersion7(), Guid.CreateVersion7(), null, "B11",
            (PeriodicidadReporte)99, 5, 0, FormatoReporte.Xml).EsFallo);
        Assert.True(ObligacionReporte.Crear(Guid.CreateVersion7(), Guid.CreateVersion7(), null, "B11",
            PeriodicidadReporte.Mensual, 5, 0, (FormatoReporte)99).EsFallo);
    }

    [Fact]
    public void AportacionPatrimonial_ConservaCapitalSinFraccionesYTransferenciaSinDobleTitularidad()
    {
        var cond = CondicionesAportacion.Crear(
            Guid.CreateVersion7(), Guid.CreateVersion7(), 1, "APO-CAP", true,
            Dinero.DeDolares(20m), Dinero.DeDolares(24m), "MENSUAL",
            permiteTransferencia: true, permiteAplicacionCredito: true).Valor;

        var socio1 = Guid.CreateVersion7();
        var socio2 = Guid.CreateVersion7();
        var cuenta = CuentaAportaciones.Abrir(Guid.CreateVersion7(), socio1, cond, "APO-000001", Fecha).Valor;

        // 5 aportes mensuales de $24 con certificado nominal $20 => 6 certificados completos y $0 remanente ($120 exactos).
        long corr = 1;
        var todosCerts = new List<CertificadoAportacion>();
        for (var mes = 0; mes < 5; mes++)
        {
            var res = cuenta.RegistrarAportacion(
                Guid.CreateVersion7(), Guid.CreateVersion7(), cond, Dinero.DeDolares(24m), Fecha.AddDays(mes), corr);
            Assert.True(res.EsExito);
            corr += res.Valor.CertificadosEmitidos.Count;
            todosCerts.AddRange(res.Valor.CertificadosEmitidos);
            Assert.Equal(cuenta.CapitalAportado.Centavos,
                cuenta.CertificadosEmitidos * cond.ValorNominalCertificado.Centavos + cuenta.RemanentePendiente.Centavos);
        }

        Assert.Equal(12_000L, cuenta.CapitalAportado.Centavos);
        Assert.Equal(6, cuenta.CertificadosEmitidos);
        Assert.Equal(0L, cuenta.RemanentePendiente.Centavos);
        Assert.Equal(6, todosCerts.Count);

        // Transferencia nominativa: el título original pasa a TRANSFERIDO y no puede volver a transferirse.
        var certOriginal = todosCerts[0];
        var transf = certOriginal.TransferirA(
            Guid.CreateVersion7(), Guid.CreateVersion7(), socio2, Guid.CreateVersion7(), "CERT-00000099", Fecha.AddDays(10));
        Assert.True(transf.EsExito);
        Assert.Equal(EstadoCertificadoAportacion.Transferido, certOriginal.Estado);
        Assert.Equal(EstadoCertificadoAportacion.Vigente, transf.Valor.Estado);
        Assert.Equal(socio2, transf.Valor.SocioTitularId);
        Assert.True(certOriginal.TransferirA(
            Guid.CreateVersion7(), Guid.CreateVersion7(), socio2, Guid.CreateVersion7(), "CERT-00000100", Fecha.AddDays(11)).EsFallo);
    }

    [Property(MaxTest = 100)]
    public bool AportacionPatrimonial_CualquierNominalYAporteConservaElCapitalAlCentavo(ushort nominalCtvs, ushort a1, ushort a2, ushort a3)
    {
        var nom = (long)(nominalCtvs % 50_000 + 100);
        var cond = CondicionesAportacion.Crear(
            Guid.CreateVersion7(), Guid.CreateVersion7(), 1, "APO-PROP", true, Dinero.DeCentavos(nom)).Valor;
        var cuenta = CuentaAportaciones.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), cond, "APO-PROP", Fecha).Valor;
        long total = 0;
        long corr = 1;
        foreach (var aporte in new[] { a1 % 20_000 + 1, a2 % 20_000 + 1, a3 % 20_000 + 1 })
        {
            var r = cuenta.RegistrarAportacion(Guid.CreateVersion7(), Guid.CreateVersion7(), cond, Dinero.DeCentavos(aporte), Fecha, corr);
            if (r.EsFallo)
            {
                return false;
            }

            total += aporte;
            corr += r.Valor.CertificadosEmitidos.Count;
        }

        return cuenta.CapitalAportado.Centavos == total
            && cuenta.RemanentePendiente.Centavos >= 0
            && cuenta.RemanentePendiente.Centavos < nom
            && cuenta.CertificadosEmitidos * nom + cuenta.RemanentePendiente.Centavos == total;
    }

    [Fact]
    public void FondoInstitucional_SeparaModalidadFinanciamientoYBloqueaDoblePagoDeEvento()
    {
        var fondoId = Guid.CreateVersion7();
        var fondo = FondoInstitucional.Crear(fondoId, "FON-MORT", "Fondo mortuorio").Valor;
        var polMixta = PoliticaFondo.Crear(
            Guid.CreateVersion7(), fondoId, 1, ModalidadFinanciamientoFondo.Mixto,
            Dinero.DeDolares(1m), "MENSUAL", devolutivo: false).Valor;
        var polSoloProv = PoliticaFondo.Crear(
            Guid.CreateVersion7(), fondoId, 2, ModalidadFinanciamientoFondo.ProvisionInstitucional).Valor;

        var socio = Guid.CreateVersion7();
        Assert.True(fondo.RegistrarContribucion(Guid.CreateVersion7(), Guid.CreateVersion7(), socio, polSoloProv, Dinero.DeDolares(1m), Fecha).EsFallo);
        Assert.True(fondo.RegistrarContribucion(Guid.CreateVersion7(), Guid.CreateVersion7(), socio, polMixta, Dinero.DeDolares(1m), Fecha).EsExito);
        Assert.True(fondo.RegistrarProvision(Guid.CreateVersion7(), Guid.CreateVersion7(), polMixta, Dinero.DeDolares(1000m), Fecha).EsExito);
        Assert.Equal(100_100L, fondo.SaldoDisponible.Centavos);

        // Pago de beneficio único por evento; un segundo pago con la misma clave de evento es rechazado.
        var pago1 = fondo.PagarBeneficio(Guid.CreateVersion7(), Guid.CreateVersion7(), socio, "FALLECIMIENTO-SOCIO-001", Dinero.DeDolares(1000m), Fecha);
        Assert.True(pago1.EsExito);
        Assert.Equal(100L, fondo.SaldoDisponible.Centavos);
        var pagoDuplicado = fondo.PagarBeneficio(Guid.CreateVersion7(), Guid.CreateVersion7(), socio, "FALLECIMIENTO-SOCIO-001", Dinero.DeDolares(1m), Fecha);
        Assert.True(pagoDuplicado.EsFallo);
        Assert.Equal("E-FON-EVENTO-DUPLICADO", pagoDuplicado.Error.Codigo);
    }

    [Fact]
    public void PoliticaCuotaCompuesta_SoportaDistintasInstitucionesYPagosParcialesSinHardcoding()
    {
        // Configuración tipo caja piloto: $50 = $25 ahorro + $24 aportación + $1 fondo.
        var polPiloto = PoliticaCuotaCompuesta.Crear(
            Guid.CreateVersion7(), "CUOTA-PILOTO", 1, Dinero.DeDolares(50m),
            [
                new ReglaDistribucionCuota(1, TipoDestinoRecaudacion.Ahorro, ModoReglaCuota.ValorFijo, Dinero.DeDolares(25m)),
                new ReglaDistribucionCuota(2, TipoDestinoRecaudacion.AportacionPatrimonial, ModoReglaCuota.ValorFijo, Dinero.DeDolares(24m)),
                new ReglaDistribucionCuota(3, TipoDestinoRecaudacion.FondoInstitucional, ModoReglaCuota.ValorFijo, Dinero.DeDolares(1m)),
            ]).Valor;

        var completo = polPiloto.Distribuir(Dinero.DeDolares(50m));
        Assert.True(completo.EsExito);
        Assert.Equal(3, completo.Valor.Count);
        Assert.Equal(2_500L, completo.Valor[0].Monto.Centavos);
        Assert.Equal(2_400L, completo.Valor[1].Monto.Centavos);
        Assert.Equal(100L, completo.Valor[2].Monto.Centavos);

        // Pago parcial ($30) respeta prioridad: $25 ahorro + $5 aportación.
        var parcial = polPiloto.Distribuir(Dinero.DeDolares(30m));
        Assert.True(parcial.EsExito);
        Assert.Equal(2, parcial.Valor.Count);
        Assert.Equal(2_500L, parcial.Valor[0].Monto.Centavos);
        Assert.Equal(500L, parcial.Valor[1].Monto.Centavos);

        // Otra institución diferente ($100 = 70% ahorro + remanente aportación) sin tocar código.
        var polOtraCaja = PoliticaCuotaCompuesta.Crear(
            Guid.CreateVersion7(), "CUOTA-OTRA", 1, Dinero.DeDolares(100m),
            [
                new ReglaDistribucionCuota(1, TipoDestinoRecaudacion.Ahorro, ModoReglaCuota.Porcentaje, PorcentajeMillonesimas: 70_000_000L),
                new ReglaDistribucionCuota(2, TipoDestinoRecaudacion.AportacionPatrimonial, ModoReglaCuota.Remanente),
            ]).Valor;

        var otra = polOtraCaja.Distribuir(Dinero.DeDolares(100m));
        Assert.True(otra.EsExito);
        Assert.Equal(7_000L, otra.Valor[0].Monto.Centavos);
        Assert.Equal(3_000L, otra.Valor[1].Monto.Centavos);
    }

    [Property(MaxTest = 100)]
    public bool PoliticaCuotaCompuesta_SiempreConservaElTotalRecaudadoAlCentavo(ushort montoCtvs, ushort fijoCtvs)
    {
        var monto = (long)(montoCtvs % 50_000 + 1);
        var fijo = (long)(fijoCtvs % 10_000 + 1);
        var pol = PoliticaCuotaCompuesta.Crear(
            Guid.CreateVersion7(), "PROP-REC", 1, Dinero.DeCentavos(monto),
            [
                new ReglaDistribucionCuota(1, TipoDestinoRecaudacion.AportacionPatrimonial, ModoReglaCuota.ValorFijo, Dinero.DeCentavos(fijo)),
                new ReglaDistribucionCuota(2, TipoDestinoRecaudacion.Ahorro, ModoReglaCuota.Remanente),
            ]).Valor;

        var res = pol.Distribuir(Dinero.DeCentavos(monto));
        return res.EsExito && res.Valor.Sum(static a => a.Monto.Centavos) == monto;
    }

    private static Dinero Monto(long valor) => Dinero.DeCentavos(valor);
}
