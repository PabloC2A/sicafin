using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Productos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record ActualizarProductoCredito(
    Guid ProductoId,
    decimal TasaInteresAnual,
    decimal MontoMinimo,
    decimal MontoMaximo,
    int PlazoMaximoMeses,
    string UsuarioId,
    decimal TasaMoraAnual = 0,
    int? BaseMoraAnualDias = null) : IComando<Guid>;
