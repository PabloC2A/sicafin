using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Linq.Expressions;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio;

/// <summary>
/// Localizador central de vistas por convención (<c>*ViewModel</c> → <c>*</c>) y mapa explícito
/// para formularios flotantes, evitando registrar decenas de <c>DataTemplate</c> manuales.
///</summary>
public sealed class LocalizadorVistas : IDataTemplate
{
    private static readonly ConcurrentDictionary<Type, Func<Control>?> FabricasPorConvencion = new();

    private static readonly FrozenDictionary<Type, Func<Control>> FabricasExplicitas =
        new Dictionary<Type, Func<Control>>
        {
            [typeof(FormularioDerechoTitular)] = static () => new DialogoRegistrarDerechoTitular(),
            [typeof(FormularioComprometerPlan)] = static () => new DialogoComprometerPlanAuditoria(),
            [typeof(FormularioSeguimientoPlan)] = static () => new DialogoRegistrarSeguimientoPlan(),
            [typeof(FormularioGenerarResu)] = static () => new DialogoGenerarResu(),
            [typeof(FormularioRegistrarIncidente)] = static () => new PanelRegistrarIncidente(),
            [typeof(FormularioDivisionTerritorial)] = static () => new PanelDivisionTerritorial(),
            [typeof(FormularioPosesionarDignatario)] = static () => new PanelPosesionarDignatario(),
            [typeof(FormularioOficinaInstitucional)] = static () => new PanelOficinaInstitucional(),
            [typeof(FormularioRegistrarNorma)] = static () => new PanelRegistrarNorma(),
            [typeof(FormularioDefinirProductoCredito)] = static () => new PanelDefinirProductoCredito(),
            [typeof(FormularioFijarPoliticaRiesgo)] = static () => new PanelFijarPoliticaRiesgo(),
            [typeof(FormularioVersionarManualCredito)] = static () => new PanelVersionarManualCredito(),
            [typeof(FormularioRegistrarInversion)] = static () => new PanelRegistrarInversion(),
            [typeof(FormularioGenerarRos)] = static () => new PanelGenerarRos(),
            [typeof(FormularioRegistrarGarantiaReal)] = static () => new PanelRegistrarGarantiaReal(),
            [typeof(FormularioRegistrarGestionCobranza)] = static () => new PanelRegistrarGestionCobranza(),
            [typeof(FormularioAbrirCuentaAhorro)] = static () => new DialogoAbrirCuentaAhorro(),
            [typeof(FormularioAplicarBloqueoCuenta)] = static () => new PanelAplicarBloqueoCuenta(),
            [typeof(FormularioRegistrarSuplencia)] = static () => new DialogoRegistrarSuplencia(),
            [typeof(FormularioAutorizacionExterna)] = static () => new DialogoAutorizacionExterna(),
            [typeof(FormularioCapacidadInstitucional)] = static () => new DialogoCapacidadInstitucional(),
            [typeof(FormularioListaControl)] = static () => new DialogoListaControl(),
            [typeof(FormularioFactorRiesgo)] = static () => new DialogoFactorRiesgo(),
            [typeof(FormularioSenalAlerta)] = static () => new DialogoSenalAlerta(),
            [typeof(FormularioDocumentoFinanciero)] = static () => new DialogoDocumentoFinanciero(),
            [typeof(FormularioCaja)] = static () => new PanelCaja(),
            [typeof(FormularioResolverDobleFirma)] = static () => new DialogoResolverDobleFirma(),
            [typeof(FormularioNotaDebitoCredito)] = static () => new DialogoNotaDebitoCredito(),
            [typeof(FormularioEntidadSfn)] = static () => new DialogoEntidadSfn(),
            [typeof(FormularioCuentaInstitucional)] = static () => new DialogoCuentaInstitucional(),
            [typeof(FormularioEmitirEstadoFinanciero)] = static () => new DialogoEmitirEstadoFinanciero(),
            [typeof(FormularioVersionFirmadaDocumento)] = static () => new DialogoVersionFirmadaDocumento(),
            [typeof(FormularioParametroInstitucional)] = static () => new DialogoParametroInstitucional(),
            [typeof(FormularioVersionarParametro)] = static () => new DialogoVersionarParametro(),
            [typeof(FormularioFeriado)] = static () => new DialogoFeriado(),
            [typeof(FormularioSelloBitacora)] = static () => new DialogoSelloBitacora(),
        }.ToFrozenDictionary();

    /// <inheritdoc />
    public Control? Build(object? param)
    {
        if (param is null)
        {
            return null;
        }

        var tipoModelo = param.GetType();
        if (FabricasExplicitas.TryGetValue(tipoModelo, out var fabricaExplicita))
        {
            return fabricaExplicita();
        }

        var fabrica = ResolverFabricaPorConvencion(tipoModelo);
        return fabrica?.Invoke();
    }

    /// <inheritdoc />
    public bool Match(object? data)
    {
        if (data is null)
        {
            return false;
        }

        var tipoModelo = data.GetType();
        return FabricasExplicitas.ContainsKey(tipoModelo)
            || ResolverFabricaPorConvencion(tipoModelo) is not null;
    }

    private static Func<Control>? ResolverFabricaPorConvencion(Type tipoModelo) =>
        FabricasPorConvencion.GetOrAdd(tipoModelo, static tipo =>
        {
            var nombre = tipo.FullName;
            if (string.IsNullOrWhiteSpace(nombre) || !nombre.EndsWith("ViewModel", StringComparison.Ordinal))
            {
                return null;
            }

            var nombreVista = nombre[..^"ViewModel".Length];
            var tipoVista = tipo.Assembly.GetType(nombreVista, throwOnError: false);
            if (tipoVista is null || !typeof(Control).IsAssignableFrom(tipoVista) || tipoVista.IsAbstract)
            {
                return null;
            }

            var ctor = tipoVista.GetConstructor(Type.EmptyTypes);
            if (ctor is null)
            {
                return null;
            }

            var nuevo = Expression.New(ctor);
            return Expression.Lambda<Func<Control>>(Expression.Convert(nuevo, typeof(Control))).Compile();
        });
}
