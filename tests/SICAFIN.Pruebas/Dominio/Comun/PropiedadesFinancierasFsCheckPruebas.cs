using FsCheck.Xunit;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Pruebas.Dominio.Comun;

/// <summary>
/// Pruebas basadas en propiedades (FsCheck) sobre invariantes aritméticos y temporales
/// del núcleo financiero de SICAFIN.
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
}
