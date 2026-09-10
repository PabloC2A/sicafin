using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Common;

public interface IUnitOfWork
{
    Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default);
}
