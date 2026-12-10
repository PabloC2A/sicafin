using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Gobierno;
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

    /// <summary>Inicializa la pantalla conectando la selección de requisitos.</summary>
    public PantallaDignatariosYRequisitosViewModel(CanalServicio canal) : base(canal)
    {
        TablaRequisitos.FilaSeleccionada += fila =>
        {
            if (fila.Id is { Length: > 0 } id)
            {
                RequisitoId = id;
                if (FormatosOperativos.TryParseUuid(DignatarioConsultaId, out _))
                {
                    VerifDignatarioId = DignatarioConsultaId.Trim();
                }
            }
        };
    }

    /// <inheritdoc />
    public string Titulo => "Dignatarios y requisitos";

    /// <inheritdoc />
    public string Modulo => "Gobierno";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = ["d4.posesionar_dignatario", "d4.verificar_requisitos_del_cargo"];

    internal override string RolRequerido => "SECRETARIO";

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
    [ObservableProperty] public partial string VerifDignatarioId { get; set; } = string.Empty;
    [ObservableProperty] public partial string RequisitoId { get; set; } = string.Empty;
    [ObservableProperty] public partial bool Cumple { get; set; } = true;
    [ObservableProperty] public partial string Observacion { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? Clasificacion { get; set; }
    [ObservableProperty] public partial string PoliticaRetencionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ConservarHasta { get; set; } = string.Empty;
    [ObservableProperty] public partial string? NombreRespaldo { get; private set; }

    // Posesión
    [ObservableProperty] public partial string OrganoId { get; set; } = string.Empty;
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
    [ObservableProperty] public partial string ContraparteId { get; set; } = string.Empty;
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
        DignatarioConsultaId = VerifDignatarioId = CeseDignatarioId = operativo.UltimoDignatarioId ?? string.Empty;
        OrganoId = CeseOrganoId = operativo.UltimoOrganoId ?? string.Empty;
        SocioId = operativo.UltimoSocioId ?? string.Empty;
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
                DignatarioConsultaId = VerifDignatarioId = CeseDignatarioId = d.DignatarioId;
                ResumenPosesion = $"Dignatario {d.DignatarioId} posesionado el {FechaVisible.Formatear(d.FechaPosesion)}. Límite de registro en la SEPS: {FechaVisible.Formatear(d.FechaLimiteRegistroSeps)}." +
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
        base.AlCambiarUsuario();
        CancelarConsultaActiva(ConsultarRequisitosCommand);
        ElegirRespaldoCommand.Cancel();
        QuitarRespaldo();
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(ConsultarRequisitosCommand);
        ElegirRespaldoCommand.Cancel();
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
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
}
