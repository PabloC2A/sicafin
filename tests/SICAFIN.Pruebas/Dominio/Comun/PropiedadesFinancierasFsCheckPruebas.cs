using FsCheck.Xunit;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Dominio.Cobranza;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Productos;

namespace SICAFIN.Pruebas.Dominio.Comun;

/// <summary>
/// Pruebas basadas en propiedades (FsCheck) sobre invariantes aritméticos, temporales
/// y financieros (amortización, imputación y precancelación) del núcleo de SICAFIN.
/// </summary>
[Trait("Categoria", "Dominio")]
public sealed class PropiedadesFinancierasFsCheckPruebas
{
    [Property(MaxTest = 100)]
    public bool Dinero_SumaEsConmutativaYRestaEsInversa(int aRaw, int bRaw)
    {
        var a = Dinero.DeCentavos(Math.Abs((long)aRaw));
        var b = Dinero.DeCentavos(Math.Abs((long)bRaw));

        var ab = a + b;
        var ba = b + a;
        return ab == ba && (ab - b) == a;
    }

    [Property(MaxTest = 100)]
    public bool PorcentajeProvision_DentroDeRango_CalculaProvisionNoNegativaYAcotada(int baseRaw, int pctRaw)
    {
        var saldo = Dinero.DeCentavos(Math.Abs((long)baseRaw));
        var cienMillonesimas = Math.Abs((long)pctRaw) % (PorcentajeProvision.CienPorCiento + 1L);
        var pct = PorcentajeProvision.Crear(cienMillonesimas);
        if (pct.EsFallo)
        {
            return false;
        }

        var provision = pct.Valor.AplicarA(saldo);
        return provision.Centavos >= 0 && provision.Centavos <= saldo.Centavos;
    }

    [Property(MaxTest = 100)]
    public bool PorcentajeProvision_FueraDeRango_SiempreRechaza(int deltaPositivo)
    {
        var exceso = PorcentajeProvision.CienPorCiento + 1L + Math.Abs((long)deltaPositivo);
        var negativo = -1L - Math.Abs((long)deltaPositivo);

        return PorcentajeProvision.Crear(exceso).EsFallo
            && PorcentajeProvision.Crear(negativo).EsFallo;
    }

    [Property(MaxTest = 100)]
    public bool RelojNegocio_Entre00y04Utc_CorrespondeAlDiaAnteriorEnEcuador(byte horaRaw, byte minutoRaw)
    {
        var hora = horaRaw % 5; // 00:00..04:59 UTC -> 19:00..23:59 del día anterior en UTC-5
        var minuto = minutoRaw % 60;
        var instanteUtc = new DateTimeOffset(2026, 6, 15, hora, minuto, 0, TimeSpan.Zero);

        var fechaEcuador = RelojNegocio.FechaDesdeUtc(instanteUtc);
        return fechaEcuador == new DateOnly(2026, 6, 14);
    }

    [Property(MaxTest = 60)]
    public bool TablaAmortizacion_FrancesYAlleman_SumaCapitalExactoYSaldoFinalCero(
        ushort montoDolaresRaw,
        byte cuotasRaw,
        byte tasaPctRaw,
        bool usarAleman)
    {
        var montoCentavos = (Math.Max(100, (int)montoDolaresRaw) * 100L);
        var numeroCuotas = Math.Clamp((cuotasRaw % 36) + 1, 2, 36);
        var tasaMillonesimas = Math.Clamp((tasaPctRaw % 25) + 5, 5, 25) * 10_000L;
        var metodo = usarAleman ? MetodoAmortizacion.Aleman : MetodoAmortizacion.Frances;

        var fab = FabricaMetodoAmortizacion.Crear(metodo);
        if (fab.EsFallo)
        {
            return false;
        }

        var res = fab.Valor.GenerarTabla(
            Guid.CreateVersion7(),
            Dinero.DeCentavos(montoCentavos),
            numeroCuotas,
            Tasa.DeMillonesimas(tasaMillonesimas),
            baseDiasAnio: 360,
            fechaConcesion: new DateOnly(2026, 1, 15),
            fechaPrimerVencimiento: new DateOnly(2026, 2, 15));

        if (res.EsFallo)
        {
            return false;
        }

        var cuotas = res.Valor.Cuotas;
        var sumaCapital = cuotas.Sum(static c => c.Capital.Centavos);
        return cuotas.Count == numeroCuotas
            && sumaCapital == montoCentavos
            && cuotas[^1].SaldoCapitalDespues.Centavos == 0L
            && cuotas.All(static c => c.Capital.Centavos > 0 && c.Interes.Centavos >= 0);
    }

