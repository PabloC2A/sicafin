using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels;

public sealed partial class LoginViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;

    [ObservableProperty]
    private string _codigo = string.Empty;

    [ObservableProperty]
    private string _clave = string.Empty;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private bool _ocupado;

    public LoginViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
    }

    // Solo diseño: el ViewLocator/Previewer exige ctor sin parámetros.
    public LoginViewModel() : this(null!, null!) { }

    [RelayCommand]
    private async Task IngresarAsync()
    {
        Error = null;
        if (string.IsNullOrWhiteSpace(Codigo) || string.IsNullOrWhiteSpace(Clave))
        {
            Error = "Código y clave son obligatorios.";
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AutenticarUsuario(Codigo.Trim(), Clave));
            if (!r.EsExitoso)
            {
                Error = string.Join(" ", r.Errores.Select(e => e.Mensaje));
                return;
            }
            _sesion.Iniciar(r.Valor);
        }
        finally
        {
            Ocupado = false;
        }
    }
}
