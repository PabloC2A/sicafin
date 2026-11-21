using System;
using System.Windows.Input;
using MediatR;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;
using SICAFIN.Desktop.ViewModels.Configuracion.Productos;
using SICAFIN.Desktop.ViewModels.Configuracion.Sucursales;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Personal;
using SICAFIN.Desktop.ViewModels.Socios;

namespace SICAFIN.Desktop.Services;

/// <summary>
/// Crea y muestra los diálogos modales. Los ViewModels nunca hacen
/// <c>new XDialogViewModel</c>: piden el diálogo aquí, lo que permite
/// sustituirlo en pruebas y verificar qué se mostró.
/// La confirmación genérica sigue en <see cref="NavigationStore.ShowConfirmation"/>
/// (fachada sin <c>new</c> en los consumidores): este servicio solo cubre los
/// diálogos con ViewModel propio.
/// </summary>
public interface IDialogService
{
    void MostrarSelectorLibreta(System.Collections.Generic.IEnumerable<SICAFIN.Application.Ahorros.Dtos.CuentaAhorroDto> libretas, bool deposito, Action<SICAFIN.Application.Ahorros.Dtos.CuentaAhorroDto> seleccionar);

    void MostrarRegistroUsuario(SICAFIN.Desktop.ViewModels.Seguridad.UsuariosViewModel padre);
    void MostrarRegistroEquipo(SICAFIN.Desktop.ViewModels.Configuracion.Cajas.ConfiguracionCajasViewModel padre);

    void MostrarSelectorSocio(Action<SocioOperativoDto> alSeleccionar, string? busquedaInicial = null);

    void MostrarDialogoSocio(
        SocioFichaViewModel padre,
        string titulo,
        string subtitulo,
        ModoDialogoSocio modo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar");

    void MostrarDialogoProducto(
        ProductosViewModel padre,
        string titulo,
        string subtitulo,
        ModoDialogoProducto modo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar");

    void MostrarDialogoCatalogo(
        ConfiguracionCatalogosViewModel padre,
        string titulo,
        string subtitulo,
        ModoDialogoCatalogo modo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar");

    void MostrarDialogoPersonal(
        PersonalViewModel padre,
        string titulo,
        string subtitulo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar");

    void MostrarDialogoSucursal(
        SucursalesViewModel padre,
        string titulo,
        string subtitulo,
        ModoDialogoSucursal modo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar");
}

/// <summary>
/// Implementación productiva: construye cada diálogo con el mediador y el
/// store del scope activo y lo presenta como modal.
/// </summary>
public sealed class DialogService(IMediator mediador, NavigationStore store) : IDialogService
{
    public void MostrarSelectorLibreta(System.Collections.Generic.IEnumerable<SICAFIN.Application.Ahorros.Dtos.CuentaAhorroDto> libretas, bool deposito, Action<SICAFIN.Application.Ahorros.Dtos.CuentaAhorroDto> seleccionar)
        => store.ShowModal(new SICAFIN.Desktop.ViewModels.Captaciones.Ahorros.LibretaSelectorViewModel(libretas, deposito, store, seleccionar));

    public void MostrarRegistroUsuario(SICAFIN.Desktop.ViewModels.Seguridad.UsuariosViewModel padre)
        => store.ShowModal(new SICAFIN.Desktop.ViewModels.Seguridad.UsuarioRegistroViewModel(padre));
    public void MostrarRegistroEquipo(SICAFIN.Desktop.ViewModels.Configuracion.Cajas.ConfiguracionCajasViewModel padre)
        => store.ShowModal(new SICAFIN.Desktop.ViewModels.Configuracion.Cajas.EquipoRegistroViewModel(padre));

    public void MostrarSelectorSocio(Action<SocioOperativoDto> alSeleccionar, string? busquedaInicial = null)
        => store.ShowModal(new SocioSelectorDialogViewModel(mediador, store, alSeleccionar, busquedaInicial));

    public void MostrarDialogoSocio(
        SocioFichaViewModel padre,
        string titulo,
        string subtitulo,
        ModoDialogoSocio modo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar")
        => store.ShowModal(new SocioDialogViewModel(
            padre, titulo, subtitulo, modo, confirmarCommand, cancelarCommand, textoAceptar));

    public void MostrarDialogoProducto(
        ProductosViewModel padre,
        string titulo,
        string subtitulo,
        ModoDialogoProducto modo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar")
        => store.ShowModal(new ProductoDialogViewModel(
            padre, titulo, subtitulo, modo, confirmarCommand, cancelarCommand, textoAceptar));

    public void MostrarDialogoCatalogo(
        ConfiguracionCatalogosViewModel padre,
        string titulo,
        string subtitulo,
        ModoDialogoCatalogo modo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar")
        => store.ShowModal(new CatalogoDialogViewModel(
            padre, titulo, subtitulo, modo, confirmarCommand, cancelarCommand, textoAceptar));

    public void MostrarDialogoPersonal(
        PersonalViewModel padre,
        string titulo,
        string subtitulo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar")
        => store.ShowModal(new PersonalDialogViewModel(
            padre, titulo, subtitulo, confirmarCommand, cancelarCommand, textoAceptar));

    public void MostrarDialogoSucursal(
        SucursalesViewModel padre,
        string titulo,
        string subtitulo,
        ModoDialogoSucursal modo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar")
        => store.ShowModal(new SucursalDialogViewModel(
            padre, titulo, subtitulo, modo, confirmarCommand, cancelarCommand, textoAceptar));
}
