using System.Linq;
using System.Globalization;
namespace SICAFIN.Desktop.ViewModels.Socios;
public sealed partial class SocioFichaViewModel
{
    public bool SinDirecciones => Detalle?.Direcciones.Count == 0 && !MostrarDomicilioAnterior;
    public bool SinFamiliares => Detalle?.Familiares.Count == 0;
    public bool SinIdentificadores => Detalle?.Identificadores.Count == 0;
    public string ResumenCreditos => Ocupado ? "…" : !string.IsNullOrWhiteSpace(ErrorCreditos) ? "No disponible" : CreditosSocio.Count(c => c.EstaActivo).ToString(CultureInfo.CurrentCulture);
    public string ResumenUltimoCredito => Ocupado ? "…" : !string.IsNullOrWhiteSpace(ErrorCreditos) ? "No disponible" : "$ " + (CreditosSocio.Where(c => c.FechaDesembolso.HasValue).OrderByDescending(c => c.FechaDesembolso).FirstOrDefault()?.MontoAprobado ?? 0m).ToString("N2", CultureInfo.CurrentCulture);
    public string ResumenAhorros => Ocupado ? "…" : !string.IsNullOrWhiteSpace(ErrorCuentas) ? "No disponible" : "$ " + CuentasAhorro.Where(c => c.EstaActiva).Sum(c => c.Saldo).ToString("N2", CultureInfo.CurrentCulture);
    public string ResumenAportes => Ocupado ? "…" : !string.IsNullOrWhiteSpace(ErrorCuentas) ? "No disponible" : "$ " + CuentasAporte.Where(c => c.EstaActiva).Sum(c => c.Total).ToString("N2", CultureInfo.CurrentCulture);
}
