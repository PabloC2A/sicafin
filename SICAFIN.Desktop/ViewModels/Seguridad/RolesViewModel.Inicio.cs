using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Desktop.ViewModels.Inicio;

namespace SICAFIN.Desktop.ViewModels.Seguridad;

public sealed record AccesoInicioRol(string Titulo, string Indicadores, string PermisoTexto, string Estado, string TipoEstado);

public sealed partial class RolesViewModel
{
    [ObservableProperty]
    private bool _soloPermisosInicio;

    public bool MostrarVistaInicio => PuedeGestionar && (MostrarFormulario || RolSeleccionado is not null);
    public IReadOnlyList<AccesoInicioRol> AccesosInicio { get; private set; } = [];
    public string ResumenInicio { get; private set; } = string.Empty;

    partial void OnSoloPermisosInicioChanged(bool value) => FiltrarGruposDePermisos();

    private void FiltrarGruposDePermisos()
    {
        foreach (var grupo in GruposPermisos) grupo.Filtrar(BusquedaPermisos, SoloPermisosInicio);
        OnPropertyChanged(nameof(SinResultadosPermisos));
    }

    private void ActualizarVistaInicio()
    {
        if (MostrarVistaInicio)
        {
            var activo = MostrarFormulario || RolSeleccionado is { Activo: true };
            var permisos = MostrarFormulario ? Permisos.Where(p => p.Seleccionado).Select(p => p.Nombre) : RolSeleccionado!.Permisos;
            var concedidos = permisos.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var disponibles = 0;
            AccesosInicio = CatalogoInicio.Grupos.Select(grupo =>
            {
                var habilitado = activo && concedidos.Contains(grupo.Permiso);
                if (habilitado) disponibles++;
                return new AccesoInicioRol(grupo.Titulo, grupo.Indicadores,
                    $"{grupo.Permiso} · {grupo.Alcance}",
                    habilitado ? "Visible" : "Sin acceso", habilitado ? "success" : "cancelled");
            }).ToArray();
            ResumenInicio = !activo ? "Rol inactivo. Los permisos se conservan para consulta."
                : disponibles > 0 ? $"{disponibles} de {AccesosInicio.Count} secciones visibles"
                : "Sin indicadores de Inicio asignados.";
        }
        else
        {
            AccesosInicio = [];
            ResumenInicio = string.Empty;
        }

        OnPropertyChanged(nameof(MostrarVistaInicio));
        OnPropertyChanged(nameof(AccesosInicio));
        OnPropertyChanged(nameof(ResumenInicio));
    }
}
