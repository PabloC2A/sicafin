namespace SICAFIN.Application.Common;

public interface IFechaOperativa
{
    DateOnly Hoy { get; }
    DateTime Ahora { get; }
}
