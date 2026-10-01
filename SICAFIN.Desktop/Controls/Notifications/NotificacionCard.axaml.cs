using System;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SICAFIN.Desktop.Controls.Notifications;

/// <summary>
/// Tarjeta compacta de aviso: riel por tipo, tipo humanizado, mensaje a dos
/// líneas y fecha. Se puebla por código (<see cref="Configurar"/>) porque vive
/// dentro de popups donde los bindings no resuelven.
/// </summary>
public sealed partial class NotificacionCard : UserControl
{
    public NotificacionCard()
    {
        InitializeComponent();
    }

    public void Configurar(string tipo, string mensaje, string fechaTexto)
    {
        var (texto, pincel) = Presentacion(tipo);

        var rail = this.FindControl<Border>("RailBadge");
        if (rail is not null)
        {
            rail.Background = pincel;
        }

        var tipoTexto = this.FindControl<TextBlock>("TipoTexto");
        if (tipoTexto is not null)
        {
            tipoTexto.Text = texto;
        }

        var mensajeTexto = this.FindControl<TextBlock>("MensajeTexto");
        if (mensajeTexto is not null)
        {
            mensajeTexto.Text = mensaje;
        }

        var fecha = this.FindControl<TextBlock>("FechaTexto");
        if (fecha is not null)
        {
            fecha.Text = fechaTexto;
        }
    }

    private static (string Texto, IBrush Pincel) Presentacion(string tipo) => tipo switch
    {
        "CuotaVencida" => ("Cuota vencida", Pincel("ErrorColor")),
        "CreditoPorAprobar" => ("Crédito por aprobar", Pincel("WarningColor")),
        "TurnoSinCerrar" => ("Turno sin cerrar", Pincel("PrimaryColor")),
        _ => (SepararPascal(tipo), Pincel("TextSecondaryColor")),
    };

    private static IBrush Pincel(string clave)
    {
        if (Avalonia.Application.Current?.TryGetResource(clave, null, out var recurso) == true
            && recurso is IBrush pincel)
        {
            return pincel;
        }

        return Brushes.Gray;
    }

    private static string SepararPascal(string texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return "Aviso";
        }

        return Regex.Replace(texto, "(?<!^)([A-Z])", " $1");
    }
}
