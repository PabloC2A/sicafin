using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Captura una versión de catálogo y verifica una homologación en la misma carga.</summary>
public sealed partial class PantallaCargarCatalogoViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public string Titulo => "Cargar catálogo externo";

    /// <inheritdoc />
    public string Modulo => "Seguridad y administración";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.MantenerCatalogosExternos];


    [ObservableProperty] public partial string? EnteCodigo { get; set; }
    [ObservableProperty] public partial string? EnteNombre { get; set; }
    [ObservableProperty] public partial string? Numero { get; set; }
    [ObservableProperty] public partial string? NombreCatalogo { get; set; }
    [ObservableProperty] public partial string? VersionFuente { get; set; }
    [ObservableProperty] public partial string? VigenteDesde { get; set; }
    [ObservableProperty] public partial string? ValoresTexto { get; set; }
    [ObservableProperty] public partial string? HomologacionesTexto { get; set; }
    [ObservableProperty] public partial string? ListaVerificacion { get; set; }
    [ObservableProperty] public partial string? ValorVerificacion { get; set; }
    [ObservableProperty] public partial string? FechaVerificacion { get; set; }
    [ObservableProperty] public partial bool Confirmada { get; set; }

    public TablaTextoViewModel TablaCargasRecientes { get; } = new("ENTE", "CATÁLOGO", "VERSIÓN", "CÓDIGO VERIFICADO", "");

    private readonly List<FilaTexto> _cargasRecientes = [];

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(EnteCodigo) or nameof(EnteNombre) or nameof(Numero) or nameof(NombreCatalogo)
            or nameof(VersionFuente) or nameof(VigenteDesde) or nameof(ValoresTexto) or nameof(HomologacionesTexto)
            or nameof(ListaVerificacion) or nameof(ValorVerificacion) or nameof(FechaVerificacion))
        {
            Confirmada = false;
        }

        base.OnPropertyChanged(e);
    }

    [RelayCommand]
    private Task CargarAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !Confirmada)
        {
            return Task.CompletedTask;
        }

        Confirmada = false;
        Mensaje = null;
        var solicitud = new CargarCatalogoExternoSolicitud
        {
            EnteCodigo = Texto(EnteCodigo),
            EnteNombre = Texto(EnteNombre),
            Numero = Texto(Numero),
            Nombre = Texto(NombreCatalogo),
            VersionFuente = Texto(VersionFuente),
            VigenteDesde = Texto(VigenteDesde),
            ListaVerificacion = Texto(ListaVerificacion),
            ValorVerificacion = Texto(ValorVerificacion),
            FechaVerificacion = Texto(FechaVerificacion),
        };
        if (solicitud.EnteCodigo.Length == 0 || solicitud.EnteNombre.Length == 0 || solicitud.Numero.Length == 0
            || solicitud.Nombre.Length == 0 || solicitud.VersionFuente.Length == 0 || !EsFecha(solicitud.VigenteDesde))
        {
            PublicarAviso(TipoNotificacion.Error, "Complete los datos del catálogo. La vigencia usa el formato DD/MM/AAAA.");
            return Task.CompletedTask;
        }

        if (LeerFilas(ValoresTexto, 3, "Valores") is not { } valores
            || LeerFilas(HomologacionesTexto, 4, "Homologaciones") is not { } mapas)
        {
            return Task.CompletedTask;
        }

        if (!EsFecha(solicitud.FechaVerificacion) || !mapas.Any(fila =>
                string.Equals(fila[0], solicitud.ListaVerificacion, StringComparison.OrdinalIgnoreCase)
                && string.Equals(fila[1], solicitud.ValorVerificacion, StringComparison.OrdinalIgnoreCase)))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique una lista y un código interno incluidos en la carga e indique la fecha del hecho (DD/MM/AAAA).");
            return Task.CompletedTask;
        }

        solicitud.Valores.AddRange(valores.Select(f => new ValorCatalogoEntradaContrato
        {
            Codigo = f[0],
            Descripcion = f[1],
            VigenteDesde = f[2],
            VigenteHasta = f.ElementAtOrDefault(3) ?? string.Empty,
        }));
        solicitud.Homologaciones.AddRange(mapas.Select(f => new HomologacionCodigoEntradaContrato
        {
            ListaInterna = f[0],
            ValorInterno = f[1],
            CodigoExterno = f[2],
            VigenteDesde = f[3],
            VigenteHasta = f.ElementAtOrDefault(4) ?? string.Empty,
        }));

        return EjecutarEscrituraAsync(
            "D13.CargarCatalogoExterno",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .CargarCatalogoExternoAsync(solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            respuesta => respuesta.Exito ? null : respuesta.Error ?? new Error { Mensaje = "No se pudo cargar el catálogo." },
            respuesta =>
            {
                _cargasRecientes.Insert(0, new FilaTexto(
                    solicitud.EnteCodigo,
                    $"{solicitud.Numero} · {solicitud.Nombre}",
                    solicitud.VersionFuente,
                    respuesta.CodigoVerificado,
                    string.Empty));
                TablaCargasRecientes.Cargar(_cargasRecientes);
                LimpiarFormulario();
                PublicarAviso(TipoNotificacion.Exito, $"Carga confirmada. Código externo verificado: {respuesta.CodigoVerificado}.");
            },
            ct);
    }

    protected override void AlCambiarUsuario()
    {
        _cargasRecientes.Clear();
        TablaCargasRecientes.Limpiar();
        base.AlCambiarUsuario();
    }

    protected override void LimpiarFormulario()
    {
        EnteCodigo = EnteNombre = Numero = NombreCatalogo = VersionFuente = VigenteDesde = string.Empty;
        ValoresTexto = HomologacionesTexto = ListaVerificacion = ValorVerificacion = FechaVerificacion = string.Empty;
        Confirmada = false;
    }

    private List<string[]>? LeerFilas(string? texto, int obligatorias, string seccion)
    {
        var filas = new List<string[]>();
        var lineas = (texto ?? string.Empty).Split('\n');
        for (var i = 0; i < lineas.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lineas[i]))
            {
                continue;
            }

            var c = lineas[i].Split('\t', StringSplitOptions.TrimEntries);
            if (c.Length < obligatorias || c.Length > obligatorias + 1
                || c.Take(obligatorias).Any(string.IsNullOrEmpty) || !EsFecha(c[obligatorias - 1])
                || (c.Length > obligatorias && c[obligatorias].Length > 0 && !EsFecha(c[obligatorias])))
            {
                PublicarAviso(TipoNotificacion.Error, $"{seccion}, fila {i + 1}: revise las columnas separadas por tabulaciones y las fechas AAAA-MM-DD.");
                return null;
            }

            filas.Add(c);
        }

        if (filas.Count == 0)
        {
            PublicarAviso(TipoNotificacion.Error, $"{seccion}: ingrese al menos una fila.");
            return null;
        }

        return filas;
    }

    private static bool EsFecha(string texto) =>
        DateOnly.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    private static string Texto(string? texto) => texto?.Trim() ?? string.Empty;
}
