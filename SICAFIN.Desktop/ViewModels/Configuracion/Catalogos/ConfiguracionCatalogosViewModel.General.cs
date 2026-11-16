using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;

public sealed record ConfiguracionPresentacion(ConfiguracionDto Configuracion, string Nombre, string ValorVisible);

public sealed partial class ConfiguracionCatalogosViewModel
{
    [ObservableProperty] private string _valorOriginalConfiguracion = string.Empty;
    [ObservableProperty] private string? _errorConfiguracion;

    partial void OnValorConfiguracionChanged(string value) => ErrorConfiguracion = null;

    [RelayCommand]
    private async Task CargarConfiguracionesGeneralesAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await EnviarAsync(new ListarConfiguraciones(), ct);
            if (!resultado.EsExitoso)
            {
                ConfiguracionesGenerales.Clear();
                ErrorConsulta = "No se pudieron actualizar los parámetros generales. Intente de nuevo.";
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            ConfiguracionesGenerales.Clear();
            foreach (var configuracion in resultado.Valor ?? [])
                ConfiguracionesGenerales.Add(new(configuracion, NombreAmigable(configuracion.Clave),
                    string.IsNullOrWhiteSpace(configuracion.Valor) ? "Pendiente de configurar" : configuracion.Valor));
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void EditarConfiguracion(ConfiguracionPresentacion? item)
    {
        if (item is null) return;
        ErrorConfiguracion = null;
        ValorOriginalConfiguracion = item.ValorVisible;
        ClaveConfiguracion = item.Configuracion.Clave;
        NombreConfiguracion = item.Nombre;
        ValorConfiguracion = item.Configuracion.Valor;
        DescripcionConfiguracion = item.Configuracion.Descripcion;
        OnPropertyChanged(nameof(ConfiguracionEsDiasGracia));
        OnPropertyChanged(nameof(ConfiguracionEsInicioFiscal));
        _dialogos.MostrarDialogoCatalogo(this, $"Editar {item.Nombre.ToLowerInvariant()}",
            "El nuevo valor se aplicará a las operaciones posteriores.", ModoDialogoCatalogo.ConfiguracionGeneral,
            ConfirmarConfiguracionCommand, CancelarDialogoCommand);
    }

    [RelayCommand]
    private async Task ConfirmarConfiguracionAsync(CancellationToken ct)
    {
        ErrorConfiguracion = null;
        var valor = ValorConfiguracion.Trim();
        if (string.IsNullOrWhiteSpace(valor))
        {
            ErrorConfiguracion = "Ingrese un valor para la configuración.";
            return;
        }
        if (ConfiguracionEsDiasGracia && (!int.TryParse(valor, out var dias) || dias < 0 || dias > 365))
        {
            ErrorConfiguracion = "Los días de gracia deben ser un número entero entre 0 y 365.";
            return;
        }
        if (ConfiguracionEsInicioFiscal && !DateTime.TryParseExact(valor, "MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out _))
        {
            ErrorConfiguracion = "Use el formato MM-DD para el inicio del año fiscal, por ejemplo 01-01.";
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await EnviarAsync(new ActualizarConfiguracion(ClaveConfiguracion, valor,
                _sesion.UsuarioId, DescripcionConfiguracion?.Trim()), ct);
            if (!resultado.EsExitoso) { _navigationStore.MostrarErrores(resultado.Errores); return; }
            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Configuración actualizada correctamente.");
            await CargarConfiguracionesGeneralesAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando configuración...");
    }

    private static string NombreAmigable(string clave) => clave switch
    {
        "MONEDA" => "Moneda institucional",
        "NOMBRE_CAJA" => "Nombre de la institución",
        "DIAS_GRACIA_MORA" => "Días de gracia para mora",
        "INICIO_ANIO_FISCAL" => "Inicio del año fiscal",
        _ => clave.Replace('_', ' ').ToLowerInvariant()
    };
}
