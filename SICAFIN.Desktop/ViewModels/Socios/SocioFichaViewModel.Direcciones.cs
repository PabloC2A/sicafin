using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Clientes.Comandos;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Tab Direcciones: alta y baja de direcciones del socio.
/// </summary>
public sealed partial class SocioFichaViewModel
{
    public System.Collections.Generic.IEnumerable<SICAFIN.Application.Clientes.Dtos.DireccionClienteDto> DireccionesFicha
    {
        get
        {
            if (Detalle is null) return [];
            var filas = Detalle.Direcciones.ToList();
            if (!MostrarDomicilioAnterior) return filas;
            var repetida = filas.FirstOrDefault(d => d.EsActiva && d.Tipo == "Referencia" &&
                string.Equals(d.Calle?.Trim(), Detalle.Calle?.Trim(), StringComparison.OrdinalIgnoreCase) &&
                string.Equals(d.Ciudad?.Trim(), Detalle.Ciudad?.Trim(), StringComparison.OrdinalIgnoreCase) &&
                string.Equals(d.Provincia?.Trim(), Detalle.Provincia?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (repetida is not null)
                filas[filas.IndexOf(repetida)] = repetida with { Tipo = "Domicilio", PermiteDesactivar = false };
            else filas.Insert(0, new(Guid.Empty, "Domicilio", Detalle.Calle, null, null, null,
                Detalle.Ciudad ?? "", Detalle.Provincia ?? "", "Ecuador", null, true, null));
            return filas;
        }
    }
    private Guid? _direccionEditada;
    public bool PuedeEditarDatos => Detalle is not null && Detalle.Estado is not (nameof(SICAFIN.Domain.Clientes.EstadoCliente.Cerrado) or nameof(SICAFIN.Domain.Clientes.EstadoCliente.Rechazado) or nameof(SICAFIN.Domain.Clientes.EstadoCliente.Retirado)) && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.ClientesEditar);
    public bool MostrarDomicilioAnterior => !string.IsNullOrWhiteSpace(Detalle?.Calle) && !Detalle.Direcciones.Any(d => d.EsActiva && d.Tipo == "Domicilio");

    [RelayCommand]
    private void EditarDireccion(SICAFIN.Application.Clientes.Dtos.DireccionClienteDto direccion)
    {
        if (!PuedeEditarDatos || IsBusy) return;
        _direccionEditada = direccion.Id == Guid.Empty ? null : direccion.Id;
        DlgDirTipo = direccion.Tipo; DlgDirCiudad = direccion.Ciudad; DlgDirProvincia = direccion.Provincia;
        DlgDirCalle = direccion.Calle; DlgDirRecinto = direccion.Recinto; DlgDirPais = direccion.Pais;
        DlgDirPostal = direccion.CodigoPostal; DlgDirObservacion = direccion.Observacion;
        _dialogos.MostrarDialogoSocio(this, "Editar dirección", "Actualiza los datos de la dirección del socio.",
            ModoDialogoSocio.Direccion, ConfirmarDireccionCommand, CancelarDialogoCommand);
    }

    public string[] TiposDireccion { get; } = ["Domicilio", "Negocio", "Referencia", "Correspondencia"];

    [ObservableProperty] private string _dlgDirTipo = "Domicilio";
    [ObservableProperty] private string _dlgDirCiudad = string.Empty;
    [ObservableProperty] private string _dlgDirProvincia = string.Empty;
    [ObservableProperty] private string? _dlgDirCalle;
    [ObservableProperty] private string? _dlgDirRecinto;
    [ObservableProperty] private string? _dlgDirPais;
    [ObservableProperty] private string? _dlgDirPostal;
    [ObservableProperty] private string? _dlgDirObservacion;

    [RelayCommand]
    private void AbrirDireccion()
    {
        if (!PuedeEditarDatos || Detalle is not { } detalle)
        {
            return;
        }

        _direccionEditada = null;
        DlgDirTipo = "Referencia";
        DlgDirCiudad = detalle.Ciudad ?? string.Empty;
        DlgDirProvincia = detalle.Provincia ?? string.Empty;
        DlgDirCalle = null;
        DlgDirRecinto = null;
        DlgDirPais = "Ecuador";
        DlgDirPostal = null;
        DlgDirObservacion = null;
        _dialogos.MostrarDialogoSocio(
            this, "Agregar dirección", "Dirección adicional del socio.",
            ModoDialogoSocio.Direccion, ConfirmarDireccionCommand, CancelarDialogoCommand);
    }

    [RelayCommand]
    private async Task ConfirmarDireccionAsync(CancellationToken ct)
    {
        if (!PuedeEditarDatos || Detalle is not { } detalle)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(DlgDirCiudad) || string.IsNullOrWhiteSpace(DlgDirProvincia))
        {
            _navigationStore.MostrarError("Ciudad y provincia son obligatorias.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            SICAFIN.Application.Common.IComando<Guid> comando = _direccionEditada is { } direccionId
                ? new ActualizarDireccion(detalle.Id, direccionId, DlgDirTipo, DlgDirCiudad.Trim(), DlgDirProvincia.Trim(), UsuarioActual(),
                    Calle: DlgDirCalle, Recinto: DlgDirRecinto, Pais: DlgDirPais, CodigoPostal: DlgDirPostal, Observacion: DlgDirObservacion)
                : new AgregarDireccion(
                detalle.Id, DlgDirTipo, DlgDirCiudad.Trim(), DlgDirProvincia.Trim(), UsuarioActual(),
                Calle: TextoSocioUi.Opcional(DlgDirCalle),
                Recinto: TextoSocioUi.Opcional(DlgDirRecinto),
                Pais: TextoSocioUi.Opcional(DlgDirPais),
                CodigoPostal: TextoSocioUi.Opcional(DlgDirPostal),
                Observacion: TextoSocioUi.Opcional(DlgDirObservacion));
            var r = await EnviarAsync(comando, ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito(_direccionEditada.HasValue ? "Dirección actualizada correctamente." : "Dirección agregada correctamente.");
            await RecargarFichaAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void DesactivarDireccion(Guid direccionId)
    {
        if (!PuedeEditarDatos)
        {
            return;
        }

        var id = Detalle!.Id;
        _navigationStore.ConfirmarDesactivar("Desactivar dirección", "La dirección quedará inactiva en la ficha del socio.", CrearConfirmacionSocio(async ct => await EjecutarCambioEstadoAsync(
                new DesactivarDireccion(id, direccionId, UsuarioActual()),
                "Dirección desactivada.", ct)));
    }
}
