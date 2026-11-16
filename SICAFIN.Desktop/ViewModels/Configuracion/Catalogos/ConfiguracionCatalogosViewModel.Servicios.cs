using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;

public sealed partial class ConfiguracionCatalogosViewModel
{
    partial void OnPropiedadServicioSecretaChanged(bool value) =>
        OnPropertyChanged(nameof(MascaraPropiedadServicio));

    [RelayCommand]
    private async Task CargarServiciosExternosAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            await CargaAdministracion.CargarAsync(ServiciosExternos,
                token => EnviarAsync(new ListarServiciosExternos(), token), _navigationStore,
                mensaje => ErrorConsulta = mensaje, ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void AbrirServicio()
    {
        EsEdicionServicio = false;
        _servicioIdEdicion = Guid.Empty;
        NombreServicio = string.Empty;
        TipoServicio = "Otro";
        EndpointServicio = string.Empty;
        ParametrosServicio = null;
        ServicioHabilitado = true;
        MostrarDialogoServicio("Nuevo servicio externo", "Registre la conexión sin exponer credenciales.", "Crear");
    }

    [RelayCommand]
    private void EditarServicio(ServicioExternoDto? servicio)
    {
        if (servicio is null) return;
        EsEdicionServicio = true;
        _servicioIdEdicion = servicio.Id;
        NombreServicio = servicio.Nombre;
        TipoServicio = servicio.Tipo;
        EndpointServicio = servicio.Endpoint;
        ParametrosServicio = servicio.Parametros;
        ServicioHabilitado = servicio.Habilitado;
        MostrarDialogoServicio("Editar servicio externo", "Actualice endpoint, parámetros o disponibilidad.", "Guardar");
    }

    private void MostrarDialogoServicio(string titulo, string subtitulo, string aceptar) =>
        _dialogos.MostrarDialogoCatalogo(this, titulo, subtitulo, ModoDialogoCatalogo.ServicioExterno,
            ConfirmarServicioCommand, CancelarDialogoCommand, aceptar);

    [RelayCommand]
    private async Task ConfirmarServicioAsync(CancellationToken ct)
    {
        if ((!EsEdicionServicio && string.IsNullOrWhiteSpace(NombreServicio)) ||
            string.IsNullOrWhiteSpace(EndpointServicio) || EndpointServicio.Trim().Length > 255)
        {
            _navigationStore.MostrarError("Complete el nombre y un endpoint válido de hasta 255 caracteres.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = EsEdicionServicio
                ? await EnviarAsync(new ActualizarServicioExterno(_servicioIdEdicion, EndpointServicio.Trim(),
                    ParametrosServicio?.Trim(), ServicioHabilitado, _sesion.UsuarioId), ct)
                : await EnviarAsync(new CrearServicioExterno(NombreServicio.Trim(), TipoServicio,
                    EndpointServicio.Trim(), ParametrosServicio?.Trim(), _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return; }
            _navigationStore.CloseModal();
            _navigationStore.MostrarExito(EsEdicionServicio ? "Servicio externo actualizado." : "Servicio externo creado.");
            await CargarServiciosExternosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando servicio externo...");
    }

    [RelayCommand]
    private void AbrirPropiedadServicio(ServicioExternoDto? servicio)
    {
        if (servicio is null) return;
        _servicioPropiedadId = servicio.Id;
        ServicioPropiedadNombre = servicio.Nombre;
        ClavePropiedadServicio = string.Empty;
        ValorPropiedadServicio = string.Empty;
        PropiedadServicioSecreta = false;
        _dialogos.MostrarDialogoCatalogo(this, "Nueva propiedad de conexión",
            $"Servicio: {servicio.Nombre}", ModoDialogoCatalogo.PropiedadServicio,
            ConfirmarPropiedadServicioCommand, CancelarDialogoCommand, "Guardar propiedad");
    }

    [RelayCommand]
    private async Task ConfirmarPropiedadServicioAsync(CancellationToken ct)
    {
        if (_servicioPropiedadId == Guid.Empty || string.IsNullOrWhiteSpace(ClavePropiedadServicio) ||
            string.IsNullOrWhiteSpace(ValorPropiedadServicio))
        {
            _navigationStore.MostrarError("Ingrese la clave y el valor de la propiedad.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new DefinirPropiedadServicio(_servicioPropiedadId,
                ClavePropiedadServicio.Trim(), ValorPropiedadServicio.Trim(), PropiedadServicioSecreta,
                _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return; }
            LimpiarPropiedadServicioSensible();
            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Propiedad guardada correctamente.");
            await CargarServiciosExternosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando propiedad del servicio...");
    }

    internal void LimpiarPropiedadServicioSensible()
    {
        ValorPropiedadServicio = string.Empty;
        ClavePropiedadServicio = string.Empty;
        PropiedadServicioSecreta = false;
        ServicioPropiedadNombre = string.Empty;
        _servicioPropiedadId = Guid.Empty;
    }

    [RelayCommand]
    private void QuitarPropiedadServicio(PropiedadServicioDto? propiedad)
    {
        if (propiedad is null) return;
        var servicio = ServiciosExternos.FirstOrDefault(s => s.Propiedades.Any(p => ReferenceEquals(p, propiedad)));
        if (servicio is null) return;
        _navigationStore.ShowConfirmation("Quitar propiedad",
            $"¿Desea quitar la propiedad '{propiedad.Clave}' de {servicio.Nombre}?", "Quitar",
            SICAFIN.Desktop.Presentation.Lifecycle.ConfirmacionVigente.Crear(_sesion, ct => EjecutarQuitarPropiedadAsync(servicio.Id, propiedad.Clave, ct), () => !Ocupado, TokenVida), isDanger: true);
    }

    private async Task EjecutarQuitarPropiedadAsync(Guid servicioId, string clave, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new QuitarPropiedadServicio(servicioId, clave, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return; }
            _navigationStore.MostrarExito("Propiedad eliminada.");
            await CargarServiciosExternosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }
}
