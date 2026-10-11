using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Comandos;

/// <summary>
/// Cambia lo que de una cuenta contable se puede editar sin tocar su código ni su tipo: nombre, descripción y si admite
/// asientos manuales. Un dato nulo se deja como está; una descripción vacía la borra.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record ActualizarCuentaContable(
    string Codigo,
    string UsuarioId,
    string? Nombre = null,
    string? Descripcion = null,
    bool? PermiteAsientoManual = null
) : IComando<Guid>;
