using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Contratos.Comun;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Consulta el catálogo cerrado de tipos de transacción y su configuración vigente.</summary>
public sealed partial class PantallaTiposTransaccionViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-EC");
    private IReadOnlyList<FilaTipoTransaccion> _tipos = [];
    private int _generacion;

    /// <inheritdoc />
    public string Titulo => "Tipos de transacción";

    /// <inheritdoc />
    public string Modulo => "Seguridad y administración";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.ConfigurarCajasYTiposDeTransaccion];


    /// <summary>Paginación del catálogo después de aplicar los filtros.</summary>
    public PaginadorLista<FilaTipoTransaccion> PaginadorTipos { get; } = new();

    [ObservableProperty]
    public partial string TextoBusqueda { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool SoloPermitidos { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MensajeSinTipos))]
    public partial bool ConsultaRealizada { get; private set; }

    public string MensajeSinTipos => ConsultaRealizada
        ? "No hay tipos de transacción que coincidan con la búsqueda y el filtro."
        : "Consulte el catálogo para ver los tipos registrados y su configuración.";

    partial void OnTextoBusquedaChanged(string value) => FiltrarTipos();

    partial void OnSoloPermitidosChanged(bool value) => FiltrarTipos();

    [RelayCommand]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        LimpiarResultados();
        Mensaje = null;
        Ocupado = true;
        var generacion = _generacion;
        try
        {
            var cliente = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();
            using var llamada = cliente.ListarCajasYTiposTransaccionAsync(
                new ListarCajasYTiposTransaccionSolicitud(), deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (ct.IsCancellationRequested || generacion != _generacion)
            {
                return;
            }

            if (!respuesta.Exito || respuesta.Error is not null)
            {
                PublicarAviso(TipoNotificacion.Error, string.IsNullOrWhiteSpace(respuesta.Error?.Mensaje)
                    ? "No se pudieron consultar los tipos de transacción."
                    : respuesta.Error.Mensaje, respuesta.Error?.Codigo);
                NotificarErrorSesion(respuesta.Error?.Codigo);
                return;
            }

            _tipos = respuesta.TiposTransaccion.Select(Mapear).ToArray();
            ConsultaRealizada = true;
            FiltrarTipos();
        }
        catch (RpcException error)
        {
            if (!ct.IsCancellationRequested && generacion == _generacion)
            {
                var codigo = error.Trailers.GetValue("codigo-error");
                PublicarAviso(TipoNotificacion.Error, "No se pudo consultar. Compruebe la conexión e intente nuevamente.", codigo);
                NotificarErrorSesion(codigo);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // No se publican datos de una consulta cancelada al cambiar la sesión.
        }
        finally
        {
            Ocupado = false;
        }
    }

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        ConsultarCommand.CanExecute(null) ? ConsultarCommand.ExecuteAsync(null) : Task.CompletedTask;

    protected override void AlCambiarUsuario() => CancelarConsulta();

    protected override void AlLiberar() => CancelarConsulta();

    protected override void LimpiarFormulario()
    {
        LimpiarEdicion();
        LimpiarResultados();
        TextoBusqueda = string.Empty;
        SoloPermitidos = false;
    }

    private void CancelarConsulta()
    {
        _generacion++;
        ConsultarCommand.Cancel();
        GuardarEdicionCommand.Cancel();
        VerificarCommand.Cancel();
    }

    private void LimpiarResultados()
    {
        ConsultaRealizada = false;
        _tipos = [];
        PaginadorTipos.RefrescarFuente(_tipos);
    }

    private void FiltrarTipos()
    {
        var filtro = TextoBusqueda.Trim();
        PaginadorTipos.RefrescarFuente(_tipos.Where(fila =>
            (!SoloPermitidos || fila.PermitidaNorma) && fila.Codigo.Contains(filtro, StringComparison.OrdinalIgnoreCase)));
    }

    private static FilaTipoTransaccion Mapear(TipoTransaccionDatosContrato tipo)
    {
        var modulo = tipo.Modulo switch
        {
            ModuloTransaccionContrato.ModuloTransaccionAho => "AHO",
            ModuloTransaccionContrato.ModuloTransaccionCre => "CRE",
            ModuloTransaccionContrato.ModuloTransaccionPer => "PER",
            ModuloTransaccionContrato.ModuloTransaccionTes => "TES",
            ModuloTransaccionContrato.ModuloTransaccionCon => "CON",
            _ => "No informado",
        };
        var naturaleza = tipo.Naturaleza switch
        {
            NaturalezaTransaccionContrato.NaturalezaTransaccionIngreso => "Ingreso",
            NaturalezaTransaccionContrato.NaturalezaTransaccionEgreso => "Egreso",
            _ => "No informada",
        };
        var firma = !tipo.RequiereDobleFirma ? "No requiere" : tipo.MontoDobleFirma switch
        {
            { Centavos: 0 } => "Para todo monto",
            { Centavos: > 0 } monto => $"Desde USD {(monto.Centavos / 100m).ToString("N2", Cultura)}",
            _ => "Monto no informado",
        };
        return new FilaTipoTransaccion(tipo.Codigo, modulo, naturaleza, tipo.AfectaEfectivo ? "Sí" : "No",
            tipo.PermitidaNorma, firma, Guid.TryParseExact(tipo.TipoId, "D", out var id) ? id : Guid.Empty, tipo.RequiereDobleFirma, tipo.MontoDobleFirma?.Centavos ?? 0, tipo.AfectaEfectivo);
    }
}

/// <summary>Configuración informada por el servicio para un tipo del catálogo.</summary>
public sealed record FilaTipoTransaccion(
    string Codigo, string Modulo, string Naturaleza, string AfectaEfectivo, bool PermitidaNorma, string DobleFirma, Guid Id, bool RequiereFirma, long Centavos, bool Efectivo)
{
    public bool PuedeConfigurar => PermitidaNorma && Id != Guid.Empty;

    public string EstadoNormativo => PermitidaNorma ? "Permitido" : "No permitido";

    public string TipoInsignia => PermitidaNorma ? "activa" : "inactiva";
}
