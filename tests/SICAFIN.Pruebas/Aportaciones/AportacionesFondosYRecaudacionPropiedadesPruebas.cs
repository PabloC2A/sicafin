using FsCheck.Xunit;
using SICAFIN.Dominio.Aportaciones;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Fondos;
using SICAFIN.Dominio.Recaudacion;

namespace SICAFIN.Pruebas.Aportaciones;

/// <summary>
/// Pruebas generativas basadas en propiedades (FsCheck) sobre invariantes matemáticos y
/// de conservación al centavo en Aportaciones Patrimoniales, Fondos Institucionales y
/// Recaudación Compuesta.
/// </summary>
[Trait("Categoria", "Dominio")]
public sealed class AportacionesFondosYRecaudacionPropiedadesPruebas
{
    private static readonly DateOnly FechaBase = new(2026, 1, 15);

    [Property(MaxTest = 150)]
    public bool CuentaAportaciones_SecuenciaArbitraria_ConservaCapitalCertificadosYRemanente(
        ushort valorNominalRaw,
        ushort[] aportesRaw)
    {
        var valorNominalCentavos = 100L + (valorNominalRaw % 50_000L);
        var productoId = Guid.CreateVersion7();
        var versionId = Guid.CreateVersion7();
        var condicionesRes = CondicionesAportacion.Crear(
            versionId,
            productoId,
            numeroVersion: 1,
            codigo: "PROP",
            activo: true,
            valorNominalCertificado: Dinero.DeCentavos(valorNominalCentavos),
            aportePeriodico: null,
            periodicidad: null,
            permiteTransferencia: true,
            permiteAplicacionCredito: true);
        if (condicionesRes.EsFallo)
        {
            return false;
        }

        var cuentaRes = CuentaAportaciones.Abrir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            condicionesRes.Valor,
            "APO-PROP-001",
            FechaBase);
        if (cuentaRes.EsFallo)
        {
            return false;
        }

        var cuenta = cuentaRes.Valor;
        var condiciones = condicionesRes.Valor;
        long capitalEsperado = 0;
        var totalCertificadosEmitidos = 0;
        long correlativo = 1;

        var pasos = (aportesRaw ?? []).Take(25).ToArray();
        foreach (var raw in pasos)
        {
            var montoCentavos = 1L + (raw % 100_000L);
            var res = cuenta.RegistrarAportacion(
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                condiciones,
                Dinero.DeCentavos(montoCentavos),
                FechaBase,
                correlativo);
            if (res.EsFallo)
            {
                return false;
            }

            capitalEsperado = checked(capitalEsperado + montoCentavos);
            totalCertificadosEmitidos += res.Valor.CertificadosEmitidos.Count;
            correlativo += res.Valor.CertificadosEmitidos.Count;

            // Invariante paso a paso: Capital == Certificados * Nominal + Remanente
            var reconstruido = checked((cuenta.CertificadosEmitidos * valorNominalCentavos) + cuenta.RemanentePendiente.Centavos);
            if (cuenta.CapitalAportado.Centavos != capitalEsperado
                || reconstruido != capitalEsperado
                || cuenta.RemanentePendiente.Centavos < 0
                || cuenta.RemanentePendiente.Centavos >= valorNominalCentavos
                || cuenta.CertificadosEmitidos != totalCertificadosEmitidos)
            {
                return false;
            }
        }

