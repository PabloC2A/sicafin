namespace SICAFIN.Escritorio.Pantallas;

internal static class IdentificadoresPrevencion
{
    internal static bool TryParse(string? texto, out Guid valor)
    {
        var limpio = texto?.Trim();
        if ((Guid.TryParseExact(limpio, "D", out valor) || Guid.TryParseExact(limpio, "N", out valor)) && valor != Guid.Empty)
        {
            return true;
        }

        valor = Guid.Empty;
        return false;
    }

    internal static bool Iguales(string? primero, string? segundo) =>
        TryParse(primero, out var a)
        && TryParse(segundo, out var b)
        && a == b;
}
