// Procedencia de geometrías vectoriales (DEC-88 / U-00 CA-10):
// Rutas SVG 24x24 adaptadas de Material Design Icons (https://pictogrammers.com/library/mdi/),
// Copyright Pictogrammers Contributors, bajo licencia Apache-2.0.

using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace SICAFIN.Escritorio.Controles.Primitivos;

/// <summary>
/// Registro de geometrías vectoriales 24×24 para <see cref="IconoSicafin"/>; garantiza renderizado
/// consistente en Windows 10/11 y en pruebas sin pantalla (<c>DEC-88</c>).
/// </summary>
public static class IconosSicafin
{
    private static readonly FrozenDictionary<IconoSicafin, string> Rutas =
        new Dictionary<IconoSicafin, string>
        {
            [IconoSicafin.Agregar] = "M19,13H13V19H11V13H5V11H11V5H13V11H19V13Z",
            [IconoSicafin.Actualizar] = "M17.65,6.35C16.2,4.9 14.21,4 12,4A8,8 0 0,0 4,12A8,8 0 0,0 12,20C15.73,20 18.84,17.45 19.73,14H17.65C16.83,16.33 14.61,18 12,18A6,6 0 0,1 6,12A6,6 0 0,1 12,6C13.66,6 15.14,6.69 16.22,7.78L13,11H20V4L17.65,6.35Z",
            [IconoSicafin.Buscar] = "M9.5,3A6.5,6.5 0 0,1 16,9.5C16,11.11 15.41,12.59 14.44,13.73L14.71,14H15.5L20.5,19L19,20.5L14,15.5V14.71L13.73,14.44C12.59,15.41 11.11,16 9.5,16A6.5,6.5 0 0,1 3,9.5A6.5,6.5 0 0,1 9.5,3M9.5,5C7,5 5,7 5,9.5C5,12 7,14 9.5,14C12,14 14,12 14,9.5C14,7 12,5 9.5,5Z",
            [IconoSicafin.Cerrar] = "M19,6.41L17.59,5L12,10.59L6.41,5L5,6.41L10.59,12L5,17.59L6.41,19L12,13.41L17.59,19L19,17.59L13.41,12L19,6.41Z",
            [IconoSicafin.LimpiarFiltro] = "M14.76,20.83L17.6,18L14.76,15.17L16.17,13.76L19,16.57L21.83,13.76L23.24,15.17L20.43,18L23.24,20.83L21.83,22.24L19,19.4L16.17,22.24L14.76,20.83M12,12V19.88C12.04,20.18 11.94,20.5 11.71,20.71C11.32,21.1 10.69,21.1 10.3,20.71L8.29,18.7C8.06,18.47 7.96,18.16 8,17.87V12H7.97L2.21,4.62C1.87,4.19 1.95,3.56 2.38,3.22C2.57,3.08 2.78,3 3,3H17C17.22,3 17.43,3.08 17.62,3.22C18.05,3.56 18.13,4.19 17.79,4.62L12.03,12H12Z",
            [IconoSicafin.BandejaVacia] = "M19,15H15A3,3 0 0,1 12,18A3,3 0 0,1 9,15H5V5H19M19,3H5C3.89,3 3,3.9 3,5V19A2,2 0 0,0 5,21H19A2,2 0 0,0 21,19V5A2,2 0 0,0 19,3Z",
            [IconoSicafin.Indicador] = "M3,17V19H9V17H3M3,5V7H13V5H3M13,21V19H21V17H13V15H11V21H13M7,9V11H3V13H7V15H9V9H7M21,13V11H11V13H21M15,9H17V7H21V5H17V3H15V9Z",
            [IconoSicafin.Informacion] = "M13,9H11V7H13M13,17H11V11H13M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2Z",
            [IconoSicafin.Advertencia] = "M13,14H11V10H13M13,18H11V16H13M1,21H23L12,2L1,21Z",
            [IconoSicafin.Error] = "M12,2C17.53,2 22,6.47 22,12C22,17.53 17.53,22 12,22C6.47,22 2,17.53 2,12C2,6.47 6.47,2 12,2M15.59,7L12,10.59L8.41,7L7,8.41L10.59,12L7,15.59L8.41,17L12,13.41L15.59,17L17,15.59L13.41,12L17,8.41L15.59,7Z",
            [IconoSicafin.Exito] = "M12,2A10,10 0 0,1 22,12A10,10 0 0,1 12,22A10,10 0 0,1 2,12A10,10 0 0,1 12,2M11,16.5L18,9.5L16.59,8.09L11,13.67L7.91,10.59L6.5,12L11,16.5Z",
            [IconoSicafin.Documento] = "M14,2H6A2,2 0 0,0 4,4V20A2,2 0 0,0 6,22H18A2,2 0 0,0 20,20V8L14,2M18,20H6V4H13V9H18V20Z",
            [IconoSicafin.Personas] = "M16,13C15.71,13 15.38,13 15.03,13.05C16.19,13.89 17,15 17,16.5V19H23V16.5C23,14.17 18.33,13 16,13M8,13C5.67,13 1,14.17 1,16.5V19H15V16.5C15,14.17 10.33,13 8,13M8,11A3,3 0 0,0 11,8A3,3 0 0,0 8,5A3,3 0 0,0 5,8A3,3 0 0,0 8,11M16,11A3,3 0 0,0 19,8A3,3 0 0,0 16,5A3,3 0 0,0 13,8A3,3 0 0,0 16,11Z",
            [IconoSicafin.Configuracion] = "M12,15.5A3.5,3.5 0 0,1 8.5,12A3.5,3.5 0 0,1 12,8.5A3.5,3.5 0 0,1 15.5,12A3.5,3.5 0 0,1 12,15.5M19.43,12.97C19.47,12.65 19.5,12.33 19.5,12C19.5,11.67 19.47,11.34 19.43,11L21.54,9.37C21.73,9.22 21.78,8.95 21.66,8.73L19.66,5.27C19.54,5.05 19.27,4.96 19.05,5.05L16.56,6.05C16.04,5.66 15.5,5.32 14.87,5.07L14.5,2.42C14.46,2.18 14.25,2 14,2H10C9.75,2 9.54,2.18 9.5,2.42L9.13,5.07C8.5,5.32 7.96,5.66 7.44,6.05L4.95,5.05C4.73,4.96 4.46,5.05 4.34,5.27L2.34,8.73C2.21,8.95 2.27,9.22 2.46,9.37L4.57,11C4.53,11.34 4.5,11.67 4.5,12C4.5,12.33 4.53,12.65 4.57,12.97L2.46,14.63C2.27,14.78 2.21,15.05 2.34,15.27L4.34,18.73C4.46,18.95 4.73,19.03 4.95,18.95L7.44,17.94C7.96,18.34 8.5,18.68 9.13,18.93L9.5,21.58C9.54,21.82 9.75,22 10,22H14C14.25,22 14.46,21.82 14.5,21.58L14.87,18.93C15.5,18.67 16.04,18.34 16.56,17.94L19.05,18.95C19.27,19.03 19.54,18.95 19.66,18.73L21.66,15.27C21.78,15.05 21.73,14.78 21.54,14.63L19.43,12.97Z",
            [IconoSicafin.Calendario] = "M19,19H5V8H19M16,1V3H8V1H6V3H5C3.89,3 3,3.89 3,5V19A2,2 0 0,0 5,21H19A2,2 0 0,0 21,19V5C21,3.89 20.1,3 19,3H18V1M17,12H12V17H17V12Z",
            [IconoSicafin.Menu] = "M3,6H21V8H3V6M3,11H21V13H3V11M3,16H21V18H3V16Z",
            [IconoSicafin.PanelColapsar] = "M15.41,16.58L10.83,12L15.41,7.41L14,6L8,12L14,18L15.41,16.58Z",
            [IconoSicafin.PanelExpandir] = "M8.59,16.58L13.17,12L8.59,7.41L10,6L16,12L10,18L8.59,16.58Z",
            [IconoSicafin.Institucion] = "M11.5,1L2,6V8H21V6M16,10V17H19V10M2,22H21V19H2M10,10V17H13V10M4,10V17H7V10H4Z",
            [IconoSicafin.Seguridad] = "M12,1L3,5V11C3,16.55 6.84,21.74 12,23C17.16,21.74 21,16.55 21,11V5L12,1M12,7C13.4,7 14.8,8.1 14.8,9.5V11C15.4,11 16,11.6 16,12.3V15.8C16,16.4 15.4,17 14.7,17H9.2C8.6,17 8,16.4 8,15.7V12.2C8,11.6 8.6,11 9.2,11V9.5C9.2,8.1 10.6,7 12,7M12,8.2C11.2,8.2 10.5,8.7 10.5,9.5V11H13.5V9.5C13.5,8.7 12.8,8.2 12,8.2Z",
            [IconoSicafin.Contabilidad] = "M7,2H17A2,2 0 0,1 19,4V20A2,2 0 0,1 17,22H7A2,2 0 0,1 5,20V4A2,2 0 0,1 7,2M7,4V8H17V4H7M7,10V12H9V10H7M11,10V12H13V10H11M15,10V12H17V10H15M7,14V16H9V14H7M11,14V16H13V14H11M15,14V16H17V14H15M7,18V20H9V18H7M11,18V20H13V18H11M15,18V20H17V18H15Z",
            [IconoSicafin.Ayuda] = "M11,18H13V16H11V18M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2M12,20C7.59,20 4,16.41 4,12C4,7.59 7.59,4 12,4C16.41,4 20,7.59 20,12C20,16.41 16.41,20 12,20M12,6A4,4 0 0,0 8,10H10A2,2 0 0,1 12,8A2,2 0 0,1 14,10C14,12 11,11.75 11,15H13C13,12.75 16,12.5 16,10A4,4 0 0,0 12,6Z",
            [IconoSicafin.Ahorros] = "M19.83,7.5L18.23,6.44C17.89,6.21 17.64,5.88 17.5,5.5C17.27,4.88 16.92,4.31 16.47,3.83C16.86,3.11 16.8,2.21 16.29,1.56C15.5,2.04 14.95,2.81 14.77,3.72C13.9,3.26 12.92,3 11.88,3C10.5,3 9.21,3.42 8.15,4.15C7.3,3.83 6.29,4.08 5.7,4.82C5.15,5.5 5.05,6.45 5.44,7.23C4.53,8.32 4,9.72 4,11.25C4,13.68 5.39,15.79 7.42,16.84L7.86,19.34C7.95,19.72 8.29,20 8.68,20H10.5C10.97,20 11.35,19.62 11.35,19.15V18H13.65V19.15C13.65,19.62 14.03,20 14.5,20H16.32C16.71,20 17.05,19.72 17.14,19.34L17.5,17.27C18.58,16.65 19.44,15.69 19.95,14.54L21.3,14.09C21.72,13.95 22,13.56 22,13.12V10.5C22,9.14 21.11,7.96 19.83,7.5M20,12.56L18.43,13.09C18.1,14.37 17.23,15.44 16.05,16.03L15.58,18H15.15V16H9.85V18H9.42L8.92,15.18C7.17,14.5 6,13.02 6,11.25C6,9.56 7.06,8.09 8.59,7.5C8.59,7.5 8.5,6.8 9,6.25C9.83,5.47 10.82,5 11.88,5C13.86,5 15.54,6.21 16.25,7.93L16.56,8.68L18.72,9.4C19.48,9.65 20,10.37 20,11.17V12.56M15,9.5A1,1 0 0,1 14,10.5A1,1 0 0,1 13,9.5A1,1 0 0,1 14,8.5A1,1 0 0,1 15,9.5Z",
            [IconoSicafin.Creditos] = "M20,6C20.58,6 21.05,6.2 21.42,6.59C21.8,7 22,7.45 22,8V19C22,19.55 21.8,20 21.42,20.41C21.05,20.8 20.58,21 20,21H4C3.42,21 2.95,20.8 2.58,20.41C2.2,20 2,19.55 2,19V8C2,7.45 2.2,7 2.58,6.59C2.95,6.2 3.42,6 4,6H8V4C8,3.42 8.2,2.95 8.58,2.58C8.95,2.2 9.42,2 10,2H14C14.58,2 15.05,2.2 15.42,2.58C15.8,2.95 16,3.42 16,4V6H20M4,8V19H20V8H4M14,6V4H10V6H14Z",
        }.ToFrozenDictionary();

    private static readonly ConcurrentDictionary<IconoSicafin, StreamGeometry> Geometrias = new();

    /// <summary>Obtiene la geometría vectorial asociada al icono, o <c>null</c> para <see cref="IconoSicafin.Ninguno"/>.</summary>
    public static Geometry? ObtenerGeometria(IconoSicafin icono) =>
        Rutas.TryGetValue(icono, out var ruta)
            ? Geometrias.GetOrAdd(icono, static (_, datos) => StreamGeometry.Parse(datos), ruta)
            : null;
}

/// <summary>Convierte un valor <see cref="IconoSicafin"/> en su <see cref="Geometry"/> para <see cref="Avalonia.Controls.PathIcon"/>.</summary>
public sealed class IconoAGeometriaConverter : IValueConverter
{
    /// <summary>Instancia compartida del convertidor.</summary>
    public static IconoAGeometriaConverter Instancia { get; } = new();

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is IconoSicafin icono ? IconosSicafin.ObtenerGeometria(icono) : null;

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
