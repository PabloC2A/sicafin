using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material.Icons;
using Material.Icons.Avalonia;
using SICAFIN.Desktop.Presentation.Notificaciones;

namespace SICAFIN.Desktop.Controls.Notificaciones;

/// <summary>
/// Vista previa de un aviso dentro de la bandeja.
/// </summary>
public sealed partial class NotificacionCard : UserControl
{
    private string _tipo = string.Empty;
    private string _mensaje = string.Empty;
    private string _fecha = string.Empty;
    private bool _mostrarCheck;
    private bool _compacta;
    public Action? AlMarcarLeida { get; set; }
    private Action? _alAbrir;

    public void ConfigurarDestino(string? texto, Action? alAbrir)
    {
        _alAbrir = alAbrir;
        var boton = this.FindControl<Button>("AbrirButton")!;
        boton.Content = texto;
        boton.IsVisible = alAbrir is not null && !string.IsNullOrWhiteSpace(texto);
        Avalonia.Automation.AutomationProperties.SetName(boton, $"{texto ?? "Ver detalle"}, {PresentacionAviso.Titulo(_tipo)}");
    }

    public NotificacionCard()
    {
        InitializeComponent();
        this.FindControl<Button>("AbrirButton")!.Click += (_, _) => _alAbrir?.Invoke();
        ActualThemeVariantChanged += (_, _) => Configurar(_tipo, _mensaje, _fecha, _mostrarCheck, _compacta);
        var marcar = this.FindControl<Button>("MarcarButton");
        if (marcar is not null)
        {
            marcar.Click += (_, _) => AlMarcarLeida?.Invoke();
        }
    }

    public void Configurar(string tipo, string mensaje, string fechaTexto, bool mostrarCheck = true, bool compacta = false)
    {
        _tipo = tipo;
        _mensaje = mensaje;
        _fecha = fechaTexto;
        _mostrarCheck = mostrarCheck;
        _compacta = compacta;
        var texto = PresentacionAviso.Titulo(tipo);
        var (pincel, icono) = Apariencia(tipo);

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
        if (this.FindControl<TextBlock>("PrioridadTexto") is { } prioridad)
            prioridad.Text = PresentacionAviso.RequiereRevision(tipo) ? "Requiere revisión" : "Informativo";
        if (this.FindControl<TextBlock>("EstadoTexto") is { } estado)
            estado.IsVisible = !compacta;

        var mensajeTexto = this.FindControl<TextBlock>("MensajeTexto");
        if (mensajeTexto is not null)
        {
            mensajeTexto.Text = mensaje;
            mensajeTexto.MaxLines = compacta ? 2 : 0;
            mensajeTexto.TextTrimming = compacta ? TextTrimming.CharacterEllipsis : TextTrimming.None;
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

    private static (IBrush Pincel, MaterialIconKind Icono) Apariencia(string tipo) => tipo switch
    {
        "CuotaVencida" => (Pincel("WarningTextColor"), MaterialIconKind.AlertCircleOutline),
        "CreditoPorAprobar" => (Pincel("WarningTextColor"), MaterialIconKind.ClockOutline),
        "TurnoSinCerrar" or "CierrePendiente" => (Pincel("WarningTextColor"), MaterialIconKind.CashRegister),
        "ProvisionGenerada" => (Pincel("PrimaryColor"), MaterialIconKind.FileDocumentOutline),
        _ => (Pincel("TextSecondaryColor"), MaterialIconKind.BellOutline),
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

}
