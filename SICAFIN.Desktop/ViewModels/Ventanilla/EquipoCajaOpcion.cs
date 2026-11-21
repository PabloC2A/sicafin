using System;

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

public sealed record EquipoCajaOpcion(Guid Id, string Nombre)
{
    // Avalonia usa ToString() como valor accesible de la selección con el desplegable cerrado.
    public override string ToString() => Nombre;
}
