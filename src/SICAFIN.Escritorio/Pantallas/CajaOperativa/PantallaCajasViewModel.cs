using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Formatos;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Consulta y registra cajas de la oficina institucional.</summary>
public sealed partial class PantallaCajasViewModel : PantallaEscrituraViewModel, IPantalla
{
    public PantallaCajasViewModel(CanalServicio canal) : base(canal)
    {
        PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(PuedeEditar))
            {
                GuardarCajaCommand.NotifyCanExecuteChanged();
            }

            if (args.PropertyName == nameof(MostrarFormularioFlotante) && !MostrarFormularioFlotante && MostrarFormulario)
            {
                LimpiarCaptura();
                Mensaje = null;
            }
        };
    }
    private const string OperacionRegistrarCaja = "D13.ConfigurarCajasYTiposTransaccion";
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-EC");
    private readonly List<FilaCaja> _cajas = [];
    private int _generacion;

    /// <inheritdoc />
    public string Titulo => "Cajas y fondos";

    /// <inheritdoc />
    public string Modulo => "Seguridad y administración";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.ConfigurarCajasYTiposDeTransaccion];


    public IReadOnlyList<OpcionTipoCaja> TiposCaja { get; } =
        [new(TipoCajaContrato.TipoCajaVentanilla, "Caja de ventanilla"), new(TipoCajaContrato.TipoCajaFondo, "Fondo")];

    public PaginadorLista<FilaCaja> PaginadorCajas { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MensajeSinCajas))]
    public partial OficinaDatosContrato? Oficina { get; private set; }

    public string MensajeSinCajas => Oficina is null
        ? "Consulte la configuración disponible para ver las cajas registradas."
        : "La oficina todavía no tiene cajas registradas. Use «Nueva caja» para registrar la primera.";

    [ObservableProperty]
    public partial bool MostrarFormulario { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloFormulario), nameof(TextoGuardar))]
    public partial FilaCaja? CajaEnEdicion { get; private set; }

    public string TituloFormulario => CajaEnEdicion is null ? "Registrar caja o fondo" : "Editar caja o fondo";
    public string TextoGuardar => CajaEnEdicion is null ? "Registrar caja" : "Guardar cambios";

    [ObservableProperty] public partial OpcionTipoCaja? TipoCaja { get; set; }
    [ObservableProperty] public partial string? LimiteEfectivo { get; set; }

    [RelayCommand]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        if (!PuedeEditar || MostrarFormulario)
        {
            return;
        }

        LimpiarConsulta();
        Mensaje = null;
        Ocupado = true;
        try
        {
            await CargarConsultaAsync(ct);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void NuevaCaja()
    {
        if (PuedeEditar && Oficina is not null)
        {
            Mensaje = null;
            MostrarFormulario = true;
            AbrirModalFlotante(new FormularioCaja(this), 680);
        }
    }

    [RelayCommand]
    private void EditarCaja(FilaCaja? fila)
    {
        if (!PuedeEditar || MostrarFormulario || fila is not { PuedeEditarCaja: true } ||
            Oficina?.OficinaId != fila.OficinaId || !_cajas.Contains(fila))
        {
            return;
        }

        TipoCaja = TiposCaja.FirstOrDefault(t => t.Codigo == fila.TipoCodigo);
        LimiteEfectivo = (fila.LimiteCentavos!.Value / 100m).ToString("0.00", Cultura);
        CajaEnEdicion = fila;
        Mensaje = null;
        MostrarFormulario = true;
        AbrirModalFlotante(new FormularioCaja(this), 680);
    }

    [RelayCommand]
    private void CancelarNuevaCaja()
    {
        if (PuedeEditar)
        {
            CerrarFormularioFlotanteCommand.Execute(null);
        }
    }

    [RelayCommand(CanExecute = nameof(PuedeEditar))]
    private Task GuardarCajaAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !MostrarFormulario || Oficina is not { } oficina)
        {
            return Task.CompletedTask;
        }

        if (TipoCaja is not { } tipo ||
            !ParseadorMontos.IntentarConvertirDolaresACentavos(LimiteEfectivo, out var centavos))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione el tipo de caja e ingrese el límite en dólares, con hasta dos decimales y sin separadores de miles.");
            return Task.CompletedTask;
        }

        if (CajaEnEdicion is { } editada)
        {
            return GuardarEdicionAsync(editada, oficina, tipo.Codigo, centavos, ct);
        }

        var solicitud = new ConfigurarCajasYTiposTransaccionSolicitud
        {
            Cajas = { new CajaEntradaContrato
            {
                OficinaId = oficina.OficinaId,
                Tipo = tipo.Codigo,
                LimiteEfectivo = new Dinero { Centavos = centavos },
            } },
        };
        return EjecutarEscrituraAsync(
            OperacionRegistrarCaja,
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Cliente().ConfigurarCajasYTiposTransaccionAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            respuesta => respuesta.Error ?? (respuesta.Exito && respuesta.Cajas.Count == 1
                && Guid.TryParseExact(respuesta.Cajas[0].CajaId, "D", out _)
                ? null : new Error { Mensaje = "El servicio no confirmó el identificador de la caja." }),
            respuesta =>
            {
                var confirmada = respuesta.Cajas[0];
                _cajas.RemoveAll(caja => caja.CajaId == confirmada.CajaId);
                _cajas.Insert(0, Mapear(confirmada, oficina));
                PaginadorCajas.RefrescarFuente(_cajas);
                LimpiarCaptura();
                PublicarAviso(TipoNotificacion.Exito, $"Caja registrada. Identificador: {confirmada.CajaId}.");
            },
            ct);
    }

    protected override async Task AlConfirmarVerificacionAsync(string operacion, CancellationToken ct)
    {
        var generacion = _generacion;
        var confirmacion = Mensaje;
        await CargarConsultaAsync(ct);
        if (!ct.IsCancellationRequested && generacion == _generacion && Oficina is null && Mensaje != confirmacion)
        {
            PublicarAviso(TipoNotificacion.Advertencia, $"{confirmacion} {Mensaje}");
        }
    }

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        ConsultarCommand.CanExecute(null) ? ConsultarCommand.ExecuteAsync(null) : Task.CompletedTask;

    protected override void AlCambiarUsuario() => CancelarConsulta();
    protected override void AlLiberar() => CancelarConsulta();

    protected override void LimpiarFormulario()
    {
        LimpiarCaptura();
        LimpiarConsulta();
    }

    private async Task CargarConsultaAsync(CancellationToken ct)
    {
        var generacion = _generacion;
        try
        {
            using var configuracion = Cliente().ObtenerConfiguracionInstitucionalAsync(
                new ObtenerConfiguracionInstitucionalSolicitud(), deadline: Plazo(), cancellationToken: ct);
            var estado = await configuracion.ResponseAsync;
            if (ct.IsCancellationRequested || generacion != _generacion)
            {
                return;
            }

            if (!estado.Exito || estado.Error is not null)
            {
                MostrarErrorConsulta(estado.Error, "No se pudo consultar la oficina institucional.");
                return;
            }

            if (!estado.Configurada || estado.Oficina is not { } oficina ||
                !Guid.TryParseExact(oficina.OficinaId, "D", out var idOficina) || idOficina == Guid.Empty)
            {
                PublicarAviso(TipoNotificacion.Advertencia, "Configure la institución y su oficina antes de registrar cajas.");
                return;
            }

            using var consulta = Cliente().ListarCajasYTiposTransaccionAsync(
                new ListarCajasYTiposTransaccionSolicitud(), deadline: Plazo(), cancellationToken: ct);
            var resultado = await consulta.ResponseAsync;
            if (ct.IsCancellationRequested || generacion != _generacion)
            {
                return;
            }

            if (!resultado.Exito || resultado.Error is not null)
            {
                MostrarErrorConsulta(resultado.Error, "No se pudieron consultar las cajas.");
                return;
            }

            Oficina = oficina;
            _cajas.Clear();
            _cajas.AddRange(resultado.Cajas.Select(caja => Mapear(caja, oficina)));
            PaginadorCajas.RefrescarFuente(_cajas);
        }
        catch (RpcException error) when (!ct.IsCancellationRequested && generacion == _generacion)
        {
            var codigo = error.Trailers.GetValue("codigo-error");
            PublicarAviso(TipoNotificacion.Error, "No se pudo consultar. Compruebe la conexión e intente nuevamente.", codigo);
            NotificarErrorSesion(codigo);
        }
        catch (RpcException) when (ct.IsCancellationRequested || generacion != _generacion)
        {
            // Descarta la respuesta de una consulta que ya no pertenece a esta pantalla o sesión.
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // La consulta se cancela al salir de la sesión.
        }
    }

    private void MostrarErrorConsulta(Error? error, string mensaje)
    {
        PublicarAviso(TipoNotificacion.Error, string.IsNullOrWhiteSpace(error?.Mensaje) ? mensaje : error.Mensaje, error?.Codigo);
        NotificarErrorSesion(error?.Codigo);
    }

    private void LimpiarCaptura()
    {
        MostrarFormulario = false;
        CerrarFormularioFlotanteAlExito();
        CajaEnEdicion = null;
        TipoCaja = null;
        LimiteEfectivo = null;
    }

    private void LimpiarConsulta()
    {
        Oficina = null;
        _cajas.Clear();
        PaginadorCajas.RefrescarFuente(_cajas);
    }

    private void CancelarConsulta()
    {
        _generacion++;
        ConsultarCommand.Cancel();
        GuardarCajaCommand.Cancel();
        VerificarCommand.Cancel();
    }

    private FilaCaja Mapear(CajaDatosContrato caja, OficinaDatosContrato oficina) =>
        new(caja.CajaId, CrearReferenciaCorta(caja.CajaId), TiposCaja.FirstOrDefault(tipo => tipo.Codigo == caja.Tipo)?.Etiqueta ?? "No informado",
            caja.OficinaId == oficina.OficinaId && !string.IsNullOrWhiteSpace(oficina.CodigoSeps)
                ? $"Oficina · {oficina.CodigoSeps}"
                : "Otra oficina (referencia no disponible)",
            caja.LimiteEfectivo is { } limite ? FormatosOperativos.FormatearDolares(limite.Centavos) : "No informado",
            caja.OficinaId, caja.Tipo, caja.LimiteEfectivo?.Centavos, caja.OficinaId == oficina.OficinaId);

    private static string CrearReferenciaCorta(string cajaId) =>
        Guid.TryParseExact(cajaId, "D", out var id) && id != Guid.Empty
            ? $"Referencia corta · {id.ToString("N")[^8..].ToUpperInvariant()}"
            : "Referencia no disponible";

    private ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient Cliente() =>
        Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();
}

/// <summary>Tipo operativo de caja aceptado por el contrato.</summary>
public sealed record OpcionTipoCaja(TipoCajaContrato Codigo, string Etiqueta);

/// <summary>Datos de la caja para la tabla de configuración.</summary>
public sealed record FilaCaja(string CajaId, string Referencia, string Tipo, string Oficina, string Limite, string OficinaId,
    TipoCajaContrato TipoCodigo, long? LimiteCentavos, bool EsOficinaInstitucional)
{
    public bool PuedeEditarCaja => EsOficinaInstitucional && LimiteCentavos is >= 0 &&
        TipoCodigo is TipoCajaContrato.TipoCajaVentanilla or TipoCajaContrato.TipoCajaFondo &&
        Guid.TryParseExact(CajaId, "D", out var id) && id != Guid.Empty;
}
