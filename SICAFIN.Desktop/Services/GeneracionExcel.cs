namespace SICAFIN.Desktop.Services;

internal static class GeneracionExcel
{
    // ClosedXML no garantiza operaciones paralelas, aunque cada exportación use su propio libro.
    private static readonly SemaphoreSlim Turno = new(1);

    public static async Task<byte[]> EjecutarAsync(Func<byte[]> generar, CancellationToken ct)
    {
        await Turno.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await Task.Run(generar, ct).ConfigureAwait(false);
        }
        finally
        {
            Turno.Release();
        }
    }
}
