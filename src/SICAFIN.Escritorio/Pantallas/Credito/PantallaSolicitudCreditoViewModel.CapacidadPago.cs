using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Credito;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaSolicitudCreditoViewModel
{
    [RelayCommand]
    private Task AnalizarCapacidadAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeAnalizarCapacidad)
        {
            return Task.CompletedTask;
        }

        var solTexto = string.IsNullOrWhiteSpace(SolicitudAnalisisId)
            ? Canal.Operativo.UltimaSolicitudCreditoId
            : SolicitudAnalisisId;
        if (!FormatosOperativos.TryParseUuid(solTexto, out var solicitudId)
            || !FormatosOperativos.TryParseCentavos(IngresosTexto, out var ingresos)
            || !FormatosOperativos.TryParseCentavos(GastosTexto, out var gastos, permitirCero: true)
            || !FormatosOperativos.TryParseCentavos(DeudasMensualesTexto, out var deudas, permitirCero: true)
            || !FormatosOperativos.TryParseEntero(PuntajeCaracterTexto, 0, 100, out var pCaracter)
            || !FormatosOperativos.TryParseEntero(PuntajeCapacidadTexto, 0, 100, out var pCapacidad)
            || !FormatosOperativos.TryParseEntero(PuntajeCapitalTexto, 0, 100, out var pCapital)
            || !FormatosOperativos.TryParseEntero(PuntajeColateralTexto, 0, 100, out var pColateral)
            || !FormatosOperativos.TryParseEntero(PuntajeCondicionesTexto, 0, 100, out var pCondiciones))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique identificador de solicitud, ingresos/gastos/deudas en USD y puntajes 5C de 0 a 100.");
            return Task.CompletedTask;
        }

        var solicitud = new AnalizarCapacidadPagoSolicitud
        {
            SolicitudId = solicitudId.ToString("D"),
            IngresosCentavos = ingresos,
            GastosCentavos = gastos,
            DeudasMensualesCentavos = deudas,
            PuntajeCaracter = pCaracter,
            PuntajeCapacidad = pCapacidad,
            PuntajeCapital = pCapital,
            PuntajeColateral = pColateral,
            PuntajeCondiciones = pCondiciones,
        };

        if (IncluirConsultaBuro)
        {
            if (string.IsNullOrWhiteSpace(BuroNombre)
                || !BuroFechaUtc.Trim().EndsWith('Z')
                || !DateTimeOffset.TryParse(BuroFechaUtc.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _)
                || !FormatosOperativos.TryParseEntero(BuroPuntajeTexto, 0, 1000, out var puntajeBuro)
                || !FormatosOperativos.TryParseCentavos(BuroDeudaSistemaTexto, out var deudaSistema, permitirCero: true)
                || !FormatosOperativos.TryParseEntero(BuroMaxDiasMoraTexto, 0, 10_000, out var maxMora)
                || !FormatosOperativos.TryParseUuidOpcional(BuroConsentimientoId, out var consentimientoId)
                || !FormatosOperativos.TryParseUuidOpcional(BuroArchivoId, out var archivoBuroId))
            {
                PublicarAviso(TipoNotificacion.Error, "Complete los datos del buró con fecha y hora (DD/MM/AAAA HH:mm) y códigos opcionales válidos.");
                return Task.CompletedTask;
            }

            solicitud.ConsultaBuro = new ConsultaBuroEntradaContrato
            {
                Buro = BuroNombre.Trim(),
                FechaUtc = BuroFechaUtc.Trim(),
                Puntaje = puntajeBuro,
                DeudaSistemaCentavos = deudaSistema,
                MaxDiasMora = maxMora,
                ConsentimientoId = consentimientoId,
                ArchivoId = archivoBuroId,
            };
        }

        return EjecutarEscrituraAsync(
            OperacionesIdempotentes.AnalizarCapacidadPago,
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCredito.ServicioCreditoClient>()
                    .AnalizarCapacidadPagoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Analisis is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo analizar la capacidad de pago." },
            r =>
            {
                var a = r.Analisis!;
                Canal.Operativo.UltimaSolicitudCreditoId = a.SolicitudId;
                ResumenAnalisis = $"Recomendación {EstadoListadoCredito.EtiquetaRecomendacion(a.Recomendacion)} · Capacidad {FormatosOperativos.FormatearDolares(a.CapacidadPagoCentavos)} · "
                    + $"Cuota propuesta {FormatosOperativos.FormatearDolares(a.CuotaPropuestaCentavos)} · "
                    + $"Ratio {FormatosOperativos.FormatearPorcentaje(a.RatioEndeudamientoMillonesimas)} · "
                    + $"Sobreendeudado: {(a.Sobreendeudado ? "Sí" : "No")} · Vinculado: {(a.SocioVinculado ? "Sí" : "No")}";
                PublicarAviso(TipoNotificacion.Exito, $"Análisis completado: {EstadoListadoCredito.EtiquetaRecomendacion(a.Recomendacion)} ({EstadoListadoCredito.DesdeCodigo(a.EstadoSolicitud).Etiqueta}).");
            },
            ct);
    }

    [RelayCommand]
    private Task DesistirSolicitudAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeAnalizarCapacidad)
        {
            return Task.CompletedTask;
        }

        var solTexto = string.IsNullOrWhiteSpace(SolicitudAnalisisId)
            ? Canal.Operativo.UltimaSolicitudCreditoId
            : SolicitudAnalisisId;
        if (!FormatosOperativos.TryParseUuid(solTexto, out var solicitudId) || string.IsNullOrWhiteSpace(MotivoDesistimiento))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de la solicitud y el motivo del desistimiento.");
            return Task.CompletedTask;
        }

        var solicitud = new DesistirSolicitudCreditoSolicitud
        {
            SolicitudId = solicitudId.ToString("D"),
            Motivo = MotivoDesistimiento.Trim(),
        };

        return EjecutarEscrituraAsync(
            "D5.DesistirSolicitudCredito",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCredito.ServicioCreditoClient>()
                    .DesistirSolicitudCreditoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Solicitud is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo desistir la solicitud." },
            r => PublicarAviso(TipoNotificacion.Exito, $"Solicitud desistida ({EstadoListadoCredito.DesdeCodigo(r.Solicitud!.EstadoSolicitud).Etiqueta})."),
            ct);
    }

}
