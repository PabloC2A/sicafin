namespace SICAFIN.Application.Common;

public sealed class FechaOperativaSistema : IFechaOperativa
{
    public DateOnly Hoy => DateOnly.FromDateTime(DateTime.Now);
    public DateTime Ahora => DateTime.Now;
}
