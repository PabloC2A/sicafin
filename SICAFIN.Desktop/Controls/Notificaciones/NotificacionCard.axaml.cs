using System;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material.Icons;
using Material.Icons.Avalonia;

namespace SICAFIN.Desktop.Controls.Notificaciones;

/// <summary>
/// Fila estilo Mifos: icono por tipo en círculo tenue (paleta SICAFIN),
/// tipo de aviso, mensaje completo, fecha y acción individual de lectura.
/// Se puebla por código (<see cref="Configurar"/>) porque vive dentro de
/// popups donde los bindings no resuelven.
/// </summary>
public sealed partial class NotificacionCard : UserControl
{
    private string _tipo = string.Empty;
    private string _mensaje = string.Empty;
    private string _fecha = string.Empty;
    private bool _mostrarCheck;
    public Action? AlMarcarLeida { get; set; }
    private Action? _alAbrir;

    public void ConfigurarDestino(string? texto, Action? alAbrir)
    {
        _alAbrir = alAbrir;
        var boton = this.FindControl<Button>("AbrirButton")!;
        boton.Content = texto;
        boton.IsVisible = alAbrir is not null && !string.IsNullOrWhiteSpace(texto);
        Avalonia.Automation.AutomationProperties.SetName(boton, $"{texto ?? "Abrir operación"}: {Presentacion(_tipo).Texto}");
    }

    public NotificacionCard()
    {
        InitializeComponent();
        this.FindControl<Button>("AbrirButton")!.Click += (_, _) => _alAbrir?.Invoke();
        ActualThemeVariantChanged += (_, _) => Configurar(_tipo, _mensaje, _fecha, _mostrarCheck);
        var marcar = this.FindControl<Button>("MarcarButton");
        if (marcar is not null)
        {
            marcar.Click += (_, _) => AlMarcarLeida?.Invoke();
        }
    }

    public void Configurar(string tipo, string mensaje, string fechaTexto, bool mostrarCheck = true)
    {
        _tipo = tipo;
        _mensaje = mensaje;
        _fecha = fechaTexto;
        _mostrarCheck = mostrarCheck;
        var (texto, pincel, icono) = Presentacion(tipo);

        var fondo = this.FindControl<Border>("IconoFondo");
        if (fondo is not null)
        {
            fondo.Background = pincel;
        }

        var iconoControl = this.FindControl<MaterialIcon>("IconoTipo");
        if (iconoControl is not null)
        {
            iconoControl.Kind = icono;
            iconoControl.Foreground = pincel;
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
            fecha.IsVisible = !string.IsNullOrWhiteSpace(fechaTexto);
        }

        var marcar = this.FindControl<Button>("MarcarButton");
        if (marcar is not null)
        {
            marcar.IsVisible = mostrarCheck;
            Avalonia.Automation.AutomationProperties.SetName(marcar, $"Marcar como leído: {texto}, {fechaTexto}");
        }
    }

    private static (string Texto, IBrush Pincel, MaterialIconKind Icono) Presentacion(string tipo) => tipo switch
    {
        "CuotaVencida" => ("Cuota vencida", Pincel("ErrorColor"), MaterialIconKind.AlertCircleOutline),
        "CreditoPorAprobar" => ("Crédito por aprobar", Pincel("WarningColor"), MaterialIconKind.ClockOutline),
        "TurnoSinCerrar" => ("Turno sin cerrar", Pincel("PrimaryColor"), MaterialIconKind.CashRegister),
        "CierrePendiente" => ("Cierre pendiente", Pincel("WarningColor"), MaterialIconKind.CashRegister),
        "ProvisionGenerada" => ("Provisión generada", Pincel("PrimaryColor"), MaterialIconKind.FileDocumentOutline),
        _ => (SepararPascal(tipo), Pincel("TextSecondaryColor"), MaterialIconKind.BellOutline),
    };

    private static IBrush Pincel(string clave)
    {
        if (Avalonia.Application.Current?.TryGetResource(clave, Avalonia.Application.Current.ActualThemeVariant, out var recurso) == true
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
