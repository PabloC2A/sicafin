using SICAFIN.Application.Caja.Dtos;

namespace SICAFIN.Application.Caja.Remota;

public sealed record SolicitudSesionPuesto(string Codigo, string Clave);
public sealed record SesionPuesto(string Token, string Codigo, string Nombre);
public sealed record CatalogoPuesto(IReadOnlyList<CajaDto> Cajas, Guid PersonalId);
public sealed record SolicitudAbrirPuesto(Guid CajaId, decimal SaldoInicial);
public sealed record SolicitudMovimientoPuesto(Guid TurnoId, string Tipo, decimal Monto, string? Descripcion);
public sealed record SolicitudCerrarPuesto(Guid TurnoId, decimal SaldoConteo, decimal SaldoSistemaRevisado);
public sealed record RespuestaPuesto<T>(T? Valor, string? CodigoError = null, string? Mensaje = null);
