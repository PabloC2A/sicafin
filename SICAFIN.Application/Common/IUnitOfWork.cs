using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Common;

public interface IUnitOfWork
{
    Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Descarta las mutaciones pendientes no confirmadas (caso de uso fallido o
    /// abortado), para que ningún guardado posterior en el mismo contexto las
    /// persista a medias.
    /// </summary>
    void DescartarCambios();
}
