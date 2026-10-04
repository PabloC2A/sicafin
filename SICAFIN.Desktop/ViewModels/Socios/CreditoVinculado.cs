using SICAFIN.Application.Creditos.Dtos;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>Resumen de presentación; conserva las cifras y estados de Application.</summary>
public sealed record CreditoVinculado(CreditoDto Credito, string Producto)
{
    public Guid Id => Credito.Id;
    public string Numero => Credito.NumeroCredito;
    public string Estado => Credito.Estado;
    public string EstadoVisual => Estado switch
    {
        "Activo" or "Pagado" => "success",
        "Solicitado" => "pending",
        "Aprobado" => "active",
        "Rechazado" => "cancelled",
        _ => "closed"
    };
    public string MontoTitulo => Credito.MontoAprobado > 0 ? "Monto aprobado" : "Monto solicitado";
    public string Monto => $"$ {(Credito.MontoAprobado > 0 ? Credito.MontoAprobado : Credito.MontoSolicitado):N2}";
    public string Saldo => $"$ {Credito.SaldoCapital:N2}";
    public string Condiciones => $"{Credito.PlazoMeses} meses · {Credito.TasaAnual:N2} % anual";
    public string ProximaCuota => Credito.ProximaCuota is { } cuota
        ? $"$ {cuota.SaldoPendiente:N2} · {cuota.Vencimiento:dd/MM/yyyy}"
        : "Sin cuota pendiente en el cronograma";
}
