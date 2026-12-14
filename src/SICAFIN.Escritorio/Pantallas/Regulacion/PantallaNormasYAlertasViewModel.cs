using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Contratos.Comun;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario lateral para registrar normas y obligaciones normativas.</summary>
public sealed record FormularioRegistrarNorma(PantallaNormasYAlertasViewModel Pantalla);

/// <summary>Registro de normas, derogación de artículos y gestión de alertas de cumplimiento.</summary>
public sealed partial class PantallaNormasYAlertasViewModel : PantallaOperativaViewModel, IPantalla
{
    public PantallaNormasYAlertasViewModel(CanalServicio canal) : base(canal)
    {
        TablaNormas.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                FiltroNormaId = DerogarNormaId = id;
                Canal.Operativo.UltimaNormaId = id;
            }
        };
        TablaArticulos.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                DerogarArticuloId = id;
                Canal.Operativo.UltimoArticuloNormaId = id;
            }
        };
        TablaAlertas.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                AlertaCumplimientoId = id;
                Canal.Operativo.UltimaAlertaCumplimientoId = id;
            }
        };
    }

    /// <inheritdoc />
    public string Titulo => "Normas y alertas de cumplimiento";

    /// <inheritdoc />
    public string Modulo => "Sistema";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.RegistrarNormaYObligaciones, CatalogoPermisos.AtenderAlertasDeCumplimiento];


    private ServicioNormasYParametros.ServicioNormasYParametrosClient Cliente =>
        Canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>();

    public IReadOnlyList<string> EstadosAlerta { get; } = [string.Empty, "ABIERTA", "EN_GESTION", "CERRADA"];

    public TablaTextoViewModel TablaNormas { get; } = new("NÚMERO", "TÍTULO", "TIPO", "VIGENTE DESDE", "HASTA");
    public TablaTextoViewModel TablaArticulos { get; } = new("ARTÍCULO", "RESUMEN", "ESTADO", "ÁMBITO", "DEROGACIÓN");
    public TablaTextoViewModel TablaObligaciones { get; } = new("CÓDIGO", "PERIODICIDAD", "DÍA / PLAZO", "FORMATO", "NORMA");
    public TablaTextoViewModel TablaAlertas { get; } = new("REGLA", "CORTE", "MEDIDO / LÍMITE", "ESTADO", "RESULTADO");

    // Consulta normas
    [ObservableProperty] public partial string FiltroEnteId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FiltroNormaId { get; set; } = string.Empty;
    [ObservableProperty] public partial bool SoloNormasVigentes { get; set; } = true;
    [ObservableProperty] public partial string FechaReferenciaNormas { get; set; } = string.Empty;

    // Registrar norma
    [ObservableProperty] public partial string EnteId { get; set; } = string.Empty;
    [ObservableProperty] public partial string NivelJerarquicoTexto { get; set; } = "3";
    [ObservableProperty] public partial string TipoNorma { get; set; } = "RESOLUCION";
    [ObservableProperty] public partial string NormaSuperiorId { get; set; } = string.Empty;
    [ObservableProperty] public partial string UbicacionCodificacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string NumeroNorma { get; set; } = string.Empty;
    [ObservableProperty] public partial string TituloNorma { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaExpedicion { get; set; } = string.Empty;
    [ObservableProperty] public partial string VigenteDesde { get; set; } = string.Empty;
    [ObservableProperty] public partial string VigenteHasta { get; set; } = string.Empty;
    [ObservableProperty] public partial string RegistroOficial { get; set; } = string.Empty;
    [ObservableProperty] public partial string UrlFuente { get; set; } = string.Empty;
    [ObservableProperty] public partial string ArticulosTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string DerogacionesTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ConflictosTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ObligacionesTexto { get; set; } = string.Empty;

    // Derogar artículo
    [ObservableProperty] public partial string DerogarArticuloId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaDerogacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string DerogarNormaId { get; set; } = string.Empty;

    // Alertas cumplimiento
    [ObservableProperty] public partial string FiltroEstadoAlerta { get; set; } = string.Empty;
    [ObservableProperty] public partial string FiltroResponsableAlertaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FiltroReglaAlertaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string LimiteAlertasTexto { get; set; } = "50";

    [ObservableProperty] public partial string AlertaCumplimientoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResponsableId { get; set; } = string.Empty;
    [ObservableProperty] public partial string AccionCorrectiva { get; set; } = string.Empty;
    [ObservableProperty] public partial string EvidenciaArchivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string JustificacionCierre { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenNormasAlertas { get; private set; } = string.Empty;

    [RelayCommand]
    private void AbrirRegistrarNorma()
    {
        if (PuedeEditar)
        {
            AbrirDrawerFlotante(new FormularioRegistrarNorma(this));
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var op = Canal.Operativo;
        FiltroNormaId = NormaSuperiorId = DerogarNormaId = op.UltimaNormaId ?? string.Empty;
        DerogarArticuloId = op.UltimoArticuloNormaId ?? string.Empty;
        AlertaCumplimientoId = op.UltimaAlertaCumplimientoId ?? string.Empty;
    }

    [RelayCommand]
    private Task ConsultarNormasAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseUuidOpcional(FiltroEnteId, out var ente)
            || !FormatosOperativos.TryParseUuidOpcional(FiltroNormaId, out var norma)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaReferenciaNormas, out var fecha))
        {
            AvisarError("Verifique identificador opcionales de ente/norma y la fecha de referencia (DD/MM/AAAA).");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token => Cliente.ConsultarNormasYObligacionesAsync(
                new ConsultarNormasYObligacionesSolicitud
                {
                    EnteId = ente,
                    NormaId = norma,
                    SoloVigentes = SoloNormasVigentes,
                    FechaReferencia = fecha,
                },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                TablaNormas.Cargar(r.Normas.Select(n => new FilaTexto(
                    n.Numero,
                    n.Titulo,
                    n.TipoNorma,
                    FechaVisible.Formatear(n.VigenteDesde),
                    FechaVisible.Formatear(n.VigenteHasta),
                    n.NormaId)));
                TablaArticulos.Cargar(r.Articulos.Select(a => new FilaTexto(
                    a.Numero,
                    a.TextoResumen,
                    a.EstadoVigencia,
                    a.Ambito,
                    FechaVisible.Formatear(a.FechaDerogacion),
                    a.ArticuloId)));
                TablaObligaciones.Cargar(r.Obligaciones.Select(o => new FilaTexto(
                    o.Codigo,
                    o.Periodicidad,
                    o.HasDiaLimite ? $"Día {o.DiaLimite}" : $"{o.PlazoDiasEvento} d",
                    o.Formato,
                    o.NormaId,
                    o.ObligacionId)));
                if (r.Normas.FirstOrDefault() is { } primera && string.IsNullOrWhiteSpace(FiltroNormaId))
                {
                    Canal.Operativo.UltimaNormaId = primera.NormaId;
                }

                if (r.Articulos.FirstOrDefault() is { } art)
                {
                    Canal.Operativo.UltimoArticuloNormaId = art.ArticuloId;
                }

                AvisarExito($"Normas: {r.Normas.Count} · Artículos: {r.Articulos.Count} · Obligaciones: {r.Obligaciones.Count}.");
            },
            "No se pudieron consultar las normas y obligaciones.",
            ct,
            LimpiarConsultaNormas);
    }

    [RelayCommand]
    private async Task RegistrarNormaAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(EnteId, out var ente)
            || !FormatosOperativos.TryParseEntero(NivelJerarquicoTexto, 1, 10, out var nivel)
            || string.IsNullOrWhiteSpace(TipoNorma)
            || !FormatosOperativos.TryParseUuidOpcional(NormaSuperiorId, out var superior)
            || string.IsNullOrWhiteSpace(NumeroNorma)
            || string.IsNullOrWhiteSpace(TituloNorma)
            || !FormatosOperativos.TryParseFechaIso(FechaExpedicion, out var exp)
            || !FormatosOperativos.TryParseFechaIso(VigenteDesde, out var desde)
            || !FormatosOperativos.TryParseFechaIsoOpcional(VigenteHasta, out var hasta)
            || !TryParsearArticulos(ArticulosTexto, out var articulos)
            || !TryParsearDerogaciones(DerogacionesTexto, out var derogaciones)
            || !TryParsearConflictos(ConflictosTexto, out var conflictos)
            || !TryParsearObligaciones(ObligacionesTexto, out var obligaciones))
        {
            AvisarError("Verifique ente regulador, nivel jerárquico, número, título, fechas (DD/MM/AAAA) y listas opcionales.");
            return;
        }

        var solicitud = new RegistrarNormaYObligacionesSolicitud
        {
            EnteId = ente.ToString("D"),
            NivelJerarquico = nivel,
            TipoNorma = TipoNorma.Trim(),
            NormaSuperiorId = superior,
            UbicacionCodificacion = UbicacionCodificacion.Trim(),
            Numero = NumeroNorma.Trim(),
            Titulo = TituloNorma.Trim(),
            FechaExpedicion = exp,
            VigenteDesde = desde,
            VigenteHasta = hasta,
            RegistroOficial = RegistroOficial.Trim(),
            UrlFuente = UrlFuente.Trim(),
        };
        solicitud.Articulos.AddRange(articulos);
        solicitud.Derogaciones.AddRange(derogaciones);
        solicitud.Conflictos.AddRange(conflictos);
        solicitud.Obligaciones.AddRange(obligaciones);

        await EscribirAsync(
            "D12.RegistrarNormaYObligaciones",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.RegistrarNormaYObligacionesAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Norma is not null ? null : ErrorPorDefecto(r.Error, "No se pudo registrar la norma."),
            r =>
            {
                Canal.Operativo.UltimaNormaId = r.Norma.NormaId;
                FiltroNormaId = r.Norma.NormaId;
                if (r.Articulos.FirstOrDefault() is { } primero)
                {
                    Canal.Operativo.UltimoArticuloNormaId = primero.ArticuloId;
                    DerogarArticuloId = primero.ArticuloId;
                }

                ResumenNormasAlertas = $"Norma {r.Norma.Numero} ({r.Norma.NormaId}) · {r.Articulos.Count} artículo(s) · {r.Obligaciones.Count} obligación(es).";
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Norma y obligaciones registradas.");
            },
            ct);
    }

    [RelayCommand]
    private void SolicitarDerogacion()
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(DerogarArticuloId, out var articulo)
            || !FormatosOperativos.TryParseFechaIso(FechaDerogacion, out var fecha)
            || !FormatosOperativos.TryParseUuidOpcional(DerogarNormaId, out var normaDerogatoria))
        {
            AvisarError("Verifique identificador del artículo, fecha de derogación (DD/MM/AAAA) y norma derogatoria opcional.");
            return;
        }

        var solicitud = new DerogarArticuloNormaSolicitud
        {
            ArticuloId = articulo.ToString("D"),
            FechaDerogacion = fecha,
            NormaDerogatoriaId = normaDerogatoria,
        };

        Confirmar(
            "Derogar artículo normativo",
            $"Se marcará como derogado el artículo {solicitud.ArticuloId} desde {FechaVisible.Formatear(fecha)}.",
            "Derogar artículo",
            ct => EscribirAsync(
                "D12.DerogarArticuloNorma",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.DerogarArticuloNormaAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito && r.Articulo is not null ? null : ErrorPorDefecto(r.Error, "No se pudo derogar el artículo."),
                r =>
                {
                    ResumenNormasAlertas = $"Artículo {r.Articulo.Numero} ({r.Articulo.ArticuloId}) en estado {r.Articulo.EstadoVigencia}.";
                    AvisarExito("Artículo derogado.");
                },
                ct));
    }

    [RelayCommand]
    private Task ConsultarAlertasAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseUuidOpcional(FiltroResponsableAlertaId, out var resp)
            || !FormatosOperativos.TryParseUuidOpcional(FiltroReglaAlertaId, out var regla)
            || !FormatosOperativos.TryParseEntero(LimiteAlertasTexto, 1, 500, out var limite))
        {
            AvisarError("Verifique identificador opcionales de responsable/regla y el límite (1-500).");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token => Cliente.ConsultarAlertasCumplimientoAsync(
                new ConsultarAlertasCumplimientoSolicitud
                {
                    Estado = FiltroEstadoAlerta,
                    ResponsableId = resp,
                    ReglaId = regla,
                    Limite = limite,
                },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                TablaAlertas.Cargar(r.Alertas.Select(a => new FilaTexto(
                    a.CodigoRegla,
                    FechaVisible.Formatear(a.FechaCorteEvaluacion),
                    $"{a.ValorMedido} / {a.ValorLimite}",
                    a.Estado,
                    a.ResultadoUltimaEvaluacion,
                    a.AlertaCumplimientoId)));
                if (r.Alertas.FirstOrDefault() is { } primera && string.IsNullOrWhiteSpace(AlertaCumplimientoId))
                {
                    AlertaCumplimientoId = primera.AlertaCumplimientoId;
                    Canal.Operativo.UltimaAlertaCumplimientoId = primera.AlertaCumplimientoId;
                }

                AvisarExito($"Se encontraron {r.Alertas.Count} alerta(s) de cumplimiento.");
            },
            "No se pudieron consultar las alertas de cumplimiento.",
            ct,
            TablaAlertas.Limpiar);
    }

    [RelayCommand]
    private async Task GestionarAlertaAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(AlertaCumplimientoId, out var alerta)
            || !FormatosOperativos.TryParseUuid(ResponsableId, out var responsable)
            || string.IsNullOrWhiteSpace(AccionCorrectiva)
            || !FormatosOperativos.TryParseUuidOpcional(EvidenciaArchivoId, out var evidencia))
        {
            AvisarError("Verifique identificador de alerta, identificador de responsable y acción correctiva.");
            return;
        }

        var solicitud = new GestionarAlertaCumplimientoSolicitud
        {
            AlertaCumplimientoId = alerta.ToString("D"),
            ResponsableId = responsable.ToString("D"),
            AccionCorrectiva = AccionCorrectiva.Trim(),
            EvidenciaArchivoId = evidencia,
        };

        await EscribirAsync(
            "D12.GestionarAlertaCumplimiento",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.GestionarAlertaCumplimientoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Alerta is not null ? null : ErrorPorDefecto(r.Error, "No se pudo gestionar la alerta."),
            r =>
            {
                Canal.Operativo.UltimaAlertaCumplimientoId = r.Alerta.AlertaCumplimientoId;
                ResumenNormasAlertas = $"Alerta {r.Alerta.CodigoRegla} en estado {r.Alerta.Estado}.";
                AvisarExito("Gestión de alerta registrada.");
            },
            ct);
    }

    [RelayCommand]
    private void SolicitarCierreAlerta()
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(AlertaCumplimientoId, out var alerta)
            || string.IsNullOrWhiteSpace(JustificacionCierre)
            || !FormatosOperativos.TryParseUuidOpcional(EvidenciaArchivoId, out var evidencia))
        {
            AvisarError("Verifique identificador de alerta y justificación de cierre.");
            return;
        }

        var solicitud = new CerrarAlertaCumplimientoSolicitud
        {
            AlertaCumplimientoId = alerta.ToString("D"),
            JustificacionCierre = JustificacionCierre.Trim(),
            EvidenciaArchivoId = evidencia,
        };

        Confirmar(
            "Cerrar alerta de cumplimiento",
            $"Se cerrará la alerta {solicitud.AlertaCumplimientoId} verificando el cumplimiento normativo.",
            "Cerrar alerta",
            ct => EscribirAsync(
                "D12.CerrarAlertaCumplimiento",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.CerrarAlertaCumplimientoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito && r.Alerta is not null ? null : ErrorPorDefecto(r.Error, "No se pudo cerrar la alerta."),
                r =>
                {
                    ResumenNormasAlertas = $"Alerta {r.Alerta.CodigoRegla} cerrada ({r.Alerta.Estado}).";
                    AvisarExito("Alerta de cumplimiento cerrada.");
                },
                ct));
    }

    private static bool TryParsearArticulos(string texto, out List<ArticuloNormaDatos> lista)
    {
        lista = [];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        foreach (var linea in texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split('|', StringSplitOptions.TrimEntries);
            if (partes.Length < 2 || string.IsNullOrWhiteSpace(partes[0]) || string.IsNullOrWhiteSpace(partes[1]))
            {
                return false;
            }

            lista.Add(new ArticuloNormaDatos
            {
                Numero = partes[0],
                TextoResumen = partes[1],
                EstadoVigencia = "VIGENTE",
                Ambito = partes.Length >= 3 && !string.IsNullOrWhiteSpace(partes[2]) ? partes[2].ToUpperInvariant() : "EXPRESO_CAJAS",
            });
        }

        return true;
    }

    private static bool TryParsearDerogaciones(string texto, out List<DerogacionArticuloSolicitudDatos> lista)
    {
        lista = [];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        foreach (var linea in texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split('|', StringSplitOptions.TrimEntries);
            if (partes.Length != 2
                || !FormatosOperativos.TryParseUuid(partes[0], out var art)
                || !FormatosOperativos.TryParseFechaIso(partes[1], out var fecha))
            {
                return false;
            }

            lista.Add(new DerogacionArticuloSolicitudDatos
            {
                ArticuloId = art.ToString("D"),
                FechaDerogacion = fecha,
            });
        }

        return true;
    }

    private static bool TryParsearConflictos(string texto, out List<ConflictoNormativoDatos> lista)
    {
        lista = [];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        foreach (var linea in texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split('|', StringSplitOptions.TrimEntries);
            if (partes.Length != 8
                || !FormatosOperativos.TryParseUuid(partes[0], out var na)
                || !FormatosOperativos.TryParseUuid(partes[1], out var nb)
                || !FormatosOperativos.TryParseUuid(partes[4], out var np)
                || !FormatosOperativos.TryParseFechaIso(partes[6], out var fa))
            {
                return false;
            }

            lista.Add(new ConflictoNormativoDatos
            {
                NormaAId = na.ToString("D"),
                NormaBId = nb.ToString("D"),
                Materia = partes[2],
                Criterio = partes[3].ToUpperInvariant(),
                NormaPrevaleceId = np.ToString("D"),
                Fundamento = partes[5],
                FechaAnalisis = fa,
                AnalizadoPor = partes[7],
            });
        }

        return true;
    }

    private static bool TryParsearObligaciones(string texto, out List<ObligacionReporteDatos> lista)
    {
        lista = [];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        foreach (var linea in texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split('|', StringSplitOptions.TrimEntries);
            if (partes.Length != 7
                || !FormatosOperativos.TryParseUuid(partes[0], out var ente)
                || !FormatosOperativos.TryParseUuidOpcional(partes[1], out var est)
                || !FormatosOperativos.TryParseEntero(partes[5], 0, 365, out var plazo))
            {
                return false;
            }

            var item = new ObligacionReporteDatos
            {
                EnteId = ente.ToString("D"),
                EstructuraId = est,
                Codigo = partes[2],
                Periodicidad = partes[3].ToUpperInvariant(),
                PlazoDiasEvento = plazo,
                Formato = partes[6].ToUpperInvariant(),
            };
            if (!string.IsNullOrWhiteSpace(partes[4]))
            {
                if (!FormatosOperativos.TryParseEntero(partes[4], 1, 31, out var dia))
                {
                    return false;
                }

                item.DiaLimite = dia;
            }

            lista.Add(item);
        }

        return true;
    }

    private void LimpiarConsultaNormas()
    {
        TablaNormas.Limpiar();
        TablaArticulos.Limpiar();
        TablaObligaciones.Limpiar();
    }

    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarNormasCommand, ConsultarAlertasCommand);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarNormasCommand, ConsultarAlertasCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        FiltroEnteId = FiltroNormaId = FechaReferenciaNormas = EnteId = NormaSuperiorId = UbicacionCodificacion =
            NumeroNorma = TituloNorma = FechaExpedicion = VigenteDesde = VigenteHasta = RegistroOficial = UrlFuente =
            ArticulosTexto = DerogacionesTexto = ConflictosTexto = ObligacionesTexto = DerogarArticuloId =
            FechaDerogacion = DerogarNormaId = FiltroEstadoAlerta = FiltroResponsableAlertaId = FiltroReglaAlertaId =
            AlertaCumplimientoId = ResponsableId = AccionCorrectiva = EvidenciaArchivoId = JustificacionCierre =
            ResumenNormasAlertas = string.Empty;
        NivelJerarquicoTexto = "3";
        TipoNorma = "RESOLUCION";
        LimiteAlertasTexto = "50";
        SoloNormasVigentes = true;
        LimpiarConsultaNormas();
        TablaAlertas.Limpiar();
    }

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        ConsultarNormasCommand.CanExecute(null) ? ConsultarNormasCommand.ExecuteAsync(null) : Task.CompletedTask;
}
