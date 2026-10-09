using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Comandos;

/// <summary>
/// Deshace el último cierre contable de una agencia (equiv. deleteGLClosure de Fineract). Es la única forma de
/// corregir un cierre mal registrado, y solo se permite sobre el más reciente de la agencia.
/// </summary>
[RequierePermiso(Permisos.ContabilidadCerrar)]
public sealed record EliminarCierreContable(
    Guid CierreId,
    string UsuarioId
) : IComando<Guid>;
