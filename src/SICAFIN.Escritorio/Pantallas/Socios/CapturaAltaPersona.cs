using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Contratos.Socios;
using Opcion = SICAFIN.Escritorio.Pantallas.PantallaSociosViewModel.Opcion;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Borrador en memoria para el alta; se descarta al cerrar la captura o cambiar de sesión.</summary>
public sealed partial class CapturaAltaPersona : ObservableObject
{
    public RegistrarPersonaSolicitud Datos { get; } = new();
    public DireccionPersonaEntrada Direccion { get; } = new();
    public IReadOnlyList<Opcion> ClasesPersona { get; } = [new("N", "Natural"), new("J", "Jurídica")];
    public IReadOnlyList<Opcion> TiposDireccion { get; } = [new("DOMICILIO", "Domicilio"), new("TRABAJO", "Trabajo")];
    public IReadOnlyList<Opcion> EstadosCiviles { get; } =
    [
        new("SOLTERO", "Soltero/a"), new("CASADO", "Casado/a"), new("DIVORCIADO", "Divorciado/a"),
        new("VIUDO", "Viudo/a"), new("UNION_DE_HECHO", "Unión de hecho"), new("NO_APLICA", "No aplica"),
    ];
    public IReadOnlyList<Opcion> OpcionesPep { get; } = [new("", "Sin informar"), new("SI", "Sí"), new("NO", "No")];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsJuridica))]
    public partial Opcion? ClasePersona { get; set; }

    public bool EsJuridica => ClasePersona?.Codigo == "J";
    public Opcion? Documento { get; set; }
    public Opcion? EstadoCivil { get; set; }
    public Opcion? Pep { get; set; }
    public Opcion? TipoDireccion { get; set; }
    public Opcion? TipoContacto { get; set; }
    public DateTimeOffset? Nacimiento { get; set; }
    public DateTimeOffset? VigenciaDireccion { get; set; }
    public string? Ingreso { get; set; }
    public string? ValorContacto { get; set; }
    public bool ContactoPrincipal { get; set; }
}
