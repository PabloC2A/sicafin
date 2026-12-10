using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.PrevencionLavado;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Debida diligencia, formulario Conozca a su socio y control de lavado en efectivo.</summary>
public sealed partial class PantallaDebidaDiligenciaYLicitudViewModel(CanalServicio canal)
    : PantallaOperativaViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public string Titulo => "Debida diligencia y licitud";

    /// <inheritdoc />
    public string Modulo => "Cumplimiento";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = ["d11.aplicar_debida_diligencia"];

    internal override string RolRequerido => "OFICIAL_CUMPLIMIENTO";

    private ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient Cliente =>
        Canal.Cliente<ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient>();

    public IReadOnlyList<OpcionContrato> RolesContraparte { get; } =
    [
        OpcionContrato.De(TipoRolContraparteContrato.TipoRolContraparteSocio, "Socio"),
        OpcionContrato.De(TipoRolContraparteContrato.TipoRolContraparteDignatario, "Dignatario"),
        OpcionContrato.De(TipoRolContraparteContrato.TipoRolContraparteEmpleado, "Empleado"),
        OpcionContrato.De(TipoRolContraparteContrato.TipoRolContraparteProveedor, "Proveedor"),
    ];

    public IReadOnlyList<OpcionContrato> TiposDiligencia { get; } =
    [
        OpcionContrato.De(TipoDiligenciaContrato.TipoDiligenciaSimplificada, "Simplificada"),
        OpcionContrato.De(TipoDiligenciaContrato.TipoDiligenciaReforzada, "Reforzada"),
    ];

    public IReadOnlyList<OpcionContrato> CategoriasPep { get; } =
    [
        OpcionContrato.De(CategoriaDeclaracionPepContrato.CategoriaDeclaracionPepNacional, "PEP nacional"),
        OpcionContrato.De(CategoriaDeclaracionPepContrato.CategoriaDeclaracionPepExtranjero, "PEP extranjero"),
        OpcionContrato.De(CategoriaDeclaracionPepContrato.CategoriaDeclaracionPepIntensificada, "Intensificada"),
    ];

    public IReadOnlyList<OpcionContrato> FormasLicitud { get; } =
    [
        OpcionContrato.De(FormaLicitudContrato.FormaLicitudEfectivo, "Efectivo"),
        OpcionContrato.De(FormaLicitudContrato.FormaLicitudTransferencia, "Transferencia"),
    ];

    // Tab 0: Iniciar diligencia
    [ObservableProperty] public partial string PersonaId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? RolContraparte { get; set; }
    [ObservableProperty] public partial OpcionContrato? TipoDiligencia { get; set; }
    [ObservableProperty] public partial string Disparador { get; set; } = string.Empty;
    [ObservableProperty] public partial string Medidas { get; set; } = string.Empty;
    [ObservableProperty] public partial string DiasProrrogaTexto { get; set; } = "0";
    [ObservableProperty] public partial string FrecuenciaMesesTexto { get; set; } = "12";
    [ObservableProperty] public partial bool ExisteSospecha { get; set; }
    [ObservableProperty] public partial string ListaId { get; set; } = string.Empty;
    [ObservableProperty] public partial bool CoincidenciaLista { get; set; }
    [ObservableProperty] public partial string ArchivoListaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenDiligencia { get; private set; } = string.Empty;

    // Tab 1: Conozca + PEP
    [ObservableProperty] public partial string DdId { get; set; } = string.Empty;
    [ObservableProperty] public partial string CiudadInicio { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaInicio { get; set; } = string.Empty;
    [ObservableProperty] public partial string CodigoCiiu { get; set; } = string.Empty;
    [ObservableProperty] public partial string ActividadEconomica { get; set; } = string.Empty;
    [ObservableProperty] public partial string IngresoMensualTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string ActivosTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string PasivosTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string PatrimonioTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string OrigenFondos { get; set; } = string.Empty;
    [ObservableProperty] public partial string BeneficiarioFinal { get; set; } = string.Empty;
    [ObservableProperty] public partial bool EsPep { get; set; }
    [ObservableProperty] public partial bool AutorizaVerificacion { get; set; } = true;
    [ObservableProperty] public partial bool DeclaracionVeracidad { get; set; } = true;
    [ObservableProperty] public partial bool DeclaraConflictoInteres { get; set; }
    [ObservableProperty] public partial string ConyugeNombres { get; set; } = string.Empty;
    [ObservableProperty] public partial string ConyugeIdentificacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string VersionFormato { get; set; } = "1.0";
    [ObservableProperty] public partial string ArchivoConozcaId { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? CategoriaPep { get; set; }
    [ObservableProperty] public partial string PepCargo { get; set; } = string.Empty;
    [ObservableProperty] public partial string PepInstitucion { get; set; } = string.Empty;
    [ObservableProperty] public partial string PepOrigenPatrimonio { get; set; } = string.Empty;
    [ObservableProperty] public partial string PepDesde { get; set; } = string.Empty;
    [ObservableProperty] public partial string PepHasta { get; set; } = string.Empty;
    [ObservableProperty] public partial string PepRelacionados { get; set; } = string.Empty;
    [ObservableProperty] public partial string CalificacionesTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string MetodologiaVersionTexto { get; set; } = "1";
    [ObservableProperty] public partial bool ConObservaciones { get; set; }
    [ObservableProperty] public partial string ResumenConozca { get; private set; } = string.Empty;

    // Tab 2: Control de efectivo y licitud
    [ObservableProperty] public partial string EvalSocioId { get; set; } = string.Empty;
    [ObservableProperty] public partial string EvalPersonaId { get; set; } = string.Empty;
    [ObservableProperty] public partial string EvalTipoTransaccionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string EvalCodigoTipoTx { get; set; } = string.Empty;
    [ObservableProperty] public partial string EvalMontoTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string EvalDescripcion { get; set; } = string.Empty;
    [ObservableProperty] public partial string EvalCuentaAhorroId { get; set; } = string.Empty;
    [ObservableProperty] public partial bool EvaluarTopeResu { get; set; }
    [ObservableProperty] public partial string ResumenControlEfectivo { get; private set; } = string.Empty;
    [ObservableProperty] public partial string LicitudTransaccionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string LicitudContraparteId { get; set; } = string.Empty;
    [ObservableProperty] public partial string LicitudBeneficiarioFinal { get; set; } = string.Empty;
    [ObservableProperty] public partial string LicitudOrigenFondos { get; set; } = string.Empty;
    [ObservableProperty] public partial string LicitudDestinoFondos { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? FormaLicitud { get; set; }
    [ObservableProperty] public partial string LicitudArchivoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenLicitud { get; private set; } = string.Empty;

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var op = Canal.Operativo;
        DdId = op.UltimaDiligenciaId ?? string.Empty;
        LicitudContraparteId = op.UltimaContraparteId ?? string.Empty;
        EvalSocioId = op.UltimoSocioId ?? string.Empty;
        EvalCuentaAhorroId = op.UltimaCuentaAhorroId ?? string.Empty;
    }

    [RelayCommand]
    private async Task IniciarDiligenciaAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (RolContraparte is not { } rol || TipoDiligencia is not { } tipo
            || !FormatosOperativos.TryParseUuid(PersonaId, out var persona)
            || !FormatosOperativos.TryParseEntero(DiasProrrogaTexto, 0, 365, out var prorroga)
            || !FormatosOperativos.TryParseEntero(FrecuenciaMesesTexto, 1, 120, out var frecuencia))
        {
            AvisarError("Verifique identificador de persona, rol, tipo de diligencia, prórroga y frecuencia de actualización.");
            return;
        }

        var solicitud = new IniciarDiligenciaSolicitud
        {
            PersonaId = persona.ToString("D"),
            TipoRol = rol.Como<TipoRolContraparteContrato>(),
            TipoDiligencia = tipo.Como<TipoDiligenciaContrato>(),
            Disparador = Disparador.Trim(),
            Medidas = Medidas.Trim(),
            DiasProrrogaUafe = prorroga,
            FrecuenciaActualizacionMeses = frecuencia,
            ExisteSospecha = ExisteSospecha,
        };
        if (!string.IsNullOrWhiteSpace(ListaId))
        {
            if (!FormatosOperativos.TryParseUuid(ListaId, out var lista)
                || !FormatosOperativos.TryParseUuidOpcional(ArchivoListaId, out var archivoLista))
            {
                AvisarError("Verifique los identificadores de lista de control y archivo de respaldo.");
                return;
            }

            solicitud.ConsultasListas.Add(new ConsultaListaResultadoEntrada
            {
                ListaId = lista.ToString("D"),
                Coincidencia = CoincidenciaLista,
                ArchivoId = archivoLista,
            });
        }

        await EscribirAsync(
            "D11.IniciarDiligencia",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.IniciarDiligenciaAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo iniciar la debida diligencia."),
            r =>
            {
                Canal.Operativo.UltimaDiligenciaId = r.DdId;
                Canal.Operativo.UltimaContraparteId = r.ContraparteId;
                DdId = r.DdId;
                LicitudContraparteId = r.ContraparteId;
                ResumenDiligencia = $"Diligencia {r.DdId} · Contraparte {r.ContraparteId} · Etapa {r.Etapa} · Resultado {r.Resultado} · Bloquea operaciones: {(r.BloqueaOperaciones ? "Sí" : "No")}. {r.AvisoOficial}".Trim();
                AvisarExito("Debida diligencia iniciada.");
            },
            ct);
    }

    [RelayCommand]
    private async Task RegistrarConozcaAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(DdId, out var dd)
            || !FormatosOperativos.TryParseFechaIso(FechaInicio, out var inicio)
            || !FormatosOperativos.TryParseCentavos(IngresoMensualTexto, out var ingreso, permitirCero: true)
            || !FormatosOperativos.TryParseCentavos(ActivosTexto, out var activos, permitirCero: true)
            || !FormatosOperativos.TryParseCentavos(PasivosTexto, out var pasivos, permitirCero: true)
            || !FormatosOperativos.TryParseCentavos(PatrimonioTexto, out var patrimonio, permitirCero: true)
            || !FormatosOperativos.TryParseUuidOpcional(ArchivoConozcaId, out var archivoId)
            || !FormatosOperativos.TryParseEntero(MetodologiaVersionTexto, 1, 100, out var metodologia))
        {
            AvisarError("Verifique identificador de diligencia, fecha (DD/MM/AAAA), montos financieros y versión metodológica.");
            return;
        }

        var formulario = new DatosFormularioConozcaContrato
        {
            CiudadInicio = CiudadInicio.Trim(),
            FechaInicio = inicio,
            CodigoCiiu = CodigoCiiu.Trim(),
            ActividadEconomica = ActividadEconomica.Trim(),
            IngresoMensual = new Dinero { Centavos = ingreso },
            Activos = new Dinero { Centavos = activos },
            Pasivos = new Dinero { Centavos = pasivos },
            Patrimonio = new Dinero { Centavos = patrimonio },
            OrigenFondos = OrigenFondos.Trim(),
            BeneficiarioFinal = BeneficiarioFinal.Trim(),
            EsPep = EsPep,
            AutorizaVerificacion = AutorizaVerificacion,
            DeclaracionVeracidad = DeclaracionVeracidad,
            VersionFormato = VersionFormato.Trim(),
            DeclaraConflictoInteres = DeclaraConflictoInteres,
            ArchivoId = archivoId,
        };
        if (!string.IsNullOrWhiteSpace(ConyugeNombres) || !string.IsNullOrWhiteSpace(ConyugeIdentificacion))
        {
            formulario.ConyugeOConviviente = new ConyugeConozcaContrato
            {
                NombresCompletos = ConyugeNombres.Trim(),
                Identificacion = ConyugeIdentificacion.Trim(),
            };
        }

        var solicitud = new RegistrarConozcaSolicitud
        {
            DdId = dd.ToString("D"),
            Formulario = formulario,
            MetodologiaVersion = metodologia,
            ConObservaciones = ConObservaciones,
        };

        if (EsPep)
        {
            if (CategoriaPep is not { } catPep
                || !FormatosOperativos.TryParseFechaIso(PepDesde, out var pepDesde)
                || !FormatosOperativos.TryParseFechaIsoOpcional(PepHasta, out var pepHasta))
            {
                AvisarError("Para declaración PEP seleccione categoría y fechas válidas (DD/MM/AAAA).");
                return;
            }

            solicitud.DeclaracionPep = new DatosDeclaracionPepContrato
            {
                Categoria = catPep.Como<CategoriaDeclaracionPepContrato>(),
                Cargo = PepCargo.Trim(),
                Institucion = PepInstitucion.Trim(),
                OrigenPatrimonio = PepOrigenPatrimonio.Trim(),
                Desde = pepDesde,
                Hasta = pepHasta,
                Relacionados = PepRelacionados.Trim(),
            };
        }

        if (!TryParsearCalificaciones(CalificacionesTexto, out var calificaciones))
        {
            AvisarError("Cada calificación de factor debe usar el formato: factor_uuid|probabilidad_%|impacto_%");
            return;
        }

        solicitud.CalificacionesFactores.AddRange(calificaciones);

        await EscribirAsync(
            "D11.RegistrarConozca",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.RegistrarConozcaAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo registrar el formulario Conozca a su socio."),
            r =>
            {
                Canal.Operativo.UltimaDiligenciaId = r.DdId;
                Canal.Operativo.UltimaContraparteId = r.ContraparteId;
                ResumenConozca = $"Formulario {r.FormularioId} · Riesgo {r.NivelRiesgo} ({FormatosOperativos.FormatearPorcentaje(r.PuntajeTotalMillonesimas)}) · Etapa {r.EtapaDiligencia} · Resultado {r.ResultadoDiligencia}.";
                AvisarExito("Formulario Conozca a su socio y perfil de riesgo registrados.");
            },
            ct);
    }

    private static bool TryParsearCalificaciones(string texto, out List<CalificacionFactorRiesgoEntrada> lista)
    {
        lista = [];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        foreach (var linea in texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split('|', StringSplitOptions.TrimEntries);
            if (partes.Length != 3
                || !FormatosOperativos.TryParseUuid(partes[0], out var factor)
                || !FormatosOperativos.TryParsePorcentajeMillonesimas(partes[1], out var prob, permitirCero: true)
                || !FormatosOperativos.TryParsePorcentajeMillonesimas(partes[2], out var imp, permitirCero: true))
            {
                return false;
            }

            lista.Add(new CalificacionFactorRiesgoEntrada
            {
                FactorId = factor.ToString("D"),
                Probabilidad = new Tasa { Millonesimas = prob },
                Impacto = new Tasa { Millonesimas = imp },
            });
        }

        return true;
    }

    [RelayCommand]
    private async Task EvaluarControlEfectivoAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuidOpcional(EvalSocioId, out var socio)
            || !FormatosOperativos.TryParseUuidOpcional(EvalPersonaId, out var persona)
            || !FormatosOperativos.TryParseUuidOpcional(EvalTipoTransaccionId, out var tipoTx)
            || !FormatosOperativos.TryParseUuidOpcional(EvalCuentaAhorroId, out var cuenta)
            || !FormatosOperativos.TryParseCentavos(EvalMontoTexto, out var monto))
        {
            AvisarError("Verifique los identificadores opcionales y el monto de operación en dólares.");
            return;
        }

        var solicitud = new EvaluarControlEfectivoSolicitud
        {
            SocioId = socio,
            PersonaId = persona,
            TipoTransaccionId = tipoTx,
            CodigoTipoTransaccion = EvalCodigoTipoTx.Trim(),
            MontoOperacion = new Dinero { Centavos = monto },
            DescripcionOperacion = EvalDescripcion.Trim(),
            CuentaAhorroId = cuenta,
            EvaluarTopeResu = EvaluarTopeResu,
        };

        await EscribirAsync(
            "D11.EvaluarControlEfectivo",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.EvaluarControlEfectivoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo evaluar el control de efectivo."),
            r =>
            {
                if (!string.IsNullOrWhiteSpace(r.AlertaLavadoId))
                {
                    Canal.Operativo.UltimaAlertaLavadoId = r.AlertaLavadoId;
                }

                ResumenControlEfectivo = $"Permitida: {(r.Permitida ? "Sí" : "No")} · Requiere licitud: {(r.RequiereFormularioLicitud ? "Sí" : "No")} · Ventana {FormatosOperativos.FormatearDolares(r.AcumuladoVentanaEfectivo?.Centavos ?? 0)} · Mes {FormatosOperativos.FormatearDolares(r.AcumuladoMesEfectivo?.Centavos ?? 0)}. {r.Mensaje}".Trim();
                AvisarExito("Evaluación de control de efectivo completada.");
            },
            ct);
    }

    [RelayCommand]
    private async Task RegistrarFormularioLicitudAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (FormaLicitud is not { } forma
            || !FormatosOperativos.TryParseUuid(LicitudTransaccionId, out var tx)
            || !FormatosOperativos.TryParseUuid(LicitudContraparteId, out var contraparte)
            || !FormatosOperativos.TryParseUuidOpcional(LicitudArchivoId, out var archivo))
        {
            AvisarError("Verifique identificador de transacción, identificador de contraparte y forma del formulario de licitud.");
            return;
        }

        var solicitud = new RegistrarFormularioLicitudSolicitud
        {
            TransaccionId = tx.ToString("D"),
            ContraparteId = contraparte.ToString("D"),
            Formulario = new DatosFormularioLicitudContrato
            {
                BeneficiarioFinal = LicitudBeneficiarioFinal.Trim(),
                OrigenFondos = LicitudOrigenFondos.Trim(),
                DestinoFondos = LicitudDestinoFondos.Trim(),
                Forma = forma.Como<FormaLicitudContrato>(),
                ArchivoId = archivo,
            },
        };

        await EscribirAsync(
            "D11.RegistrarFormularioLicitud",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.RegistrarFormularioLicitudAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito ? null : ErrorPorDefecto(r.Error, "No se pudo registrar el formulario de licitud."),
            r =>
            {
                Canal.Operativo.UltimaContraparteId = r.ContraparteId;
                ResumenLicitud = string.Format(
                    CultureInfo.InvariantCulture,
                    "Licitud {0} · Período {1} · Acumulado mes {2} · Forma {3}.",
                    r.LicitudId,
                    r.Periodo,
                    FormatosOperativos.FormatearDolares(r.EfectivoAcumuladoMes?.Centavos ?? 0),
                    r.Forma);
                AvisarExito("Formulario de licitud de fondos registrado.");
            },
            ct);
    }

    protected override void LimpiarFormulario()
    {
        PersonaId = Disparador = Medidas = ListaId = ArchivoListaId = ResumenDiligencia =
            DdId = CiudadInicio = FechaInicio = CodigoCiiu = ActividadEconomica =
            IngresoMensualTexto = ActivosTexto = PasivosTexto = PatrimonioTexto = OrigenFondos =
            BeneficiarioFinal = ConyugeNombres = ConyugeIdentificacion = ArchivoConozcaId =
            PepCargo = PepInstitucion = PepOrigenPatrimonio = PepDesde = PepHasta = PepRelacionados =
            CalificacionesTexto = ResumenConozca = EvalSocioId = EvalPersonaId = EvalTipoTransaccionId =
            EvalCodigoTipoTx = EvalMontoTexto = EvalDescripcion = EvalCuentaAhorroId = ResumenControlEfectivo =
            LicitudTransaccionId = LicitudContraparteId = LicitudBeneficiarioFinal = LicitudOrigenFondos =
            LicitudDestinoFondos = LicitudArchivoId = ResumenLicitud = string.Empty;
        DiasProrrogaTexto = "0";
        FrecuenciaMesesTexto = "12";
        VersionFormato = "1.0";
        MetodologiaVersionTexto = "1";
        RolContraparte = TipoDiligencia = CategoriaPep = FormaLicitud = null;
        ExisteSospecha = CoincidenciaLista = EsPep = DeclaraConflictoInteres = ConObservaciones = EvaluarTopeResu = false;
        AutorizaVerificacion = DeclaracionVeracidad = true;
    }
}