        return true;
    }

    [Property(MaxTest = 150)]
    public bool PoliticaCuotaCompuesta_ValorFijoPorcentajeYRemanente_ConservaExactamenteAlCentavo(
        ushort fijoRaw,
        ushort porcentajeRaw,
        int montoRecaudadoRaw)
    {
        var fijo = 1L + (fijoRaw % 50_000L);
        // Porcentaje entre 1% y 50% en millonésimas (1_000_000 .. 50_000_000)
        var pctMillonesimas = (1L + (porcentajeRaw % 50L)) * 1_000_000L;
        var montoRecaudado = 1L + (Math.Abs((long)montoRecaudadoRaw) % 5_000_000L);

        var fondoId = Guid.CreateVersion7();
        var politicaRes = PoliticaCuotaCompuesta.Crear(
            Guid.CreateVersion7(),
            "CUOTA_PROP",
            1,
            Dinero.DeCentavos(5_000),
            [
                new ReglaDistribucionCuota(1, TipoDestinoRecaudacion.AportacionPatrimonial, ModoReglaCuota.ValorFijo, Dinero.DeCentavos(fijo)),
                new ReglaDistribucionCuota(2, TipoDestinoRecaudacion.FondoInstitucional, ModoReglaCuota.Porcentaje, PorcentajeMillonesimas: pctMillonesimas, DestinoId: fondoId),
                new ReglaDistribucionCuota(3, TipoDestinoRecaudacion.Ahorro, ModoReglaCuota.Remanente),
            ]);
        if (politicaRes.EsFallo)
        {
            return false;
        }

        var dist = politicaRes.Valor.Distribuir(Dinero.DeCentavos(montoRecaudado));
        if (dist.EsFallo)
        {
            return false;
        }

        var suma = dist.Valor.Sum(static a => a.Monto.Centavos);
        return suma == montoRecaudado && dist.Valor.All(static a => a.Monto.Centavos > 0);
    }

    [Property(MaxTest = 150)]
    public bool PoliticaCuotaCompuesta_SinRemanente_RechazaTodoExcedenteSobreSumaFija(
        ushort fijo1Raw,
        ushort fijo2Raw,
        ushort excedenteRaw)
    {
        var fijo1 = 100L + (fijo1Raw % 10_000L);
        var fijo2 = 100L + (fijo2Raw % 10_000L);
        var excedente = 1L + (excedenteRaw % 5_000L);

        var politicaRes = PoliticaCuotaCompuesta.Crear(
            Guid.CreateVersion7(),
            "CUOTA_SIN_REM",
            1,
            Dinero.DeCentavos(fijo1 + fijo2),
            [
                new ReglaDistribucionCuota(1, TipoDestinoRecaudacion.AportacionPatrimonial, ModoReglaCuota.ValorFijo, Dinero.DeCentavos(fijo1)),
                new ReglaDistribucionCuota(2, TipoDestinoRecaudacion.Ahorro, ModoReglaCuota.ValorFijo, Dinero.DeCentavos(fijo2)),
            ]);
        if (politicaRes.EsFallo)
        {
            return false;
        }

        var exacto = politicaRes.Valor.Distribuir(Dinero.DeCentavos(fijo1 + fijo2));
        var conExcedente = politicaRes.Valor.Distribuir(Dinero.DeCentavos(fijo1 + fijo2 + excedente));
        return exacto.EsExito
            && conExcedente.EsFallo
            && conExcedente.Error.Codigo == "E-REC-EXCEDENTE-SIN-DESTINO";
    }

    [Property(MaxTest = 150)]
    public bool FondoInstitucional_SecuenciaIngresosYEgresos_NuncaQuedaNegativoYCuadraSaldo(
        ushort[] ingresosRaw,
        ushort[] egresosRaw)
    {
        var fondoId = Guid.CreateVersion7();
        var fondoRes = FondoInstitucional.Crear(fondoId, "FON_PROP", "Fondo Propiedad");
        var polRes = PoliticaFondo.Crear(
            Guid.CreateVersion7(),
            fondoId,
            1,
            ModalidadFinanciamientoFondo.Mixto,
            Dinero.DeCentavos(100),
            "MENSUAL",
            devolutivo: false,
            activa: true);
        if (fondoRes.EsFallo || polRes.EsFallo)
        {
            return false;
        }

        var fondo = fondoRes.Valor;
        var pol = polRes.Valor;
        long esperado = 0;

        foreach (var raw in (ingresosRaw ?? []).Take(20))
        {
            var monto = 1L + (raw % 20_000L);
            var res = fondo.RegistrarContribucion(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), pol, Dinero.DeCentavos(monto), FechaBase);
            if (res.EsFallo)
            {
                return false;
            }

            esperado += monto;
            if (fondo.SaldoDisponible.Centavos != esperado)
            {
                return false;
            }
        }

        var idx = 0;
        foreach (var raw in (egresosRaw ?? []).Take(20))
        {
            var monto = 1L + (raw % 25_000L);
            var clave = $"EVT-PROP-{idx++}";
            var res = fondo.PagarBeneficio(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), clave, Dinero.DeCentavos(monto), FechaBase);
            if (monto > esperado)
            {
                if (!res.EsFallo || res.Error.Codigo != "E-FON-SALDO-INSUFICIENTE")
                {
                    return false;
                }
            }
            else
            {
                if (res.EsFallo)
                {
                    return false;
                }

                esperado -= monto;
            }

            if (fondo.SaldoDisponible.Centavos < 0 || fondo.SaldoDisponible.Centavos != esperado)
            {
                return false;
            }
        }

        return true;
    }
}
