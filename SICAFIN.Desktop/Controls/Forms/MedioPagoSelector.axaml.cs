using System;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Forms;

/// <summary>Selector nativo de medios de pago; comparte presentación y selección por ID.</summary>
public sealed partial class MedioPagoSelector : ComboBox
{
    protected override Type StyleKeyOverride => typeof(ComboBox);

    public MedioPagoSelector() => InitializeComponent();
}
