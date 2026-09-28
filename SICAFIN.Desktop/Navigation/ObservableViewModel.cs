using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace SICAFIN.Desktop.Navigation;

/// <summary>
/// Raíz observable de presentación: <see cref="ObservableObject"/> + partial
/// para el generador de CommunityToolkit + validación de campos
/// (<see cref="INotifyDataErrorInfo"/> con helpers) para errores inline.
/// Sin estado ocupado (eso vive en ViewModelBase).
///
/// Jerarquía intencional (nombres distintos a propósito):
/// <see cref="ObservableViewModel"/> (infra de navegación: Shell, Sidebar, store)
/// ← <see cref="ViewModels.ViewModelBase"/> (pantallas: Ocupado + EjecutarOperacionAsync).
/// </summary>
public abstract partial class ObservableViewModel : ObservableObject, INotifyDataErrorInfo
{
    private readonly Dictionary<string, List<string>> erroresValidacion = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public bool HasErrors => erroresValidacion.Count != 0;

    /// <inheritdoc />
    public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;

    /// <inheritdoc />
    public IEnumerable GetErrors(string? propertyName)
    {
        if (string.IsNullOrEmpty(propertyName))
        {
            return Array.Empty<string>();
        }

        return erroresValidacion.TryGetValue(propertyName, out List<string>? mensajes)
            ? mensajes
            : Array.Empty<string>();
    }

    /// <summary>
    /// Primer mensaje de error de la propiedad, o null si es válida.
    /// Para textos de error inline bajo el campo (receta Fase 1).
    /// </summary>
    protected string? ObtenerError(string propiedad)
    {
        ArgumentNullException.ThrowIfNull(propiedad);

        return erroresValidacion.TryGetValue(propiedad, out List<string>? mensajes) && mensajes.Count != 0
            ? mensajes[0]
            : null;
    }

    /// <summary>
    /// Asigna el error de una propiedad; con mensaje nulo o vacío la limpia.
    /// Avalonia lo refleja solo en el control bindeado a esa propiedad
    /// (borde rojo + pseudoclase <c>:error</c>).
    /// </summary>
    protected void AsignarError(string propiedad, string? mensaje)
    {
        ArgumentNullException.ThrowIfNull(propiedad);

        if (string.IsNullOrWhiteSpace(mensaje))
        {
            if (erroresValidacion.Remove(propiedad))
            {
                NotificarErrorCambiado(propiedad);
            }

            return;
        }

        erroresValidacion[propiedad] = new List<string> { mensaje };
        NotificarErrorCambiado(propiedad);
    }

    /// <summary>Limpia todos los errores (al reintentar un guardado, por ejemplo).</summary>
    protected void LimpiarErrores()
    {
        if (erroresValidacion.Count == 0)
        {
            return;
        }

        string[] afectadas = new string[erroresValidacion.Count];
        erroresValidacion.Keys.CopyTo(afectadas, 0);
        erroresValidacion.Clear();

        foreach (string propiedad in afectadas)
        {
            NotificarErrorCambiado(propiedad);
        }
    }

    private void NotificarErrorCambiado(string propiedad)
    {
        ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(propiedad));
        OnPropertyChanged(nameof(HasErrors));
        AlCambiarError(propiedad);
    }

    /// <summary>
    /// Hook para que la derivada refresque textos de error de campos sin control
    /// bindeado (selectores, colecciones). Se invoca tras cada cambio de error.
    /// </summary>
    protected virtual void AlCambiarError(string propiedad)
    {
    }

    /// <summary>
    /// Revalida el campo solo si ya tiene error: validación en vivo que no molesta
    /// al cargar (los errores aparecen al guardar y se limpian al corregir).
    /// La derivada además llama a <c>XCommand.NotifyCanExecuteChanged()</c>.
    /// </summary>
    protected void RevalidarSiTieneError(string propiedad, Func<bool> validar)
    {
        ArgumentNullException.ThrowIfNull(propiedad);
        ArgumentNullException.ThrowIfNull(validar);

        if (ObtenerError(propiedad) is null)
        {
            return;
        }

        validar();
    }

    /// <summary>
    /// El valor no puede ser nulo, vacío ni solo espacios. Limpia el error si es válido.
    /// </summary>
    /// <returns>True si es válido.</returns>
    protected bool ValidarRequerido(string? valor, string propiedad, string nombreCampo)
    {
        ArgumentNullException.ThrowIfNull(propiedad);
        ArgumentNullException.ThrowIfNull(nombreCampo);

        bool valido = !string.IsNullOrWhiteSpace(valor);
        AsignarError(propiedad, valido ? null : $"El campo {nombreCampo} es obligatorio.");
        return valido;
    }

    /// <summary>
    /// El monto debe ser mayor que cero. Limpia el error si es válido.
    /// </summary>
    /// <returns>True si es válido.</returns>
    protected bool ValidarPositivo(decimal valor, string propiedad, string nombreCampo)
    {
        ArgumentNullException.ThrowIfNull(propiedad);
        ArgumentNullException.ThrowIfNull(nombreCampo);

        bool valido = valor > 0;
        AsignarError(propiedad, valido ? null : $"El campo {nombreCampo} debe ser mayor que cero.");
        return valido;
    }

    /// <summary>
    /// El valor debe estar dentro del intervalo (límites incluidos). Limpia el error si es válido.
    /// </summary>
    /// <returns>True si es válido.</returns>
    protected bool ValidarRango<T>(T valor, T minimo, T maximo, string propiedad, string nombreCampo)
        where T : IComparable<T>
    {
        ArgumentNullException.ThrowIfNull(valor);
        ArgumentNullException.ThrowIfNull(propiedad);
        ArgumentNullException.ThrowIfNull(nombreCampo);

        bool valido = valor.CompareTo(minimo) >= 0 && valor.CompareTo(maximo) <= 0;
        AsignarError(propiedad, valido ? null : $"El campo {nombreCampo} debe estar entre {minimo} y {maximo}.");
        return valido;
    }
}
