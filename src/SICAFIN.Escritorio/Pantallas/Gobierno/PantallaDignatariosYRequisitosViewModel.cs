using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Gobierno;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario lateral para posesionar un dignatario u oficial de cumplimiento.</summary>
public sealed record FormularioPosesionarDignatario(PantallaDignatariosYRequisitosViewModel Pantalla);

/// <summary>Posesión, cese y verificación de requisitos de dignatarios.</summary>
public sealed partial class PantallaDignatariosYRequisitosViewModel : PantallaOperativaViewModel, IPantalla
{
    private ArchivoDigitalCargado? _respaldo;
    private string _dignatarioConsultado = string.Empty;
    private bool _asignandoSocio;

    /// <summary>Inicializa la pantalla conectando la selección de requisitos.</summary>
    public PantallaDignatariosYRequisitosViewModel(CanalServicio canal) : base(canal)
    {
        BuscadorSocio = new BuscadorSocioPredictivoViewModel(canal, SeleccionarSocioAsync, TextoSocioEditadoAsync);
        BuscadorSocio.PropertyChanged += AlEditarBuscadorSocio;
        TablaRequisitos.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                RequisitoId = id;
                VerifDignatarioId = _dignatarioConsultado;
            }
        };
    }

    /// <summary>Buscador predictivo de socio para posesionar.</summary>
    public BuscadorSocioPredictivoViewModel BuscadorSocio { get; }

    private Task SeleccionarSocioAsync(OpcionBusquedaSocio socio)
    {
        _asignandoSocio = true;
        try
        {
            MostrarCapturaSocio = false;
            SocioId = socio.SocioId;
            NombreSocioEncontrado = socio.NombreCompleto;
            IdentificacionSocioBusqueda = socio.Identificacion;
            BuscadorSocio.Texto = socio.Etiqueta;
        }
        finally
        {
            _asignandoSocio = false;
        }

        return Task.CompletedTask;
    }

    private Task TextoSocioEditadoAsync(string texto)
    {
        if (!_asignandoSocio && (!string.IsNullOrWhiteSpace(NombreSocioEncontrado) || !string.IsNullOrWhiteSpace(SocioId)))
        {
            NombreSocioEncontrado = string.Empty;
            SocioId = string.Empty;
        }

        return Task.CompletedTask;
    }

    private void AlEditarBuscadorSocio(object? sender, PropertyChangedEventArgs e)
    {
        if (!_asignandoSocio && e.PropertyName == nameof(BuscadorSocioPredictivoViewModel.Texto))
        {
            if (!string.IsNullOrWhiteSpace(NombreSocioEncontrado))
            {
                NombreSocioEncontrado = string.Empty;
                SocioId = string.Empty;
            }
        }
    }

    /// <inheritdoc />
    public string Titulo => "Dignatarios y requisitos";

    /// <inheritdoc />
    public string Modulo => "Gobierno";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.PosesionarDignatario, CatalogoPermisos.VerificarRequisitosDelCargo];


    private ServicioGobierno.ServicioGobiernoClient Cliente => Canal.Cliente<ServicioGobierno.ServicioGobiernoClient>();

    public IReadOnlyList<OpcionContrato> Cargos { get; } =
    [
        OpcionContrato.De(CargoDignatarioContrato.CargoDignatarioPresidente, "Presidente"),
        OpcionContrato.De(CargoDignatarioContrato.CargoDignatarioVicepresidente, "Vicepresidente"),
        OpcionContrato.De(CargoDignatarioContrato.CargoDignatarioSecretario, "Secretario"),
        OpcionContrato.De(CargoDignatarioContrato.CargoDignatarioVocal, "Vocal"),
        OpcionContrato.De(CargoDignatarioContrato.CargoDignatarioRepresentanteAsamblea, "Representante a la asamblea"),
        OpcionContrato.De(CargoDignatarioContrato.CargoDignatarioRepresentanteLegal, "Representante legal"),
        OpcionContrato.De(CargoDignatarioContrato.CargoDignatarioOficialCumplimiento, "Oficial de cumplimiento"),
    ];

    public IReadOnlyList<OpcionContrato> Calidades { get; } =
    [
        OpcionContrato.De(CalidadDignatarioContrato.CalidadDignatarioPrincipal, "Principal"),
        OpcionContrato.De(CalidadDignatarioContrato.CalidadDignatarioSuplente, "Suplente"),
    ];

    public IReadOnlyList<OpcionContrato> Motivos { get; } =
    [
        OpcionContrato.De(MotivoCeseDignatarioContrato.MotivoCeseFinPeriodo, "Fin del período"),
        OpcionContrato.De(MotivoCeseDignatarioContrato.MotivoCeseRenuncia, "Renuncia"),
        OpcionContrato.De(MotivoCeseDignatarioContrato.MotivoCeseRemocion, "Remoción"),
        OpcionContrato.De(MotivoCeseDignatarioContrato.MotivoCeseFallecimiento, "Fallecimiento"),
    ];

    public IReadOnlyList<OpcionContrato> Clasificaciones { get; } =
    [
        OpcionContrato.De(ClasificacionActaContrato.ClasificacionActaPublica, "Pública"),
        OpcionContrato.De(ClasificacionActaContrato.ClasificacionActaInterna, "Interna"),
        OpcionContrato.De(ClasificacionActaContrato.ClasificacionActaConfidencial, "Confidencial"),
    ];

    public IReadOnlyList<OpcionContrato> ModalidadesOficial { get; } =
    [
        OpcionContrato.De(ModalidadOficialCumplimientoContrato.ModalidadOficialInterno, "Interno"),
        OpcionContrato.De(ModalidadOficialCumplimientoContrato.ModalidadOficialTercerizado, "Tercerizado"),
    ];

    public IReadOnlyList<OpcionContrato> CalidadesOficial { get; } =
    [
        OpcionContrato.De(CalidadOficialCumplimientoContrato.CalidadOficialTitular, "Titular"),
        OpcionContrato.De(CalidadOficialCumplimientoContrato.CalidadOficialTemporal, "Temporal"),
    ];

    public TablaTextoViewModel TablaRequisitos { get; } = new("REQUISITO", "CARGO", "VIGENTE DESDE", "VIGENTE HASTA", "ESTADO");

    // Consulta
    [ObservableProperty] public partial string DignatarioConsultaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenComposicion { get; private set; } = string.Empty;

    // Verificación
    [NotifyPropertyChangedFor(nameof(ResumenVerifDignatario))]
    [ObservableProperty] public partial string VerifDignatarioId { get; set; } = string.Empty;
    [NotifyPropertyChangedFor(nameof(ResumenRequisito))]
    [ObservableProperty] public partial string RequisitoId { get; set; } = string.Empty;
    [ObservableProperty] public partial bool Cumple { get; set; } = true;
    [ObservableProperty] public partial string Observacion { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? Clasificacion { get; set; }
    [ObservableProperty] public partial string PoliticaRetencionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ConservarHasta { get; set; } = string.Empty;
    [ObservableProperty] public partial string? NombreRespaldo { get; private set; }

    // Posesión
    [ObservableProperty] public partial string OrganoId { get; set; } = string.Empty;
    [NotifyPropertyChangedFor(nameof(ResumenSocio))]
    [ObservableProperty] public partial string SocioId { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsOficialCumplimiento))]
    public partial OpcionContrato? Cargo { get; set; }
    [ObservableProperty] public partial OpcionContrato? Calidad { get; set; }
    [ObservableProperty] public partial string FechaPosesion { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaEleccion { get; set; } = string.Empty;
    [ObservableProperty] public partial string CaucionTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResolucionEleccionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResolucionDesignacionId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? ModalidadOficial { get; set; }
    [ObservableProperty] public partial OpcionContrato? CalidadOficial { get; set; }
    [ObservableProperty] public partial string NumeroCalificacionSeps { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaCalificacionSeps { get; set; } = string.Empty;
    [ObservableProperty] public partial string CodigoUafe { get; set; } = string.Empty;
    [NotifyPropertyChangedFor(nameof(ResumenContraparte))]
    [ObservableProperty] public partial string ContraparteId { get; set; } = string.Empty;
    [NotifyPropertyChangedFor(nameof(ResumenPersona))]
    [ObservableProperty] public partial string PersonaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string HorasCapacitacionTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaVerificacionImpedimentos { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaSeparacionAnterior { get; set; } = string.Empty;
    [ObservableProperty] public partial string ArchivoInformeFinAnteriorId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaAvisoSalidaSepsAnterior { get; set; } = string.Empty;
    [ObservableProperty] public partial string ArchivoAvisoSalidaSepsAnteriorId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaAvisoSalidaUafeAnterior { get; set; } = string.Empty;
    [ObservableProperty] public partial string ArchivoAvisoSalidaUafeAnteriorId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenPosesion { get; private set; } = string.Empty;

    // Cese
    [ObservableProperty] public partial string CeseOrganoId { get; set; } = string.Empty;
    [NotifyPropertyChangedFor(nameof(ResumenCeseDignatario))]
    [ObservableProperty] public partial string CeseDignatarioId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaCese { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? Motivo { get; set; }
    [ObservableProperty] public partial string ArchivoInformeFinId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaAvisoSeps { get; set; } = string.Empty;
    [ObservableProperty] public partial string ArchivoAvisoSepsId { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaAvisoUafe { get; set; } = string.Empty;
    [ObservableProperty] public partial string ArchivoAvisoUafeId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenCese { get; private set; } = string.Empty;

    /// <summary>Indica si se deben capturar los datos regulatorios del oficial de cumplimiento.</summary>
    public bool EsOficialCumplimiento =>
        Cargo?.Valor == (int)CargoDignatarioContrato.CargoDignatarioOficialCumplimiento;

    [RelayCommand]
    private void AbrirPosesionarDignatario()
    {
        if (PuedeEditar)
        {
            AbrirDrawerFlotante(new FormularioPosesionarDignatario(this));
        }
    }

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var operativo = Canal.Operativo;
        DignatarioConsultaId = operativo.UltimoDignatarioId ?? string.Empty;
        VerifDignatarioId = CeseDignatarioId = DignatarioConsultaId;
        OrganoId = CeseOrganoId = operativo.UltimoOrganoId ?? string.Empty;
        BuscarSocioCommand.Cancel();
        IdentificacionSocioBusqueda = NombreSocioEncontrado = string.Empty;
        MostrarCapturaSocio = false;
        SocioId = operativo.UltimoSocioId ?? string.Empty;
    }

    partial void OnDignatarioConsultaIdChanged(string value)
    {
        ConsultarRequisitosCommand.Cancel();
        _dignatarioConsultado = string.Empty;
        RequisitoId = VerifDignatarioId = string.Empty;
        LimpiarConsulta();
    }

    [RelayCommand]
    private async Task ConsultarRequisitosAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseUuid(DignatarioConsultaId, out var dignatario))
        {
            AvisarError("Ingrese el identificador del dignatario. El servidor no ofrece un listado general de dignatarios.");
            return;
        }

        await LeerAsync(
            token => Cliente.ConsultarRequisitosDignatarioAsync(
                new ConsultarRequisitosDignatarioSolicitud { DignatarioId = dignatario.ToString("D") },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                Canal.Operativo.UltimoDignatarioId = r.DignatarioId;
                Canal.Operativo.UltimoOrganoId = r.OrganoId;
                _dignatarioConsultado = r.DignatarioId;
                VerifDignatarioId = CeseDignatarioId = r.DignatarioId;
                CeseOrganoId = r.OrganoId;
                RequisitoId = string.Empty;
                var filas = r.RequisitosVigentes.Select(x => Fila(x, "Vigente"))
                    .Concat(r.RequisitosPendientes.Select(x => Fila(x, "Pendiente")));
                TablaRequisitos.Cargar(filas);
                var c = r.ComposicionOrgano;
                ResumenComposicion = $"Cargo {r.CargoDignatario} · Grupo {r.CodigoGrupo} · Fecha operativa {FechaVisible.Formatear(r.FechaOperativa)}" +
                    (c is { Evaluable: true }
                        ? $" · Composición del órgano: {(c.Cumple ? "cumple" : "no cumple")} ({c.Principales} principales y {c.Suplentes} suplentes de {c.Exigidos} exigidos)"
                        : " · Composición del órgano no evaluable");
                AvisarExito("Requisitos consultados.");
            },
            "No se pudieron consultar los requisitos del dignatario.",
            ct,
            LimpiarConsulta);
    }

    private static FilaTexto Fila(RequisitoCargoContrato x, string estado) =>
        new(x.Requisito, x.CargoNormativo, x.VigenteDesde, x.VigenteHasta, estado, x.RequisitoId);

    [RelayCommand]
    private Task ElegirRespaldoAsync(CancellationToken ct) =>
        ElegirArchivoAsync(archivo =>
        {
            _respaldo = archivo;
            NombreRespaldo = archivo.Nombre;
        }, ct);

    [RelayCommand]
    private void QuitarRespaldo()
    {
        _respaldo = null;
        NombreRespaldo = null;
    }

    [RelayCommand]
    private async Task VerificarRequisitoAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(VerifDignatarioId, out var dignatario)
            || !FormatosOperativos.TryParseUuid(RequisitoId, out var requisito)
            || !FormatosOperativos.TryParseFechaIsoOpcional(ConservarHasta, out var conservar))
        {
            AvisarError("Verifique los identificadores del dignatario y del requisito, y la fecha de conservación (DD/MM/AAAA).");
            return;
        }

        var solicitud = new VerificarRequisitoSolicitud
        {
            DignatarioId = dignatario.ToString("D"),
            RequisitoId = requisito.ToString("D"),
            Cumple = Cumple,
            Observacion = Observacion.Trim(),
        };
        if (_respaldo is { } archivo)
        {
            if (Clasificacion is not { } clasificacion
                || !FormatosOperativos.TryParseUuid(PoliticaRetencionId, out var politica))
            {
                AvisarError("Para adjuntar el respaldo indique su clasificación y el identificador de la política de retención.");
                return;
            }

            solicitud.Respaldo = new RespaldoRequisitoContrato
            {
                NombreArchivo = archivo.Nombre,
                Clasificacion = clasificacion.Como<ClasificacionActaContrato>(),
                Contenido = archivo.Contenido,
                HuellaSha256Esperada = archivo.HuellaSha256,
                TamanoBytesDeclarado = archivo.TamanoBytes,
                PoliticaRetencionId = politica.ToString("D"),
                ConservarHasta = conservar,
            };
        }
        else if (Cumple)
        {
            AvisarError("Para registrar que el requisito se cumple, adjunte el respaldo documental.");
            return;
        }

        await EscribirAsync(
            "D4.VerificarRequisito",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.VerificarRequisitoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Verificacion is not null ? null : ErrorPorDefecto(r.Error, "No se pudo registrar la verificación."),
            r =>
            {
                Canal.Operativo.UltimoDignatarioId = r.Verificacion.DignatarioId;
                DignatarioConsultaId = r.Verificacion.DignatarioId;
                QuitarRespaldo();
                AvisarExito($"Verificación registrada ({r.Verificacion.VerificacionId}). Pendientes: {r.Verificacion.RequisitosPendientes.Count}.");
            },
            ct);
    }

    [RelayCommand]
    private async Task PosesionarAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (Cargo is not { } cargo || Calidad is not { } calidad
            || !FormatosOperativos.TryParseUuid(OrganoId, out var organo)
            || !FormatosOperativos.TryParseUuid(SocioId, out var socio)
            || !FormatosOperativos.TryParseFechaIso(FechaPosesion, out var posesion)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaEleccion, out var eleccion)
            || !FormatosOperativos.TryParseUuidOpcional(ResolucionEleccionId, out var resolucion))
        {
            AvisarError("Verifique órgano, socio, cargo, calidad y las fechas (DD/MM/AAAA).");
            return;
        }

        var solicitud = new PosesionarDignatarioSolicitud
        {
            OrganoId = organo.ToString("D"),
            SocioId = socio.ToString("D"),
            Cargo = cargo.Como<CargoDignatarioContrato>(),
            Calidad = calidad.Como<CalidadDignatarioContrato>(),
            FechaPosesion = posesion,
            FechaEleccion = eleccion,
            ResolucionEleccionId = resolucion,
        };
        if (!string.IsNullOrWhiteSpace(CaucionTexto))
        {
            if (!FormatosOperativos.TryParseCentavos(CaucionTexto, out var caucion))
            {
                AvisarError("La caución debe ser un monto válido en dólares.");
                return;
            }

            solicitud.CaucionCentavos = caucion;
        }

        if (EsOficialCumplimiento)
        {
            if (!TryCrearOficial(out var oficial))
            {
                return;
            }

            solicitud.OficialCumplimiento = oficial;
        }

        await EscribirAsync(
            "D4.PosesionarDignatario",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.PosesionarDignatarioAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Dignatario is not null ? null : ErrorPorDefecto(r.Error, "No se pudo registrar la posesión."),
            r =>
            {
                var d = r.Dignatario;
                Canal.Operativo.UltimoDignatarioId = d.DignatarioId;
                Canal.Operativo.UltimoOrganoId = d.OrganoId;
                DignatarioConsultaId = d.DignatarioId;
                VerifDignatarioId = CeseDignatarioId = d.DignatarioId;
                CeseOrganoId = d.OrganoId;
                ResumenPosesion = $"Dignatario posesionado el {FechaVisible.Formatear(d.FechaPosesion)}. Límite de registro en la SEPS: {FechaVisible.Formatear(d.FechaLimiteRegistroSeps)}." +
                    (d.ActaPosesion is { } acta ? $" Acta {acta.NumeroActa}: {acta.TextoActa}" : string.Empty);
                CerrarFormularioFlotanteAlExito();
                AvisarExito("Posesión registrada.");
            },
            ct);
    }

    private bool TryCrearOficial(out DesignacionOficialCumplimientoContrato oficial)
    {
        oficial = new DesignacionOficialCumplimientoContrato();
        if (ModalidadOficial is not { } modalidad || CalidadOficial is not { } calidad
            || !FormatosOperativos.TryParseUuid(ResolucionDesignacionId, out var resolucion)
            || !FormatosOperativos.TryParseFechaIso(FechaCalificacionSeps, out var calificacion)
            || !FormatosOperativos.TryParseUuidOpcional(ContraparteId, out var contraparte)
            || !FormatosOperativos.TryParseUuidOpcional(PersonaId, out var persona)
            || !FormatosOperativos.TryParseEntero(HorasCapacitacionTexto, 0, 10_000, out var horas)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaVerificacionImpedimentos, out var impedimentos)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaSeparacionAnterior, out var separacion)
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoInformeFinAnteriorId, out var informeFin)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaAvisoSalidaSepsAnterior, out var avisoSeps)
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoAvisoSalidaSepsAnteriorId, out var archivoSeps)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaAvisoSalidaUafeAnterior, out var avisoUafe)
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoAvisoSalidaUafeAnteriorId, out var archivoUafe))
        {
            AvisarError("Verifique los datos del oficial de cumplimiento: resolución, calificación SEPS, horas de capacitación y fechas (DD/MM/AAAA).");
            return false;
        }

        oficial = new DesignacionOficialCumplimientoContrato
        {
            ResolucionDesignacionId = resolucion.ToString("D"),
            Modalidad = modalidad.Como<ModalidadOficialCumplimientoContrato>(),
            Calidad = calidad.Como<CalidadOficialCumplimientoContrato>(),
            NumeroCalificacionSeps = NumeroCalificacionSeps.Trim(),
            FechaCalificacionSeps = calificacion,
            CodigoUafe = CodigoUafe.Trim(),
            ContraparteId = contraparte,
            PersonaId = persona,
            HorasCapacitacionPla = horas,
            FechaVerificacionImpedimentos = impedimentos,
            FechaSeparacionAnterior = separacion,
            ArchivoInformeFinAnteriorId = informeFin,
            FechaAvisoSalidaSepsAnterior = avisoSeps,
            ArchivoAvisoSalidaSepsAnteriorId = archivoSeps,
            FechaAvisoSalidaUafeAnterior = avisoUafe,
            ArchivoAvisoSalidaUafeAnteriorId = archivoUafe,
        };
        return true;
    }

    [RelayCommand]
    private void SolicitarCese()
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (Motivo is not { } motivo
            || !FormatosOperativos.TryParseUuid(CeseOrganoId, out var organo)
            || !FormatosOperativos.TryParseUuid(CeseDignatarioId, out var dignatario)
            || !FormatosOperativos.TryParseFechaIso(FechaCese, out var fecha)
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoInformeFinId, out var informe)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaAvisoSeps, out var avisoSeps)
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoAvisoSepsId, out var archivoSeps)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaAvisoUafe, out var avisoUafe)
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoAvisoUafeId, out var archivoUafe))
        {
            AvisarError("Verifique órgano, dignatario, fecha de cese (DD/MM/AAAA) y motivo.");
            return;
        }

        var solicitud = new CesarDignatarioSolicitud
        {
            OrganoId = organo.ToString("D"),
            DignatarioId = dignatario.ToString("D"),
            FechaCese = fecha,
            MotivoCese = motivo.Como<MotivoCeseDignatarioContrato>(),
            ArchivoInformeFinId = informe,
            FechaAvisoSalidaSeps = avisoSeps,
            ArchivoAvisoSalidaSepsId = archivoSeps,
            FechaAvisoSalidaUafe = avisoUafe,
            ArchivoAvisoSalidaUafeId = archivoUafe,
        };

        Confirmar(
            "Cesar dignatario",
            $"Se registrará el cese del dignatario {solicitud.DignatarioId} el {FechaVisible.Formatear(fecha)} por {motivo.Etiqueta.ToLower(CultureInfo.GetCultureInfo("es-EC"))}. Esta acción queda en la bitácora.",
            "Registrar cese",
            ct => EscribirAsync(
                "D4.CesarDignatario",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.CesarDignatarioAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito && r.Dignatario is not null ? null : ErrorPorDefecto(r.Error, "No se pudo registrar el cese."),
                r =>
                {
                    var d = r.Dignatario;
                    ResumenCese = $"Cese registrado el {FechaVisible.Formatear(d.FechaCese)}." +
                        (string.IsNullOrEmpty(d.FechaLimiteAvisoSalidaOc) ? string.Empty : $" Aviso de salida del oficial hasta {FechaVisible.Formatear(d.FechaLimiteAvisoSalidaOc)}.") +
                        (string.IsNullOrEmpty(d.FechaLimiteDesignacionReemplazoOc) ? string.Empty : $" Reemplazo hasta {FechaVisible.Formatear(d.FechaLimiteDesignacionReemplazoOc)}.");
                    AvisarExito("Cese registrado.");
                },
                ct));
    }

    private void LimpiarConsulta()
    {
        TablaRequisitos.Limpiar();
        ResumenComposicion = string.Empty;
    }

    protected override void AlCambiarUsuario()
    {
        OrganosDisponibles = OrganosCeseDisponibles = [];
        ResolucionesEleccion = [new(string.Empty, "Sin resolución vinculada")];
        ResolucionesDesignacion = [];
        PoliticasDisponibles = CatalogoPoliticasRetencion.Predeterminadas;
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarRequisitosCommand);
        ElegirRespaldoCommand.Cancel();
        QuitarRespaldo();
    }

    protected override void AlLiberar()
    {
        BuscadorSocio.PropertyChanged -= AlEditarBuscadorSocio;
        CancelarConsultaActiva(ConsultarRequisitosCommand);
        ElegirRespaldoCommand.Cancel();
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        BuscarPersonaCommand.Cancel();
        IdentificacionPersonaBusqueda = NombrePersonaEncontrado = string.Empty;
        MostrarCapturaPersona = false;
        BuscarSocioCommand.Cancel();
        _asignandoSocio = true;
        try
        {
            BuscadorSocio.Texto = string.Empty;
        }
        finally
        {
            _asignandoSocio = false;
        }
        IdentificacionSocioBusqueda = NombreSocioEncontrado = string.Empty;
        MostrarCapturaSocio = false;
        ResolucionDesignacionSeleccionada = null;
        ResolucionEleccionSeleccionada = null;
        OrganoCeseSeleccionado = null;
        OrganoSeleccionado = null;
        PoliticaSeleccionada = null;
        DignatarioConsultaId = VerifDignatarioId = RequisitoId = Observacion = PoliticaRetencionId = ConservarHasta =
            OrganoId = SocioId = FechaPosesion = FechaEleccion = CaucionTexto = ResolucionEleccionId =
            ResolucionDesignacionId = NumeroCalificacionSeps = FechaCalificacionSeps = CodigoUafe = ContraparteId =
            PersonaId = HorasCapacitacionTexto = FechaVerificacionImpedimentos = FechaSeparacionAnterior =
            ArchivoInformeFinAnteriorId = FechaAvisoSalidaSepsAnterior = ArchivoAvisoSalidaSepsAnteriorId =
            FechaAvisoSalidaUafeAnterior = ArchivoAvisoSalidaUafeAnteriorId = CeseOrganoId = CeseDignatarioId =
            FechaCese = ArchivoInformeFinId = FechaAvisoSeps = ArchivoAvisoSepsId = FechaAvisoUafe =
            ArchivoAvisoUafeId = ResumenPosesion = ResumenCese = string.Empty;
        Clasificacion = Cargo = Calidad = ModalidadOficial = CalidadOficial = Motivo = null;
        Cumple = true;
        QuitarRespaldo();
        LimpiarConsulta();
    }

    /// <summary>Opciones disponibles para el formulario.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OpcionPoliticaRetencion> PoliticasDisponibles { get; private set; } = CatalogoPoliticasRetencion.Predeterminadas;

    /// <summary>Opción elegida en el formulario.</summary>
    [ObservableProperty]
    public partial OpcionPoliticaRetencion? PoliticaSeleccionada { get; set; }

    partial void OnPoliticaSeleccionadaChanged(OpcionPoliticaRetencion? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.PoliticaId) || string.IsNullOrWhiteSpace(PoliticaRetencionId)))
        {
            PoliticaRetencionId = value.PoliticaId;
        }
    }


    /// <summary>Opciones disponibles para el formulario.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OpcionOrganoCatalogo> OrganosDisponibles { get; private set; } = [];

    /// <summary>Opción elegida en el formulario.</summary>
    [ObservableProperty]
    public partial OpcionOrganoCatalogo? OrganoSeleccionado { get; set; }

    partial void OnOrganoSeleccionadoChanged(OpcionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.OrganoId) || string.IsNullOrWhiteSpace(OrganoId)))
        {
            OrganoId = value.OrganoId;
        }
    }


    partial void OnOrganoIdChanged(string value) =>
        OrganoSeleccionado = OrganosDisponibles.FirstOrDefault(opcion => opcion.OrganoId == value);


    /// <summary>Opciones disponibles para el formulario.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OpcionOrganoCatalogo> OrganosCeseDisponibles { get; private set; } = [];

    /// <summary>Opción elegida en el formulario.</summary>
    [ObservableProperty]
    public partial OpcionOrganoCatalogo? OrganoCeseSeleccionado { get; set; }

    partial void OnOrganoCeseSeleccionadoChanged(OpcionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.OrganoId) || string.IsNullOrWhiteSpace(CeseOrganoId)))
        {
            CeseOrganoId = value.OrganoId;
        }
    }


    partial void OnCeseOrganoIdChanged(string value) =>
        OrganoCeseSeleccionado = OrganosCeseDisponibles.FirstOrDefault(opcion => opcion.OrganoId == value);


    /// <summary>Opciones disponibles para el formulario.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OpcionResolucionOrganoCatalogo> ResolucionesEleccion { get; private set; } = [new(string.Empty, "Sin resolución vinculada")];

    /// <summary>Opción elegida en el formulario.</summary>
    [ObservableProperty]
    public partial OpcionResolucionOrganoCatalogo? ResolucionEleccionSeleccionada { get; set; }

    partial void OnResolucionEleccionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? oldValue, OpcionResolucionOrganoCatalogo? newValue)
    {
        if (newValue is not null && (!string.IsNullOrWhiteSpace(newValue.ResolucionId) || string.IsNullOrWhiteSpace(ResolucionEleccionId)))
        {
            ResolucionEleccionId = newValue.ResolucionId;
        }
        else if (newValue is not null && oldValue is not null && ResolucionEleccionId == oldValue.ResolucionId)
        {
            ResolucionEleccionId = string.Empty;
        }
    }


    /// <summary>Opciones disponibles para el formulario.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OpcionResolucionOrganoCatalogo> ResolucionesDesignacion { get; private set; } = [];

    /// <summary>Opción elegida en el formulario.</summary>
    [ObservableProperty]
    public partial OpcionResolucionOrganoCatalogo? ResolucionDesignacionSeleccionada { get; set; }

    partial void OnResolucionDesignacionSeleccionadaChanged(OpcionResolucionOrganoCatalogo? value)
    {
        if (value is not null && (!string.IsNullOrWhiteSpace(value.ResolucionId) || string.IsNullOrWhiteSpace(ResolucionDesignacionId)))
        {
            ResolucionDesignacionId = value.ResolucionId;
        }
    }


    /// <summary>Cédula o RUC para buscar en el registro de personas.</summary>
    [ObservableProperty]
    public partial string IdentificacionSocioBusqueda { get; set; } = string.Empty;

    /// <summary>Nombre de la persona encontrada.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenSocio))]
    public partial string NombreSocioEncontrado { get; private set; } = string.Empty;

    /// <summary>Persona vinculada al formulario.</summary>
    public string ResumenSocio => string.IsNullOrWhiteSpace(SocioId)
        ? "Sin socio seleccionado."
        : string.IsNullOrWhiteSpace(NombreSocioEncontrado) ? "Socio para posesionar seleccionado." : NombreSocioEncontrado;

    partial void OnIdentificacionSocioBusquedaChanged(string value)
    {
        BuscarSocioCommand.Cancel();
        MostrarCapturaSocio = false;
        if (!string.IsNullOrWhiteSpace(NombreSocioEncontrado))
        {
            NombreSocioEncontrado = string.Empty;
            SocioId = string.Empty;
        }
    }

    [RelayCommand]
    private async Task BuscarSocioAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var documento = IdentificacionSocioBusqueda.Trim();
        if (documento.Length is not (10 or 13) || !documento.All(char.IsAsciiDigit))
        {
            PublicarAviso(TipoNotificacion.Advertencia, "Ingrese una cédula o RUC válido.");
            return;
        }

        SocioId = NombreSocioEncontrado = string.Empty;
        var tipoDocumento = documento.Length == 13 ? "R" : "C";
        var (persona, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
            Canal, tipoDocumento, documento, Plazo(), ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        if (persona is null || !persona.EsSocio || string.IsNullOrWhiteSpace(persona.SocioId))
        {
            MostrarCapturaSocio = aviso is not null;
            PublicarAviso(TipoNotificacion.Advertencia, aviso ?? "No se encontró un socio con esa identificación.");
            return;
        }

        MostrarCapturaSocio = false;
        SocioId = persona.SocioId;
        NombreSocioEncontrado = persona.NombreCompleto;
    }


    /// <summary>Cédula o RUC para buscar en el registro de personas.</summary>
    [ObservableProperty]
    public partial string IdentificacionPersonaBusqueda { get; set; } = string.Empty;

    /// <summary>Nombre de la persona encontrada.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPersona))]
    public partial string NombrePersonaEncontrado { get; private set; } = string.Empty;

    /// <summary>Persona vinculada al formulario.</summary>
    public string ResumenPersona => string.IsNullOrWhiteSpace(PersonaId)
        ? "Sin persona seleccionada."
        : string.IsNullOrWhiteSpace(NombrePersonaEncontrado) ? "Persona oficial de cumplimiento seleccionado." : NombrePersonaEncontrado;

    partial void OnIdentificacionPersonaBusquedaChanged(string value)
    {
        BuscarPersonaCommand.Cancel();
        MostrarCapturaPersona = false;
        if (!string.IsNullOrWhiteSpace(NombrePersonaEncontrado))
        {
            NombrePersonaEncontrado = string.Empty;
            PersonaId = string.Empty;
        }
    }

    [RelayCommand]
    private async Task BuscarPersonaAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var documento = IdentificacionPersonaBusqueda.Trim();
        if (documento.Length is not (10 or 13) || !documento.All(char.IsAsciiDigit))
        {
            PublicarAviso(TipoNotificacion.Advertencia, "Ingrese una cédula o RUC válido.");
            return;
        }

        PersonaId = NombrePersonaEncontrado = string.Empty;
        var tipoDocumento = documento.Length == 13 ? "R" : "C";
        var (persona, aviso) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
            Canal, tipoDocumento, documento, Plazo(), ct);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }

        if (persona is null || string.IsNullOrWhiteSpace(persona.PersonaId))
        {
            MostrarCapturaPersona = aviso is not null;
            PublicarAviso(TipoNotificacion.Advertencia, aviso ?? "No se encontró una persona con esa identificación.");
            return;
        }

        MostrarCapturaPersona = false;
        PersonaId = persona.PersonaId;
        NombrePersonaEncontrado = persona.NombreCompleto;
    }


    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenVerifDignatario => string.IsNullOrWhiteSpace(VerifDignatarioId)
        ? "Consulte un dignatario o cargue el último de la sesión."
        : "Dignatario consultado para verificar requisitos.";


    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenRequisito => string.IsNullOrWhiteSpace(RequisitoId)
        ? "Seleccione el requisito en la tabla."
        : "Requisito seleccionado para verificar.";


    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenContraparte => string.IsNullOrWhiteSpace(ContraparteId)
        ? "Sin contraparte explícita. Se usa la contraparte vigente de la persona, si existe."
        : "Contraparte de la sesión vinculada.";


    [RelayCommand]
    private void AlternarContraparteSesion()
    {
        if (!string.IsNullOrWhiteSpace(ContraparteId))
        {
            ContraparteId = string.Empty;
        }
        else if (Canal.Operativo.UltimaContraparteId is { Length: > 0 } contraparte)
        {
            ContraparteId = contraparte;
        }
        else
        {
            PublicarAviso(TipoNotificacion.Advertencia, "No hay una contraparte disponible en la sesión.");
        }
    }

    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var version = VersionSesion;
        var organosTask = ConsultasRapidasCanal.ListarOrganosAsync(Canal, Plazo(), ct);
        var resolucionesTask = ConsultasRapidasCanal.ListarSesionesYResolucionesAsync(Canal, Plazo(), ct);
        var politicasTask = ConsultasRapidasCanal.ListarPoliticasRetencionAsync(Canal, Plazo(), ct);
        await Task.WhenAll(organosTask, resolucionesTask, politicasTask);
        if (ct.IsCancellationRequested || !EsSesionVigente(version))
        {
            return;
        }


        var (organos, avisoOrganos) = await organosTask;
        OrganosDisponibles = OrganosCeseDisponibles = organos;
        OrganoSeleccionado = organos.FirstOrDefault(opcion => opcion.OrganoId == OrganoId);
        OrganoCeseSeleccionado = organos.FirstOrDefault(opcion => opcion.OrganoId == CeseOrganoId);

        var (_, resoluciones, avisoResoluciones) = await resolucionesTask;
        ResolucionesEleccion = [new(string.Empty, "Sin resolución vinculada"), .. resoluciones];
        ResolucionesDesignacion = resoluciones;
        PoliticasDisponibles = await politicasTask;

        if (!string.IsNullOrWhiteSpace(avisoOrganos))
        {
            PublicarAviso(TipoNotificacion.Advertencia, avisoOrganos);
        }

        if (!string.IsNullOrWhiteSpace(avisoResoluciones))
        {
            PublicarAviso(TipoNotificacion.Advertencia, avisoResoluciones);
        }
    }


    /// <summary>Resumen de la referencia usada en la operación.</summary>
    public string ResumenCeseDignatario => string.IsNullOrWhiteSpace(CeseDignatarioId)
        ? "Cargue un dignatario desde la consulta o la sesión."
        : "Dignatario seleccionado para cese.";


    /// <summary>Ofrece la referencia manual si la consulta no está disponible.</summary>
    [ObservableProperty]
    public partial bool MostrarCapturaSocio { get; private set; }


    /// <summary>Ofrece la referencia manual si la consulta no está disponible.</summary>
    [ObservableProperty]
    public partial bool MostrarCapturaPersona { get; private set; }

}
