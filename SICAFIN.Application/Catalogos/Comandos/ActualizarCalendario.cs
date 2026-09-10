using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record ActualizarCalendario(
    bool Lunes,
    bool Martes,
    bool Miercoles,
    bool Jueves,
    bool Viernes,
    bool Sabado,
    bool Domingo,
    bool TrasladaVencimiento,
    string UsuarioId) : IComando<Guid>;
