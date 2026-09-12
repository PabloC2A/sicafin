using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;

namespace SICAFIN.Application.Reporting;

/// <summary>
/// Puerto de reportería SEPS (PDF/Excel). La UI depende de esta
/// abstracción; Infrastructure.Reporting la implementa.
/// </summary>
public interface IServicioReportes
{
    byte[] LibroDiarioPdf(IReadOnlyList<LineaDiarioDto> lineas, string titulo);
    byte[] BalancePdf(IReadOnlyList<BalanceLineaDto> lineas, string titulo);
    byte[] CarteraVencidaPdf(IReadOnlyList<FilaCarteraDto> filas, string titulo);
    byte[] LibroExcel(IReadOnlyList<LineaDiarioDto> lineas);
    byte[] BalanceExcel(IReadOnlyList<BalanceLineaDto> lineas);
    byte[] TablaAmortizacionPdf(CreditoDto credito);
}
