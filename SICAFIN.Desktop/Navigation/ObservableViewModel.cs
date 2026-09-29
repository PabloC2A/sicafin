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
        AsignarError(propiedad, valido ? null : TextosValidacion.Escriba(nombreCampo));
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
        AsignarError(propiedad, valido ? null : TextosValidacion.MontoMayorACero(nombreCampo));
        return valido;
    }

    /// <summary>
    /// La opción elegida debe existir (el id no puede ser vacío).
    /// Cubre ValidarSucursal/Caja/Cajero/Rol/MedioPago/etc. en todas las pantallas.
    /// </summary>
    /// <returns>True si es válido.</returns>
    protected bool ValidarSeleccion(Guid seleccionadoId, string propiedad, string mensaje)
    {
        ArgumentNullException.ThrowIfNull(propiedad);
        ArgumentNullException.ThrowIfNull(mensaje);

        bool valido = seleccionadoId != Guid.Empty;
        AsignarError(propiedad, valido ? null : mensaje);
        return valido;
    }

    /// <summary>
    /// La opción elegida debe existir (variante para id anulable).
    /// </summary>
    /// <returns>True si es válido.</returns>
    protected bool ValidarSeleccion(Guid? seleccionadoId, string propiedad, string mensaje)
    {
        ArgumentNullException.ThrowIfNull(propiedad);
        ArgumentNullException.ThrowIfNull(mensaje);

        bool valido = seleccionadoId is not null && seleccionadoId != Guid.Empty;
        AsignarError(propiedad, valido ? null : mensaje);
        return valido;
    }

    /// <summary>
    /// La opción elegida debe existir dentro del catálogo (variante para
    /// validar contra la lista, ej.: formas de pago disponibles).
    /// </summary>
    /// <returns>True si es válido.</returns>
    protected bool ValidarSeleccion(System.Collections.Generic.IEnumerable<Guid> idsDisponibles, Guid seleccionadoId, string propiedad, string mensaje)
    {
        ArgumentNullException.ThrowIfNull(idsDisponibles);
        ArgumentNullException.ThrowIfNull(propiedad);
        ArgumentNullException.ThrowIfNull(mensaje);

        bool valido = System.Linq.Enumerable.Contains(idsDisponibles, seleccionadoId);
        AsignarError(propiedad, valido ? null : mensaje);
        return valido;
    }

    /// <summary>
    /// El monto debe ser mayor a $ 0.00. Cubre los 10 validadores de monto clonados.
    /// </summary>
    /// <returns>True si es válido.</returns>
    protected bool ValidarMontoPositivo(decimal? monto, string propiedad, string nombre = "monto")
    {
        ArgumentNullException.ThrowIfNull(propiedad);
        ArgumentNullException.ThrowIfNull(nombre);

        bool valido = monto is > 0;
        AsignarError(propiedad, valido ? null : TextosValidacion.MontoMayorACero(nombre));
        return valido;
    }

    /// <summary>
    /// El monto no puede ser negativo (pero sí cero o vacío).
    /// Cubre fondo inicial, depósito inicial y conteo de caja.
    /// </summary>
    /// <returns>True si es válido.</returns>
    protected bool ValidarMontoNoNegativo(decimal? monto, string propiedad, string nombre = "monto")
    {
        ArgumentNullException.ThrowIfNull(propiedad);
        ArgumentNullException.ThrowIfNull(nombre);

        bool valido = monto is null or >= 0;
        AsignarError(propiedad, valido ? null : $"El {nombre} no puede ser negativo.");
        return valido;
    }

    /// <summary>
    /// El número entero debe ser mayor a cero (plazos, días).
    /// </summary>
    /// <returns>True si es válido.</returns>
    protected bool ValidarEnteroPositivo(int? valor, string propiedad, string nombre = "valor")
    {
        ArgumentNullException.ThrowIfNull(propiedad);
        ArgumentNullException.ThrowIfNull(nombre);

        bool valido = valor is > 0;
        AsignarError(propiedad, valido ? null : $"El {nombre} debe ser mayor a cero.");
        return valido;
    }

    /// <summary>
    /// Rango de fechas válido: ambas fechas elegidas y fin posterior al inicio.
    /// Cubre pausa de atraso, feriados y libro diario.
    /// </summary>
    /// <returns>True si el rango es válido.</returns>
    protected bool ValidarRangoFechas(DateOnly? desde, DateOnly? hasta, string propiedadDesde, string propiedadHasta)
    {
        ArgumentNullException.ThrowIfNull(propiedadDesde);
        ArgumentNullException.ThrowIfNull(propiedadHasta);

        if (desde is null || hasta is null)
        {
            AsignarError(propiedadDesde, desde is null ? TextosValidacion.ElijaFechaInicio : null);
            AsignarError(propiedadHasta, hasta is null ? TextosValidacion.ElijaFechaFin : null);
            return false;
        }

        if (hasta < desde)
        {
            AsignarError(propiedadDesde, TextosValidacion.RangoFechasInvalido);
            AsignarError(propiedadHasta, null);
            return false;
        }

        AsignarError(propiedadDesde, null);
        AsignarError(propiedadHasta, null);
        return true;
    }

    /// <summary>
    /// Rango de fechas válido (variante DateTime). Misma regla que <see cref="ValidarRangoFechas(DateOnly?, DateOnly?, string, string)"/>.
    /// </summary>
    /// <returns>True si el rango es válido.</returns>
    protected bool ValidarRangoFechas(DateTime? desde, DateTime? hasta, string propiedadDesde, string propiedadHasta)
    {
        ArgumentNullException.ThrowIfNull(propiedadDesde);
        ArgumentNullException.ThrowIfNull(propiedadHasta);

        DateOnly? d = desde.HasValue ? DateOnly.FromDateTime(desde.Value) : null;
        DateOnly? h = hasta.HasValue ? DateOnly.FromDateTime(hasta.Value) : null;
        return ValidarRangoFechas(d, h, propiedadDesde, propiedadHasta);
    }

    /// <summary>
    /// Si el pago no es en efectivo, exige número de referencia o comprobante.
    /// </summary>
    /// <returns>True si es válido.</returns>
    protected bool ValidarReferenciaNoEfectivo(string? referencia, bool exigeReferencia, string propiedad)
    {
        ArgumentNullException.ThrowIfNull(propiedad);

        bool valido = !exigeReferencia || !string.IsNullOrWhiteSpace(referencia);
        AsignarError(propiedad, valido ? null : TextosValidacion.ReferenciaNoEfectivo);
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
