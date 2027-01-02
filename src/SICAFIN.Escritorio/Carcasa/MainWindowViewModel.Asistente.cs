using System.Security.Cryptography;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio;

/// <summary>Guía disponible para la sesión y su avance local de lectura.</summary>
public sealed record TarjetaGuiaAsistente(string Id, string Seccion, string Titulo, string Descripcion, string Progreso, double Porcentaje, bool TieneAvance);

public sealed partial class MainWindowViewModel
{
    private const string IdRecorridoCompleto = "completo";
    private readonly ServicioProgresoGuias _progresoGuias = new();
    private ContextoSesionCliente? _contextoGuias;
    private IReadOnlyList<GrupoGuia> _gruposGuias = [];

    [ObservableProperty]
    public partial IReadOnlyList<string> ModulosAsistente { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GruposAsistente))]
    public partial string? ModuloAsistente { get; set; }

    public IReadOnlyList<TarjetaGuiaAsistente> GruposAsistente => _gruposGuias
        .Where(grupo => grupo.Seccion == ModuloAsistente)
        .Select(CrearTarjeta)
        .ToArray();

    public bool PuedeAbrirCajaAsistente => BuscarGuia(GuiasEscritorio.IdRecorridoCaja) is not null;

    public string TextoRecorridoAsistente
    {
        get
        {
            var recorrido = CrearRecorridoCompleto();
            var vistos = ContarVisitados(recorrido);
            return vistos > 0 && vistos < recorrido.Pasos.Count
                ? $"Retomar · {vistos} de {recorrido.Pasos.Count}"
                : "Recorrido completo";
        }
    }

    public double ProgresoGlobalAsistente
    {
        get
        {
            var recorrido = CrearRecorridoCompleto();
            var total = recorrido.Pasos.Count;
            if (total == 0)
            {
                return 0;
            }

            var visitados = _gruposGuias.Append(recorrido).SelectMany(grupo =>
                _progresoGuias.Obtener(IdProgreso(grupo)).Visitados
                    .Where(indice => indice >= 0 && indice < grupo.Pasos.Count)
                    .Select(indice => grupo.Pasos[indice]))
                .Distinct().Count();
            return 100d * visitados / total;
        }
    }

    public bool SugerenciasAsistente
    {
        get => _progresoGuias.Sugerencias;
        set
        {
            if (PuedeAbrirAsistente && _contextoGuias is not null && SugerenciasAsistente != value)
            {
                _progresoGuias.Sugerencias = value;
                OnPropertyChanged();
            }
        }
    }

    [RelayCommand]
    private void AbrirRecorridoAsistente() => AbrirGrupo(CrearRecorridoCompleto());

    [RelayCommand]
    private void AbrirCajaAsistente() => AbrirGrupo(BuscarGuia(GuiasEscritorio.IdRecorridoCaja));

    [RelayCommand]
    private void AbrirGrupoAsistente(string? id)
    {
        if (MostrarAyudaEscritorio && !MostrarGuiaAyuda)
        {
            AbrirGrupo(BuscarGuia(id));
        }
    }

    [RelayCommand]
    private void ReiniciarGrupoAsistente(string? id)
    {
        if (!PuedeAbrirAsistente || !MostrarAyudaEscritorio || MostrarGuiaAyuda || id is null)
        {
            return;
        }

        var grupo = id == IdRecorridoCompleto ? CrearRecorridoCompleto() : BuscarGuia(id);
        if (grupo is not null)
        {
            _progresoGuias.Reiniciar(IdProgreso(grupo));
            NotificarMenuAsistente();
        }
    }

    private GrupoGuia? BuscarGuia(string? id) => _gruposGuias.FirstOrDefault(grupo => grupo.Id == id);

    private GrupoGuia CrearRecorridoCompleto() => new(IdRecorridoCompleto, "Inicio", "Recorrido completo",
        "Conozca las pantallas y herramientas disponibles para su sesión.",
        _gruposGuias.SelectMany(grupo => grupo.Pasos).Distinct().ToArray());

    private static string IdProgreso(GrupoGuia grupo)
    {
        if (grupo.Id.StartsWith("pantalla-", StringComparison.Ordinal))
        {
            return grupo.Id;
        }

        // Los recorridos compuestos pueden cambiar su orden al variar las capacidades.
        // Su avance por índices solo se reutiliza con la misma composición autorizada.
        var pasos = string.Join('\u001e', grupo.Pasos.Select(paso =>
            $"{paso.TipoPantalla?.Name}\u001f{paso.Ancla}\u001f{paso.NombreObjetivo}\u001f{paso.Titulo}\u001f{paso.Explicacion}"));
        var huella = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pasos)));
        return $"{grupo.Id}-{huella}";
    }

    private int ContarVisitados(GrupoGuia grupo) => _progresoGuias.Obtener(IdProgreso(grupo)).Visitados
        .Count(paso => paso >= 0 && paso < grupo.Pasos.Count);

    private TarjetaGuiaAsistente CrearTarjeta(GrupoGuia grupo)
    {
        var vistos = ContarVisitados(grupo);
        var total = grupo.Pasos.Count;
        var finalizado = vistos == total && _progresoGuias.Obtener(IdProgreso(grupo)).Finalizado;
        return new(grupo.Id, grupo.Seccion, grupo.Titulo, grupo.Descripcion,
            finalizado ? "Guía finalizada" : $"{vistos} de {total} pasos vistos",
            total == 0 ? 0 : 100d * vistos / total, vistos > 0);
    }

    private void CambiarUsuarioAsistente(ContextoSesionCliente? contexto)
    {
        CerrarAyuda();
        _contextoGuias = contexto;
        _progresoGuias.CambiarUsuario(contexto?.UsuarioId);
        ModuloAsistente = null;
        OnPropertyChanged(nameof(SugerenciasAsistente));
    }

    private void ActualizarMenuAsistente()
    {
        _gruposGuias = EstaAutenticado ? GuiasEscritorio.CrearGrupos(Pantallas, _contextoGuias) : [];
        var modulos = _gruposGuias.Select(grupo => grupo.Seccion).Distinct(StringComparer.Ordinal).ToArray();
        if (!ModulosAsistente.SequenceEqual(modulos, StringComparer.Ordinal))
        {
            ModulosAsistente = modulos;
        }

        if (ModuloAsistente is null || !ModulosAsistente.Contains(ModuloAsistente))
        {
            ModuloAsistente = ModulosAsistente.Count > 0 ? ModulosAsistente[0] : string.Empty;
        }

        NotificarMenuAsistente();
        OnPropertyChanged(nameof(ComandoGuiaPagina));
    }

    private void NotificarMenuAsistente()
    {
        OnPropertyChanged(nameof(GruposAsistente));
        OnPropertyChanged(nameof(PuedeAbrirCajaAsistente));
        OnPropertyChanged(nameof(TextoRecorridoAsistente));
        OnPropertyChanged(nameof(ProgresoGlobalAsistente));
    }
}
