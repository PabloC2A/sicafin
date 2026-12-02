using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Controles.Primitivos;

/// <summary>
/// Insignia semántica reutilizable que asigna el estilo visual institucional definido en
/// <c>Temas/Insignias.axaml</c> según <see cref="Tipo"/>.
/// </summary>
public sealed partial class InsigniaEstado : UserControl
{
    /// <summary>Propiedad de texto visible dentro de la insignia.</summary>
    public static readonly StyledProperty<string> TextoProperty =
        AvaloniaProperty.Register<InsigniaEstado, string>(nameof(Texto), string.Empty);

    /// <summary>Propiedad de tipo semántico de estado.</summary>
    public static readonly StyledProperty<string> TipoProperty =
        AvaloniaProperty.Register<InsigniaEstado, string>(nameof(Tipo), "activa");

    /// <summary>Texto visible de la insignia.</summary>
    public string Texto
    {
        get => GetValue(TextoProperty);
        set => SetValue(TextoProperty, value);
    }

    /// <summary>Tipo semántico (<c>activa</c>, <c>aprobada</c>, <c>pagada</c>, <c>pendiente</c>, <c>rechazada</c>, <c>vencida</c>, <c>anulada</c>, <c>inactiva</c>).</summary>
    public string Tipo
    {
        get => GetValue(TipoProperty);
        set => SetValue(TipoProperty, value);
    }

    /// <summary>Inicializa una nueva insignia de estado.</summary>
    public InsigniaEstado()
    {
        InitializeComponent();
        ActualizarClase();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TipoProperty)
        {
            ActualizarClase();
        }
    }

    private void ActualizarClase()
    {
        var borde = this.FindControl<Border>("BordeInsignia");
        if (borde is null)
        {
            return;
        }

        var variante = (Tipo ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "activa" or "activo" or "info" or "active" => "insignia-activa",
            "aprobada" or "aprobado" or "approved" => "insignia-aprobada",
            "pagada" or "pagado" or "exito" or "paid" or "success" => "insignia-pagada",
            "pendiente" or "advertencia" or "suspendido" or "solicitado" or "pending" or "warning" => "insignia-pendiente",
            "rechazada" or "rechazado" or "error" or "rejected" => "insignia-rechazada",
            "vencida" or "vencido" or "expired" => "insignia-vencida",
            "anulada" or "anulado" or "cancelado" or "cancelled" => "insignia-anulada",
            "inactiva" or "inactivo" or "cerrada" or "cerrado" or "retirado" or "inactive" => "insignia-inactiva",
            _ => "insignia-inactiva",
        };

        borde.Classes.Clear();
        borde.Classes.Add("insignia");
        borde.Classes.Add(variante);
    }
}
