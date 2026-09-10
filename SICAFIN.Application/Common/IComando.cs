using MediatR;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Common;

public interface IComando<TRespuesta> : IRequest<Resultado<TRespuesta>>;

public interface IComando : IRequest<Resultado<Unit>>;