    [Property(MaxTest = 40)]
    public bool PrecancelacionParcial_MetodoAleman_ConservaAmortizacionConstanteYSinPenalidad(
        ushort montoDolaresRaw,
        byte cuotasRaw,
        byte porcentajeAbonoRaw)
    {
        var montoCentavos = Math.Max(500, (int)montoDolaresRaw) * 100L;
        var numeroCuotas = Math.Clamp((cuotasRaw % 18) + 6, 6, 24);
        var abonoPct = Math.Clamp((porcentajeAbonoRaw % 50) + 15, 15, 60);
        var abonoCentavos = (montoCentavos * abonoPct) / 100L;
        var creditoId = Guid.CreateVersion7();
        var fechaConcesion = new DateOnly(2026, 1, 15);
        var tasa = Tasa.DeMillonesimas(160_000L);

        var fab = FabricaMetodoAmortizacion.Crear(MetodoAmortizacion.Aleman);
        if (fab.EsFallo)
        {
            return false;
        }

        var tabla = fab.Valor.GenerarTabla(
            creditoId,
            Dinero.DeCentavos(montoCentavos),
            numeroCuotas,
            tasa,
            baseDiasAnio: 360,
            fechaConcesion: fechaConcesion,
            fechaPrimerVencimiento: new DateOnly(2026, 2, 15));
        if (tabla.EsFallo)
        {
            return false;
        }

        var titulo = TituloCredito.Reconstruir(
            Guid.CreateVersion7(),
            creditoId,
            TipoTituloCredito.Pagare,
            "PAG-FS-001",
            fechaConcesion,
            "BOVEDA",
            archivoId: null,
            fechaDevolucion: null);

        var credito = SICAFIN.Dominio.Credito.Credito.Reconstruir(
            creditoId,
            "CRE-FS-001",
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Dinero.DeCentavos(montoCentavos),
            numeroCuotas,
            "MENSUAL",
            TipoOrigenCredito.Nueva,
            financiamientoId: null,
            "PROPIA",
            "NORMAL",
            "NA",
            "COMERCIO",
            "VENTAS",
            "PAR-01",
            causalVinculacion: null,
            "GQ",
            fechaConcesion,
            tabla.Valor.Cuotas[^1].Vencimiento,
            tasa,
            tabla.Valor.TasaEfectivaAnual,
            fechaDesembolso: fechaConcesion,
            tasaMaximaAplicada: Tasa.DeMillonesimas(300_000L),
            interesDevengado: Dinero.Cero,
            interesEnSuspenso: Dinero.Cero,
            saldoCapital: Dinero.DeCentavos(montoCentavos),
            capitalVencido: Dinero.Cero,
            diasMora: 0,
            EstadoCarteraCredito.PorVencer,
            EstadoCredito.Vigente,
            titulo,
            tabla.Valor.Cuotas,
            []);

        var calc = CancelacionAnticipada.Calcular(
            credito,
            fechaCorte: new DateOnly(2026, 1, 20),
            total: false,
            recalculo: TipoRecalculoPrecancelacion.ReduceCuota,
            abonoCapitalSolicitado: Dinero.DeCentavos(abonoCentavos),
            cargosMoraVigentes: [],
            baseDiasAnio: 360);

        if (calc.EsFallo)
        {
            return false;
        }

        var activas = calc.Valor.CuotasActualizadas.Where(static c => c.Estado == EstadoCuotaCredito.Pendiente).ToArray();
        if (activas.Length < 3)
        {
            return false;
        }

        var capBase = activas[0].Capital.Centavos;
        var constante = true;
        for (var i = 1; i < activas.Length - 1; i++)
        {
            if (Math.Abs(activas[i].Capital.Centavos - capBase) > 1L)
            {
                constante = false;
                break;
            }
        }

        return calc.Valor.Penalidad == Dinero.Cero
            && activas.Sum(static c => c.Capital.Centavos) == (montoCentavos - abonoCentavos)
            && constante;
    }
}
