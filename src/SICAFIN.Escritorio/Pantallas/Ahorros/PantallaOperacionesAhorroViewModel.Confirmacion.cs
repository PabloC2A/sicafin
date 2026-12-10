namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaOperacionesAhorroViewModel
{
    partial void OnIndicePestanaChanged(int value) => CancelarConfirmacion();

    private void PrepararConfirmacion(
        string titulo,
        string cuentas,
        long centavos,
        Func<CancellationToken, Task> enviar,
        Func<bool> autorizada) =>
        base.PrepararConfirmacion(
            titulo,
            "Revise las cuentas, sus titulares y el importe antes de confirmar el envío.",
            $"{cuentas}\nImporte: {FormatosOperativos.FormatearDolares(centavos)}",
            "Confirmar operación",
            enviar,
            autorizada);
}
