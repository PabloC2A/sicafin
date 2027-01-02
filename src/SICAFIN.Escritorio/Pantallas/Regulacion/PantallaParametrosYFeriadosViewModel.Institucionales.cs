using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public partial class PantallaParametrosYFeriadosViewModel
{
    [RelayCommand]
    private Task LimpiarFiltroInstitucionalAsync(CancellationToken ct)
    {
        InstFiltroCodigo = string.Empty;
        return ConsultarParametrosInstitucionalesAsync(ct);
    }

    [RelayCommand]
    private Task ConsultarParametrosInstitucionalesAsync(CancellationToken ct) =>
        LeerAsync(
            token => ClienteSeguridad.ListarParametrosInstitucionalesAsync(
                new ListarParametrosInstitucionalesSolicitud
                {
                    Codigo = InstFiltroCodigo.Trim(),
                    Limite = 200,
                },
                deadline: Plazo(15),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                TablaParametrosInstitucionales.Cargar(r.Parametros.Select(p => new FilaTexto(
                    p.Codigo,
                    p.Valor.ToString(CultureInfo.InvariantCulture),
                    p.Unidad,
                    FechaVisible.Formatear(p.VigenteDesde),
                    string.IsNullOrEmpty(p.VigenteHasta) ? string.Empty : FechaVisible.Formatear(p.VigenteHasta),
                    p.ParametroInstitucionalId)));
                OnPropertyChanged(nameof(CantidadInstitucionales));
                AvisarExito($"Se consultaron {r.Parametros.Count} parámetros institucionales versionados.");
            },
            "No se pudieron consultar los parámetros institucionales.",
            ct);

    [RelayCommand]
    private Task RegistrarParametroInstitucionalAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(InstCodigoParametro) || string.IsNullOrWhiteSpace(InstUnidadParametro))
        {
            AvisarError("El código y la unidad del parámetro institucional son obligatorios.");
            return Task.CompletedTask;
        }

        if (!long.TryParse(InstValorParametroTexto.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var valor) || valor < 0)
        {
            AvisarError("El valor del parámetro institucional debe ser un entero mayor o igual a cero.");
            return Task.CompletedTask;
        }

        if (!DateOnly.TryParseExact(InstVigenteDesde.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            AvisarError("La fecha de inicio de vigencia debe tener formato yyyy-MM-dd.");
            return Task.CompletedTask;
        }

        if (!string.IsNullOrWhiteSpace(InstVigenteHasta)
            && !DateOnly.TryParseExact(InstVigenteHasta.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            AvisarError("La fecha de fin de vigencia debe tener formato yyyy-MM-dd.");
            return Task.CompletedTask;
        }

        return EscribirAsync(
            "institucion.registrar_parametro",
            (cmdId, token) => ClienteSeguridad.RegistrarParametroInstitucionalAsync(
                new RegistrarParametroInstitucionalSolicitud
                {
                    ComandoId = cmdId,
                    Codigo = InstCodigoParametro.Trim(),
                    Valor = valor,
                    Unidad = InstUnidadParametro.Trim(),
                    VigenteDesde = InstVigenteDesde.Trim(),
                    VigenteHasta = InstVigenteHasta.Trim(),
                    ReferenciaOrigen = InstReferenciaOrigen.Trim(),
                },
                deadline: Plazo(15),
                cancellationToken: token),
            static r => r.Exito ? null : r.Error,
            r =>
            {
                AvisarExito($"Parámetro institucional {r.Parametro?.Codigo ?? InstCodigoParametro} registrado con vigencia {InstVigenteDesde}.");
                CerrarFormularioFlotanteAlExito();
                _ = ConsultarParametrosInstitucionalesAsync(CancellationToken.None);
            },
            ct);
    }
    public ObservableCollection<OpcionNormaCatalogo> NormasDisponibles { get; } = [];
    public ObservableCollection<OpcionNormaCatalogo> NormasOpcionalesDisponibles { get; } = [];

}
