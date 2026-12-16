using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.ControlAcceso;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaSuplenciaViewModel
{
    private string _filtroSuplenciasAplicado = string.Empty;
    private bool _soloVigentesAplicado;
    private bool _consultaSuplenciasActiva;

    [RelayCommand]
    private Task BuscarSuplenciasAsync(CancellationToken ct) =>
        ConsultarSuplenciasAsync(BusquedaSuplencias.Trim(), SoloVigentes, ct);

    [RelayCommand]
    private Task LimpiarBusquedaSuplenciasAsync(CancellationToken ct)
    {
        if (!PuedeConsultarSuplencias())
        {
            return Task.CompletedTask;
        }

        BusquedaSuplencias = string.Empty;
        SoloVigentes = false;
        return ConsultarSuplenciasAsync(string.Empty, soloVigentes: false, ct);
    }

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        var busqueda = BuscarSuplenciasCommand.CanExecute(null) ? BuscarSuplenciasCommand.ExecuteAsync(null) : Task.CompletedTask;
        var resoluciones = CargarResolucionesInicialesAsync(ct);
        return Task.WhenAll(busqueda, resoluciones);
    }

    protected override void AlLiberar() => CancelarConsultaSuplencias();

    private bool PuedeConsultarSuplencias() =>
        UsuarioActualId is not null && PuedeEditar && !MostrarCierre && (PuedeRegistrar || PuedeCerrar);

    private Task ConsultarSuplenciasAsync(
        string filtro,
        bool soloVigentes,
        CancellationToken ct,
        string? confirmacionSuplenciaId = null) =>
        EjecutarConsultaAsync(
            PuedeConsultarSuplencias,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .ConsultarSuplenciasAsync(
                        new ConsultarSuplenciasSolicitud
                        {
                            FiltroTexto = filtro,
                            SoloVigentes = soloVigentes,
                        },
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            respuesta =>
            {
                _consultaSuplenciasActiva = true;
                _filtroSuplenciasAplicado = filtro;
                _soloVigentesAplicado = soloVigentes;
                SuplenciaSeleccionada = null;
                _suplenciasSesion.Clear();
                _suplenciasSesion.AddRange(respuesta.Suplencias.Select(MapearSuplencia));
                PaginadorSuplencias.RefrescarFuente(_suplenciasSesion);
                if (confirmacionSuplenciaId is not null)
                {
                    var encontrada = _suplenciasSesion.FirstOrDefault(
                        fila => string.Equals(fila.SuplenciaId, confirmacionSuplenciaId, StringComparison.OrdinalIgnoreCase));
                    if (encontrada is not null)
                    {
                        SuplenciaSeleccionada = encontrada;
                    }
                }
            },
            () =>
            {
                _consultaSuplenciasActiva = false;
                SuplenciaSeleccionada = null;
                SuplenciaId = string.Empty;
                _suplenciasSesion.Clear();
                PaginadorSuplencias.RefrescarFuente(_suplenciasSesion);
            },
            () => _suplenciasSesion.Count > 0,
            "No se pudieron consultar las suplencias. Intente nuevamente.",
            ct,
            confirmacionSuplenciaId is null ? null : Mensaje);

    private void CancelarConsultaSuplencias() =>
        CancelarConsultaActiva(BuscarSuplenciasCommand, LimpiarBusquedaSuplenciasCommand);

    private static FilaSuplenciaTabla MapearSuplencia(SuplenciaResumenContrato suplencia)
    {
        var motivo = string.IsNullOrWhiteSpace(suplencia.NombreUsuarioSuplente)
            ? suplencia.Motivo
            : $"{suplencia.NombreUsuarioSuplente} · {suplencia.Motivo}";
        var resolucion = !string.IsNullOrWhiteSpace(suplencia.NumeroResolucion)
            ? suplencia.NumeroResolucion
            : !string.IsNullOrWhiteSpace(suplencia.ResolucionOrganoControlId)
                ? suplencia.ResolucionOrganoControlId
                : "—";
        return new FilaSuplenciaTabla(
            suplencia.SuplenciaRolId,
            $"{suplencia.Desde} al {suplencia.Hasta}",
            motivo,
            resolucion,
            TextoEstado(suplencia.Estado));
    }
}
