using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Comandos;

/// <summary>
/// Enciende o apaga la retención de impuesto de una cuenta (equiv. updateWithHoldTax de Fineract). Solo afecta al
/// interés que se abone desde ahora. Encenderla exige que la cuenta tenga grupo de impuesto, es decir, que su producto
/// retuviera al abrirla. Exonerar una cuenta es una decisión contable, por eso pide el permiso contable y no el de caja.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record ActualizarRetencionCuentaAhorro(
    Guid CuentaId,
    bool RetieneImpuesto,
    string UsuarioId) : IComando<Guid>;
