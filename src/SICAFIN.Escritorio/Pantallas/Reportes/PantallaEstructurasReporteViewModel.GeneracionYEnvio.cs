using System.Globalization;
using System.Security.Cryptography;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaEstructurasReporteViewModel
{
    [RelayCommand]
    private void AgregarValorRegla()
    {
        if (string.IsNullOrWhiteSpace(ReglaValorId)
            || !FormatosOperativos.TryParseCentavos(ValorReglaTexto, out var valorCentavos, permitirCero: true))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de regla y el valor numérico en USD.");
            return;
        }

        if (ValoresReglaEntrada.Any(x => string.Equals(x.ReglaCuadreId, ReglaValorId.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            PublicarAviso(TipoNotificacion.Error, "La regla ya tiene un valor registrado.");
            return;
        }

        ValoresReglaEntrada.Add(new FilaValorReglaEntrada(
            ReglaValorId.Trim(),
            valorCentavos,
            FormatosOperativos.FormatearDolares(valorCentavos)));
        ReglaValorId = ValorReglaTexto = string.Empty;
    }

    [RelayCommand]
    private void QuitarValorRegla()
    {
        if (ValorReglaSeleccionado is { } item)
        {
            ValoresReglaEntrada.Remove(item);
            ValorReglaSeleccionado = null;
        }
    }

    [RelayCommand]
    private async Task PrepararEstructuraAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedePrepararYEnviar)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(PeriodoPrepararId))
        {
            VincularPeriodoDeSesion();
        }

        var perTexto = PeriodoPrepararId;
        if (!FormatosOperativos.TryParseUuid(perTexto, out var periodoId)
            || string.IsNullOrWhiteSpace(CodigoEstructuraPreparar)
            || !FormatosOperativos.TryParseUuidOpcional(ReemplazaEmisionId, out var reemplazaId))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione una estructura y vincule un período contable válido antes de generar el archivo.");
            return;
        }

        var solicitud = new PrepararEstructuraSolicitud
        {
            PeriodoContableId = periodoId.ToString("D"),
            CodigoEstructura = CodigoEstructuraPreparar.Trim(),
            EsCargaInicial = EsCargaInicial,
            ReemplazaEmisionId = reemplazaId,
        };
        foreach (var item in ValoresReglaEntrada)
        {
            solicitud.ValoresReportadosPorRegla[item.ReglaCuadreId] = item.ValorCentavos;
        }

        var version = _versionPreparacion;
        await EjecutarEscrituraAsync(
            "D10.PrepararEstructura",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient>()
                    .PrepararEstructuraAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Resultado is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo preparar la estructura." },
            r =>
            {
                var res = r.Resultado!;
                RegistrarResultadoSesion("Preparación confirmada", solicitud.CodigoEstructura,
                    $"Estructura {solicitud.CodigoEstructura} · versión {res.Version} · {EstadoVisible(res.Estado)}");
                if (version != _versionPreparacion)
                {
                    return;
                }

                Canal.Operativo.UltimoPeriodoContableId = res.PeriodoContableId;
                Canal.Operativo.UltimoReporteEmitidoId = res.ReporteEmitidoId;
                ReporteEnvioId = res.ReporteEmitidoId;
                _reportePreparado = res.ReporteEmitidoId;


                _archivoGeneradoBytes = null;
                _archivoGeneradoNombre = string.Empty;
                TieneArchivoGenerado = false;
                if (!string.IsNullOrWhiteSpace(res.ContenidoBase64))
                {
                    try
                    {
                        _archivoGeneradoBytes = Convert.FromBase64String(res.ContenidoBase64);
                        _archivoGeneradoNombre = string.IsNullOrWhiteSpace(res.NombreArchivo)
                            ? $"{res.CodigoEstructura}-v{res.Version}.txt"
                            : res.NombreArchivo;
                        TieneArchivoGenerado = _archivoGeneradoBytes.Length > 0;
                    }
                    catch (FormatException)
                    {
                        _archivoGeneradoBytes = null;
                        TieneArchivoGenerado = false;
                    }
                }

                _resultadosCuadre.Clear();
                foreach (var c in res.Cuadres)
                {
                    _resultadosCuadre.Add(new FilaResultadoCuadreTabla(
                        c.ReglaCuadreId,
                        c.Descripcion,
                        FormatosOperativos.FormatearDolares(c.ValorEstructuraCentavos),
                        FormatosOperativos.FormatearDolares(c.ValorContableCentavos),
                        FormatosOperativos.FormatearDolares(c.DiferenciaCentavos),
                        c.Resultado));
                }

                PaginadorCuadres.RefrescarFuente(_resultadosCuadre);
                NotificarCuadres();
                ResumenPreparacion =
                    $"{res.CodigoEstructura} v{res.Version} · {EstadoVisible(res.Estado)} · Validado: {(res.Validado ? "Sí" : "No")} · " +
                    $"Archivo {res.NombreArchivo} · SHA-256: {res.HuellaSha256}";
                PublicarAviso(res.Validado ? TipoNotificacion.Exito : TipoNotificacion.Advertencia,
                    res.Validado ? "Estructura preparada y validada." : "Estructura generada con diferencias de cuadre.");
            },
            ct);
    }

    [RelayCommand]
    private async Task GuardarArchivoEstructuraAsync(CancellationToken ct)
    {
        if (!TieneArchivoGenerado || _archivoGeneradoBytes is not { Length: > 0 } datos || _guardarArchivo is null)
        {
            PublicarAviso(TipoNotificacion.Advertencia, "No hay archivo generado en memoria para guardar.");
            return;
        }

        Ocupado = true;
        try
        {
            var guardado = await _guardarArchivo(_archivoGeneradoNombre, datos, ct);
            if (guardado)
            {
                PublicarAviso(TipoNotificacion.Exito, $"Archivo guardado: {_archivoGeneradoNombre}.");
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            PublicarAviso(TipoNotificacion.Error, "No se pudo guardar el archivo de estructura en la ubicación seleccionada.");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task RegistrarEnvioEstructuraAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedePrepararYEnviar)
        {
            return;
        }

        var repTexto = ReporteEnvioId;
        if (!FormatosOperativos.TryParseUuid(repTexto, out var reporteId))
        {
            PublicarAviso(TipoNotificacion.Error, "Genere el archivo de la estructura antes de registrar su envío.");
            return;
        }

        var fechaEnvio = FechaEnvioUtc.Trim();
        if (fechaEnvio.Length > 0 && (!fechaEnvio.EndsWith('Z')
            || !DateTimeOffset.TryParse(fechaEnvio, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _)))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese la fecha y hora de envío en formato DD/MM/AAAA HH:mm.");
            return;
        }

        var solicitud = new RegistrarEnvioEstructuraSolicitud
        {
            ReporteEmitidoId = reporteId.ToString("D"),
            FechaEnvioUtc = fechaEnvio,
        };

        var codigoPreparado = CodigoEstructuraPreparar;
        await EjecutarEscrituraAsync(
            "D10.RegistrarEnvioEstructura",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient>()
                    .RegistrarEnvioEstructuraAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Resultado is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo registrar el envío de la estructura." },
            r =>
            {
                var d = r.Resultado!;
                var codigo = string.IsNullOrWhiteSpace(d.CodigoEstructura) ? codigoPreparado : d.CodigoEstructura;
                RegistrarResultadoSesion("Envío registrado", codigo, $"Estructura {codigo} · {EstadoVisible(d.EstadoEmision)}");
                if (ReporteEnvioId != repTexto)
                {
                    return;
                }

                ResumenEnvio = $"Estado {EstadoVisible(d.EstadoEmision)} · Enviado {d.EnviadoUtc}";
                PublicarAviso(TipoNotificacion.Exito, "Envío manual registrado.");
            },
            ct);
    }

    [RelayCommand]
    private async Task RegistrarAcuseEstructuraAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedePrepararYEnviar)
        {
            return;
        }

        var repTexto = ReporteEnvioId;
        if (!FormatosOperativos.TryParseUuid(repTexto, out var reporteId)
            || string.IsNullOrWhiteSpace(AcuseRecibo)
            || !FormatosOperativos.TryParseUuidOpcional(AcuseArchivoId, out var archivoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Genere el archivo de la estructura e ingrese el número de acuse para registrarlo.");
            return;
        }

        var solicitud = new RegistrarAcuseEstructuraSolicitud
        {
            ReporteEmitidoId = reporteId.ToString("D"),
            Aceptado = AcuseAceptado,
            AcuseRecibo = AcuseRecibo.Trim(),
            AcuseArchivoId = archivoId,
        };

        await EjecutarEscrituraAsync(
            "D10.RegistrarAcuseEstructura",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient>()
                    .RegistrarAcuseEstructuraAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Resultado is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo registrar el acuse de recibo." },
            r =>
            {
                var d = r.Resultado!;
                if (ReporteEnvioId != repTexto)
                {
                    return;
                }

                ResumenEnvio = $"Estado {EstadoVisible(d.EstadoEmision)} · Acuse {d.AcuseRecibo}";
                PublicarAviso(TipoNotificacion.Exito, "Acuse registrado.");
            },
            ct);
    }

    private static string EstadoVisible(string estado) => estado switch
    {
        "GENERADO" => "Generado",
        "VALIDADO" => "Validado",
        "ENVIADO" => "Enviado",
        "ACEPTADO" => "Aceptado",
        "RECHAZADO" => "Rechazado",
        _ => "Estado no reconocido"
    };

}
