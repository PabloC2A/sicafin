using MediatR;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Common;

public interface IConsulta<TRespuesta> : IRequest<Resultado<TRespuesta>>;
