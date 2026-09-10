using MediatR;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Common;

public interface IManejadorComando<TComando, TRespuesta>
    : IRequestHandler<TComando, Resultado<TRespuesta>>
    where TComando : IComando<TRespuesta>;

public interface IManejadorConsulta<TConsulta, TRespuesta>
    : IRequestHandler<TConsulta, Resultado<TRespuesta>>
    where TConsulta : IConsulta<TRespuesta>;
