using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;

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
        var busqueda = ConsultarSuplenciasAsync(BusquedaSuplencias.Trim(), SoloVigentes, ct);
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
        string? confirmacionSuplenciaId = null,
        bool conservarAltaConfirmada = false)
    {
        FilaSuplenciaTabla? alta = conservarAltaConfirmada
            ? _suplenciasSesion.Find(fila => string.Equals(fila.SuplenciaId, confirmacionSuplenciaId, StringComparison.OrdinalIgnoreCase))
            : null;
        var confirmacion = confirmacionSuplenciaId is null ? null : Mensaje;
        var tipoConfirmacion = TipoMensajeActual;
        return EjecutarConsultaAsync(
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
                FilaSuplenciaTabla? encontrada = confirmacionSuplenciaId is null
                    ? null
                    : _suplenciasSesion.Find(fila => string.Equals(fila.SuplenciaId, confirmacionSuplenciaId, StringComparison.OrdinalIgnoreCase));

                bool conFiltros = soloVigentes || filtro.Length > 0;
                if (alta is not null && encontrada is null && !conFiltros)
                {
                    _suplenciasSesion.Insert(0, alta);
                    encontrada = alta;
                }

                PaginadorSuplencias.RefrescarFuente(_suplenciasSesion);
                if (encontrada is not null)
                {
                    PaginadorSuplencias.PaginaActual = (_suplenciasSesion.IndexOf(encontrada) / PaginadorSuplencias.TamanoPagina) + 1;
                    SuplenciaSeleccionada = encontrada;
                }
                else if (alta is not null && conFiltros)
                {
                    PublicarAviso(TipoNotificacion.Advertencia,
                        "La suplencia se registró, pero no aparece con los filtros actuales. Quite los filtros para consultarla.");
                    return;
                }

                if (tipoConfirmacion == TipoNotificacion.Exito && confirmacion is not null)
                {
                    PublicarAviso(tipoConfirmacion, confirmacion);
                }
            },
            () =>
            {
                _consultaSuplenciasActiva = false;
                SuplenciaSeleccionada = null;
                SuplenciaId = string.Empty;
                if (alta is null)
                {
                    _suplenciasSesion.Clear();
                }
                else
                {
                    // Retire resultados de una consulta denegada; conserve solo el alta confirmada de esta operación.
                    _suplenciasSesion.RemoveAll(fila => !ReferenceEquals(fila, alta));
                }

                PaginadorSuplencias.EstablecerFuente(_suplenciasSesion);
            },
            () => _suplenciasSesion.Count > 0,
            "No se pudieron consultar las suplencias. Intente nuevamente.",
            ct,
            confirmacion);
    }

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
                ? "Resolución sin número"
                : "—";
        return new FilaSuplenciaTabla(
            suplencia.SuplenciaRolId,
            $"{suplencia.Desde} al {suplencia.Hasta}",
            motivo,
            resolucion,
            TextoEstado(suplencia.Estado));
    }
}
