using System.Globalization;
using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Reporting;

namespace SICAFIN.Infrastructure.Reporting;

/// <summary>
/// Reportería de caja (SEPS): libro diario y balance en PDF/Excel, cartera
/// vencida y tabla de amortización en PDF. Métodos estáticos por reporte con
/// Builder (QuestPDF/ClosedXML); una sola pasada por datos (O(n), streaming a archivo).
/// </summary>
public sealed class ServicioReportes : IServicioReportes
{
    static ServicioReportes() => QuestPDF.Settings.License = LicenseType.Community;

    public byte[] LibroDiarioPdf(IReadOnlyList<LineaDiarioDto> lineas, string titulo)
    {
        return Document.Create(c =>
        {
            c.Page(p =>
            {
                p.Size(PageSizes.A4.Landscape());
                p.Margin(20);
                p.Header().Text(titulo).FontSize(14).Bold();
                p.Content().Table(t =>
                {
                    t.ColumnsDefinition(d =>
                    {
                        d.ConstantColumn(80); d.ConstantColumn(60);
                        d.RelativeColumn(3); d.ConstantColumn(90);
                        d.ConstantColumn(80); d.ConstantColumn(80);
                    });
                    t.Header(h =>
                    {
                        h.Cell().Text("Fecha").Bold(); h.Cell().Text("Núm.").Bold();
                        h.Cell().Text("Detalle").Bold(); h.Cell().Text("Cuenta").Bold();
                        h.Cell().Text("Debe").Bold(); h.Cell().Text("Haber").Bold();
                    });
                    foreach (var l in lineas)
                    {
                        t.Cell().Text(l.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                        t.Cell().Text(l.Numero.ToString(CultureInfo.InvariantCulture));
                        t.Cell().Text(l.Detalle);
                        t.Cell().Text(l.CuentaCodigo);
                        t.Cell().Text(l.Debe.ToString("N2", CultureInfo.InvariantCulture));
                        t.Cell().Text(l.Haber.ToString("N2", CultureInfo.InvariantCulture));
                    }
                });
                p.Footer().AlignRight().Text(x => x.CurrentPageNumber());
            });
        }).GeneratePdf();
    }

    public byte[] BalancePdf(IReadOnlyList<BalanceLineaDto> lineas, string titulo)
    {
        return Document.Create(c =>
        {
            c.Page(p =>
            {
                p.Size(PageSizes.A4);
                p.Margin(20);
                p.Header().Text(titulo).FontSize(14).Bold();
                p.Content().Table(t =>
                {
                    t.ColumnsDefinition(d =>
                    {
                        d.ConstantColumn(100); d.RelativeColumn(3);
                        d.ConstantColumn(80); d.ConstantColumn(80);
                    });
                    t.Header(h =>
                    {
                        h.Cell().Text("Cuenta").Bold(); h.Cell().Text("Nombre").Bold();
                        h.Cell().Text("Deudor").Bold(); h.Cell().Text("Acreedor").Bold();
                    });
                    foreach (var l in lineas)
                    {
                        t.Cell().Text(l.CuentaCodigo);
                        t.Cell().Text(l.CuentaNombre);
                        t.Cell().Text(l.SaldoDeudor.ToString("N2", CultureInfo.InvariantCulture));
                        t.Cell().Text(l.SaldoAcreedor.ToString("N2", CultureInfo.InvariantCulture));
                    }
                });
                p.Footer().AlignRight().Text(x => x.CurrentPageNumber());
            });
        }).GeneratePdf();
    }

    public byte[] CarteraVencidaPdf(IReadOnlyList<FilaCarteraDto> filas, string titulo)
    {
        return Document.Create(c =>
        {
            c.Page(p =>
            {
                p.Size(PageSizes.A4.Landscape());
                p.Margin(20);
                p.Header().Text(titulo).FontSize(14).Bold();
                p.Content().Table(t =>
                {
                    t.ColumnsDefinition(d =>
                    {
                        d.ConstantColumn(120); d.ConstantColumn(70);
                        d.ConstantColumn(90); d.ConstantColumn(60); d.RelativeColumn(2);
                    });
                    t.Header(h =>
                    {
                        h.Cell().Text("Crédito").Bold(); h.Cell().Text("Saldo cap.").Bold();
                        h.Cell().Text("Adeudado").Bold(); h.Cell().Text("Días").Bold();
                        h.Cell().Text("Rango").Bold();
                    });
                    foreach (var f in filas)
                    {
                        t.Cell().Text(f.NumeroCredito);
                        t.Cell().Text(f.SaldoCapital.ToString("N2", CultureInfo.InvariantCulture));
                        t.Cell().Text(f.TotalAdeudado.ToString("N2", CultureInfo.InvariantCulture));
                        t.Cell().Text(f.DiasMora.ToString(CultureInfo.InvariantCulture));
                        t.Cell().Text(f.Rango);
                    }
                });
                p.Footer().AlignRight().Text(x => x.CurrentPageNumber());
            });
        }).GeneratePdf();
    }

    public byte[] LibroExcel(IReadOnlyList<LineaDiarioDto> lineas)
    {
        using var libro = new XLWorkbook();
        var hoja = libro.Worksheets.Add("Diario");
        hoja.Cell(1, 1).Value = "Fecha"; hoja.Cell(1, 2).Value = "Número";
        hoja.Cell(1, 3).Value = "Detalle"; hoja.Cell(1, 4).Value = "Cuenta";
        hoja.Cell(1, 5).Value = "Debe"; hoja.Cell(1, 6).Value = "Haber";
        var fila = 2;
        foreach (var l in lineas)
        {
            hoja.Cell(fila, 1).Value = l.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            hoja.Cell(fila, 2).Value = l.Numero;
            hoja.Cell(fila, 3).Value = l.Detalle;
            hoja.Cell(fila, 4).Value = l.CuentaCodigo;
            hoja.Cell(fila, 5).Value = l.Debe;
            hoja.Cell(fila, 6).Value = l.Haber;
            fila++;
        }
        hoja.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        libro.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] BalanceExcel(IReadOnlyList<BalanceLineaDto> lineas)
    {
        using var libro = new XLWorkbook();
        var hoja = libro.Worksheets.Add("Balance");
        hoja.Cell(1, 1).Value = "Cuenta"; hoja.Cell(1, 2).Value = "Nombre";
        hoja.Cell(1, 3).Value = "Debe"; hoja.Cell(1, 4).Value = "Haber";
        hoja.Cell(1, 5).Value = "Deudor"; hoja.Cell(1, 6).Value = "Acreedor";
        var fila = 2;
        foreach (var l in lineas)
        {
            hoja.Cell(fila, 1).Value = l.CuentaCodigo;
            hoja.Cell(fila, 2).Value = l.CuentaNombre;
            hoja.Cell(fila, 3).Value = l.Debe;
            hoja.Cell(fila, 4).Value = l.Haber;
            hoja.Cell(fila, 5).Value = l.SaldoDeudor;
            hoja.Cell(fila, 6).Value = l.SaldoAcreedor;
            fila++;
        }
        hoja.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        libro.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] TablaAmortizacionPdf(CreditoDto credito)
    {
        return Document.Create(c =>
        {
            c.Page(p =>
            {
                p.Size(PageSizes.A4);
                p.Margin(20);
                p.Header().Text(FormattableString.Invariant($"Tabla francesa {credito.NumeroCredito} · {credito.MontoAprobado:N2} a {credito.TasaAnual:N2}%")).FontSize(13).Bold();
                p.Content().Table(t =>
                {
                    t.ColumnsDefinition(d =>
                    {
                        d.ConstantColumn(50); d.ConstantColumn(90);
                        d.ConstantColumn(90); d.ConstantColumn(90); d.ConstantColumn(90); d.RelativeColumn(2);
                    });
                    t.Header(h =>
                    {
                        h.Cell().Text("N.º").Bold(); h.Cell().Text("Vence").Bold();
                        h.Cell().Text("Capital").Bold(); h.Cell().Text("Interés").Bold();
                        h.Cell().Text("Cuota").Bold(); h.Cell().Text("Estado").Bold();
                    });
                    foreach (var q in credito.Cuotas)
                    {
                        t.Cell().Text(q.Numero.ToString(CultureInfo.InvariantCulture));
                        t.Cell().Text(q.Vencimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                        t.Cell().Text(q.Capital.ToString("N2", CultureInfo.InvariantCulture));
                        t.Cell().Text(q.Interes.ToString("N2", CultureInfo.InvariantCulture));
                        t.Cell().Text(q.Total.ToString("N2", CultureInfo.InvariantCulture));
                        t.Cell().Text(q.Estado);
                    }
                });
                p.Footer().AlignRight().Text(x => x.CurrentPageNumber());
            });
        }).GeneratePdf();
    }
}
