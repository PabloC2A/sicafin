using System.Collections.Generic;
using System.Windows.Input;
using System;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.Presentation.Lifecycle;

namespace SICAFIN.Desktop.ViewModels.Dialogs;

/// <summary>
/// Contenedor de formularios en diálogo (título, subtítulo, comandos
/// confirmar/cancelar) en un solo lugar. Cambiar aquí aplica a los 4
/// diálogos del sistema (socio, catálogo, producto, personal).
/// </summary>
public abstract partial class DialogContenedorBase<TPadre> : ViewModelBase
{
    protected DialogContenedorBase(
        TPadre padre,
        string titulo,
        string subtitulo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar")
    {
        Padre = padre;
        Titulo = titulo;
        Subtitulo = subtitulo;
        ConfirmarCommand = confirmarCommand;
        CancelarCommand = cancelarCommand;
        TextoAceptar = textoAceptar;
    }

    private IRelayCommand? _confirmacionValidada;
    private bool _observandoConfirmacion;

    /// <summary>Propaga CanExecute sin retener el diálogo después de cerrarlo.</summary>
    protected void ObservarConfirmacion(IRelayCommand destino)
    {
        _confirmacionValidada = destino;
        IniciarObservacionConfirmacion();
    }

    private void AlCambiarConfirmacion(object? sender, EventArgs e) => _confirmacionValidada?.NotifyCanExecuteChanged();

    private void IniciarObservacionConfirmacion()
    {
        if (_observandoConfirmacion || _confirmacionValidada is null) return;
        ConfirmarCommand.CanExecuteChanged += AlCambiarConfirmacion;
        _observandoConfirmacion = true;
    }

    protected override void AlActivar() => IniciarObservacionConfirmacion();

    protected override void AlDesactivar()
    {
        ConfirmarCommand.CanExecuteChanged -= AlCambiarConfirmacion;
        _observandoConfirmacion = false;
    }

    public TPadre Padre { get; }
    public string Titulo { get; }
    public string Subtitulo { get; }
    public ICommand ConfirmarCommand { get; }
    public ICommand CancelarCommand { get; }
    public string TextoAceptar { get; }
}

/// <summary>
/// Contenedor con modo (el formulario mostrado depende del modo).
/// </summary>
public abstract partial class DialogContenedorBase<TPadre, TModo> : DialogContenedorBase<TPadre>
    where TModo : struct, System.Enum
{
    protected DialogContenedorBase(
        TPadre padre,
        string titulo,
        string subtitulo,
        TModo modo,
        ICommand confirmarCommand,
        ICommand cancelarCommand,
        string textoAceptar = "Guardar")
        : base(padre, titulo, subtitulo, confirmarCommand, cancelarCommand, textoAceptar)
    {
        Modo = modo;
    }

    public TModo Modo { get; }

    protected bool Es(TModo modo) => EqualityComparer<TModo>.Default.Equals(Modo, modo);
}
