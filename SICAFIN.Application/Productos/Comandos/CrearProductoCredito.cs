using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Productos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record CrearProductoCredito(
    string Nombre,
    decimal TasaInteresAnual,
    decimal MontoMinimo,
    decimal MontoMaximo,
    int PlazoMaximoMeses,
    string UsuarioId,
    decimal TasaMoraAnual = 0,
    bool RequiereGarante = false,
    string? Descripcion = null,
    int BaseMoraAnualDias = 365,
    bool DevengaInteres = false) : IComando<Guid>;
