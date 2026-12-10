using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Gobierno;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Imposición de multas estatutarias a socios desde una sesión aprobada.</summary>
public sealed partial class PantallaMultasSociosViewModel(CanalServicio canal) : PantallaOperativaViewModel(canal), IPantalla
{
    private static readonly char[] SeparadoresSocios = [',', ';', '\r', '\n', ' '];

    /// <inheritdoc />
    public string Titulo => "Multas a socios";

    /// <inheritdoc />
    public string Modulo => "Gobierno";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = ["d4.multar_socio"];

    internal override string RolRequerido => "SECRETARIO";

    private ServicioGobierno.ServicioGobiernoClient Cliente => Canal.Cliente<ServicioGobierno.ServicioGobiernoClient>();

    public IReadOnlyList<OpcionContrato> Causales { get; } =
    [
        OpcionContrato.De(CausalMultaSocioContrato.CausalMultaInasistencia, "Inasistencia a sesión"),
        OpcionContrato.De(CausalMultaSocioContrato.CausalMultaOtraFaltaEstatuto, "Otra falta estatutaria"),
    ];

    public TablaTextoViewModel TablaCargos { get; } = new("CARGO", "SOCIO", "FECHA", "VALOR", "ESTADO");

    [ObservableProperty] public partial string SesionId { get; set; } = string.Empty;
    [ObservableProperty] public partial string ConceptoId { get; set; } = string.Empty;
    [ObservableProperty] public partial string SociosIdsTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionContrato? Causal { get; set; }
    [ObservableProperty] public partial string MontoBaseTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial string Observacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string ResumenMulta { get; private set; } = string.Empty;

    [RelayCommand]
    private void PrecargarDesdeSesion()
    {
        var operativo = Canal.Operativo;
        SesionId = operativo.UltimaSesionOrganoId ?? string.Empty;
        if (operativo.UltimoSocioId is { Length: > 0 } socio && string.IsNullOrWhiteSpace(SociosIdsTexto))
        {
            SociosIdsTexto = socio;
        }
    }

    [RelayCommand]
    private void SolicitarMulta()
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (Causal is not { } causal
            || !FormatosOperativos.TryParseUuid(SesionId, out var sesion)
            || !FormatosOperativos.TryParseUuid(ConceptoId, out var concepto))
        {
            AvisarError("Verifique el identificador de la sesión, el identificador del concepto de cargo y la causal de multa.");
            return;
        }

        var socios = ParsearSocios(SociosIdsTexto);
        if (socios is null || socios.Count == 0)
        {
            AvisarError("Ingrese al menos un identificador válido de socio (separados por coma o salto de línea).");
            return;
        }

        var solicitud = new MultarSocioSolicitud
        {
            SesionId = sesion.ToString("D"),
            ConceptoId = concepto.ToString("D"),
            Causal = causal.Como<CausalMultaSocioContrato>(),
            Observacion = Observacion.Trim(),
        };
        solicitud.SociosIds.AddRange(socios);

        if (!string.IsNullOrWhiteSpace(MontoBaseTexto))
        {
            if (!FormatosOperativos.TryParseCentavos(MontoBaseTexto, out var montoBase))
            {
                AvisarError("El monto base debe ser un importe positivo en dólares.");
                return;
            }

            solicitud.MontoBaseCentavos = montoBase;
        }

        Confirmar(
            "Aplicar multas a socios",
            $"Se generarán cargos pendientes para {socios.Count} socio(s) bajo la causal {causal.Etiqueta} con el concepto {solicitud.ConceptoId}.",
            "Imponer multas",
            ct => EscribirAsync(
                "D4.MultarSocio",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.MultarSocioAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito && r.Multa is not null ? null : ErrorPorDefecto(r.Error, "No se pudieron imponer las multas."),
                r =>
                {
                    var m = r.Multa;
                    TablaCargos.Cargar(m.Cargos.Select(c => new FilaTexto(
                        c.CargoSocioId,
                        c.SocioId,
                        FechaVisible.Formatear(c.Fecha),
                        FormatosOperativos.FormatearDolares(c.ValorCentavos),
                        EtiquetaEstado(c.Estado),
                        c.CargoSocioId)));
                    ResumenMulta = $"Concepto {m.CodigoConcepto} · Fecha {FechaVisible.Formatear(m.Fecha)} · Total {FormatosOperativos.FormatearDolares(m.TotalCargosCentavos)} ({m.Cargos.Count} cargo(s)).";
                    AvisarExito("Multas aplicadas y registradas como cargos pendientes.");
                },
                ct));
    }

    private static List<string>? ParsearSocios(string texto)
    {
        var partes = texto.Split(SeparadoresSocios, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var resultado = new List<string>(partes.Length);
        var vistos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var parte in partes)
        {
            if (!FormatosOperativos.TryParseUuid(parte, out var socio))
            {
                return null;
            }

            var normalizado = socio.ToString("D");
            if (vistos.Add(normalizado))
            {
                resultado.Add(normalizado);
            }
        }

        return resultado;
    }

    private static string EtiquetaEstado(EstadoCargoSocioContrato estado) => estado switch
    {
        EstadoCargoSocioContrato.EstadoCargoSocioPendiente => "Pendiente",
        EstadoCargoSocioContrato.EstadoCargoSocioPagado => "Pagado",
        EstadoCargoSocioContrato.EstadoCargoSocioCondonado => "Condonado",
        _ => "No especificado",
    };

    protected override void LimpiarFormulario()
    {
        SesionId = ConceptoId = SociosIdsTexto = MontoBaseTexto = Observacion = ResumenMulta = string.Empty;
        Causal = null;
        TablaCargos.Limpiar();
    }
}
