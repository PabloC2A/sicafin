namespace SICAFIN.Application.Clientes.Dtos;

public sealed record ResumenSociosDto(
    int Total,
    int Activos,
    int Pendientes,
    int Suspendidos,
    int Rechazados,
    int Cerrados,
    int Retirados);
