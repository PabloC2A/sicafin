using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.PrevencionLavado;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario modal para registrar una señal de alerta.</summary>
public sealed record FormularioSenalAlerta(PantallaSenalesAlertaViewModel Pantalla);

/// <summary>Fila de señal de alerta consultada desde el servidor.</summary>
public sealed record FilaSenalAlertaTabla(string SenalId, string Codigo, string Descripcion, string Tipologia);

/// <summary>Registra y consulta definiciones de señales de alerta de cumplimiento.</summary>
public sealed partial class PantallaSenalesAlertaViewModel(CanalServicio canal) : PantallaCatalogoPrevencionViewModel(canal), IPantalla
{
    private readonly List<FilaSenalAlertaTabla> _senalesEnTabla = [];

    public string Titulo => "Señales de alerta";
    public string Modulo => "Prevención de lavado";
    protected override EntidadComando EntidadComprobante => EntidadComando.SenalAlerta;
    protected override string Entidad => "el registro de la señal";
    protected override string MensajeConfirmado(Guid id) => "Señal de alerta registrada correctamente.";

    /// <summary>Paginador de señales de alerta consultadas (8 filas por hoja).</summary>
    public PaginadorLista<FilaSenalAlertaTabla> PaginadorSenales { get; } = new(8);

    [ObservableProperty] public partial string? Codigo { get; set; }
    [ObservableProperty] public partial string? Descripcion { get; set; }
    [ObservableProperty] public partial string? Tipologia { get; set; }

    [RelayCommand]
    private void VerDetalleSenal(FilaSenalAlertaTabla? fila)
    {
        if (fila is null)
        {
            return;
        }

        AbrirModalFlotante(new DetalleRegistroModal(
            "Detalle de la señal de alerta",
            [
                new CampoDetalleRegistro("Código", fila.Codigo),
                new CampoDetalleRegistro("Descripción", fila.Descripcion),
                new CampoDetalleRegistro("Tipología", fila.Tipologia),
            ],
            CerrarFormularioFlotante));
    }

    [RelayCommand]
    private void AbrirModalRegistro()
    {
        if (PuedeEditar)
        {
            AbrirModalFlotante(new FormularioSenalAlerta(this));
        }
    }

    [RelayCommand]
    private Task RegistrarAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return Task.CompletedTask;
        }

        if (Codigo?.Trim() is not { Length: > 0 and <= 200 } codigo ||
            Descripcion?.Trim() is not { Length: > 0 and <= 2000 } descripcion ||
            Tipologia?.Trim() is not { Length: > 0 and <= 2000 } tipologia)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el código, la descripción y la tipología de la señal.");
            return Task.CompletedTask;
        }

        return RegistrarElementoAsync(new MantenerElementoDeLavadoSolicitud
        {
            SenalAlerta = new DatosSenalAlerta { Codigo = codigo, Descripcion = descripcion, Tipologia = tipologia },
        }, ct);
    }

    protected override Task EjecutarBusquedaElementosAsync(string filtro, string? mensajeConfirmacionPrevio, CancellationToken ct) =>
        ConsultarElementosPrevencionAsync(
            filtro,
            DimensionFactorRiesgoContrato.DimensionFactorRiesgoNoEspecificada,
            respuesta =>
            {
                _senalesEnTabla.Clear();
                _senalesEnTabla.AddRange(respuesta.SenalesAlerta.Select(static s =>
                    new FilaSenalAlertaTabla(s.SenalId, s.Codigo, s.Descripcion, s.Tipologia)));
                PaginadorSenales.RefrescarFuente(_senalesEnTabla);
            },
            () => _senalesEnTabla.Count > 0,
            "No se pudieron consultar las señales de alerta.",
            mensajeConfirmacionPrevio,
            ct);

    protected override void LimpiarElementosConsultados()
    {
        _senalesEnTabla.Clear();
        PaginadorSenales.RefrescarFuente(_senalesEnTabla);
    }

    protected override void LimpiarFormulario() => Codigo = Descripcion = Tipologia = null;

    protected override void AlCambiarUsuario()
    {
        CancelarRegistro();
        base.AlCambiarUsuario();
    }

    protected override void AlLiberar()
    {
        CancelarRegistro();
        base.AlLiberar();
    }

    private void CancelarRegistro()
    {
        RegistrarCommand.Cancel();
        VerificarCommand.Cancel();
    }
}
