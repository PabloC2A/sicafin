using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Cobranza;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaCobranzaYPrecancelacionViewModel
{
    [RelayCommand]
    private async Task DiferirCreditoAsync(CancellationToken ct)
    {
        if (!PuedeGestionarCobranza)
        {
            PublicarAviso(TipoNotificacion.Error, "Su perfil no tiene permiso para diferir créditos.");
            return;
        }

        var credTexto = string.IsNullOrWhiteSpace(CreditoDiferimientoId) ? Canal.Operativo.UltimoCreditoId : CreditoDiferimientoId;
        if (!FormatosOperativos.TryParseUuid(credTexto, out var creditoId)
            || !FormatosOperativos.TryParseUuid(MedidaDiferimientoId, out var medidaId)
            || !FormatosOperativos.TryParseUuid(ResolucionDiferimientoId, out var resolucionId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese identificadores válidos para crédito, medida de alivio y resolución del órgano.");
            return;
        }

        if (!FormatosOperativos.TryParseUuidOpcional(ArchivoEvidenciaDiferimientoId, out var archivoEvidenciaId))
        {
            PublicarAviso(TipoNotificacion.Error, "El identificador del archivo de evidencia es inválido.");
            return;
        }

        if (!FormatosOperativos.TryParseEntero(DiasDiferimientoTexto, 1, 90, out var dias))
        {
            PublicarAviso(TipoNotificacion.Error, "Los días de diferimiento deben estar entre 1 y 90.");
            return;
        }

        if (!EvaluacionAfectacionRealizada || !TablaInformadaAlDeudor || !AceptacionEscritaDeudor)
        {
            PublicarAviso(TipoNotificacion.Error, "Debe confirmar evaluación de afectación, tabla informada y aceptación escrita del deudor.");
            return;
        }

        var solicitud = new DiferirCreditoSolicitud
        {
            CreditoId = creditoId.ToString("D"),
            MedidaId = medidaId.ToString("D"),
            DiasDiferimiento = dias,
            ResolucionId = resolucionId.ToString("D"),
            ArchivoEvidenciaId = archivoEvidenciaId,
            EvaluacionAfectacionRealizada = true,
            TablaInformadaAlDeudor = true,
            AceptacionEscritaDeudor = true,
        };

        await EjecutarEscrituraAsync(
            "D6.DiferirCredito",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCobranzaYGarantias.ServicioCobranzaYGarantiasClient>()
                    .DiferirCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Diferimiento is not null
                ? null
                : r.Error ?? new Error { Mensaje = "No se pudo aplicar el diferimiento extraordinario." },
            r =>
            {
                var d = r.Diferimiento!;
                Canal.Operativo.UltimoCreditoId = d.CreditoId;
                ResumenDiferimiento = $"Diferimiento aplicado · Períodos de gracia: {d.NumeroPeriodosGracia} · Días: {d.DiasDiferimiento} · Cuotas diferidas: {d.CuotasDiferidas} · Nuevo vencimiento: {FechaVisible.Formatear(d.NuevaFechaVencimiento)}";
                CerrarFormularioFlotanteAlExito();
                PublicarAviso(TipoNotificacion.Exito, "Diferimiento extraordinario aplicado correctamente.");
            },
            ct);
    }

}
