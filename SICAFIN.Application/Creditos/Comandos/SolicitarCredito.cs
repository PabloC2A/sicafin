using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

/// <summary>
/// Registra la solicitud de crédito junto con sus garantes y garantías en UNA sola
/// transacción: si un garante o garantía es inválido, la solicitud no se registra.
/// </summary>
[RequierePermiso(Permisos.CreditosSolicitar)]
public sealed record SolicitarCredito(
    Guid ClienteId,
    Guid ProductoCreditoId,
    decimal Monto,
    int PlazoMeses,
    string UsuarioId,
    IReadOnlyList<GaranteSolicitado>? Garantes = null,
    IReadOnlyList<GarantiaSolicitada>? Garantias = null) : IComando<Guid>;

public sealed record GaranteSolicitado(
    Guid ClienteGaranteId,
    decimal MontoGarantia,
    SICAFIN.Domain.Creditos.TipoGarante Tipo = SICAFIN.Domain.Creditos.TipoGarante.Socio,
    string? Nombres = null,
    string? Cedula = null);

public sealed record GarantiaSolicitada(string Descripcion, decimal ValorDeclarado);
