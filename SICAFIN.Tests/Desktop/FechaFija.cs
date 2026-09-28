using SICAFIN.Application.Common;

namespace SICAFIN.Tests.Desktop;

/// <summary>Fecha operativa fija para pruebas deterministas de presentación.</summary>
internal sealed class FechaFija(DateTime ahora) : IFechaOperativa
{
    public static readonly FechaFija Defecto = new(new DateTime(2026, 9, 15, 10, 30, 0));

    public DateOnly Hoy => DateOnly.FromDateTime(ahora);
    public DateTime Ahora => ahora;
}
