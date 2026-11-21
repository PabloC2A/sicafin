using System.Globalization;
using Material.Icons;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Desktop.ViewModels.Inicio;

public sealed partial class InicioViewModel
{
    private void ConstruirAlertas()
    {
        var alertas = new List<AlertaOperativa>();
        var pendientes = _gruposSocios.Where(s => s.Estado == EstadoCliente.Pendiente).Sum(s => s.Cantidad);
        if (VerSocios && pendientes > 0 && PuedeNavegar(Rutas.PadronClientes))
        {
            alertas.Add(new AlertaOperativa(
                $"{pendientes.ToString("N0", CultureInfo.InvariantCulture)} solicitudes pendientes",
                "Socios por aprobar en la lista",
                MaterialIconKind.AccountClockOutline,
                "Ver lista",
                IrPadronCommand));
        }

        var tramoCritico = _filasMora
            .GroupBy(f => f.Rango)
            .OrderByDescending(g => g.Sum(f => f.TotalAdeudado))
            .FirstOrDefault();
        if (VerMora && tramoCritico is not null && PuedeNavegar(Rutas.CarteraCredito))
        {
            var total = tramoCritico.Sum(f => f.TotalAdeudado);
            alertas.Add(new AlertaOperativa(
                $"${total.ToString("N0", CultureInfo.InvariantCulture)} en tramo {tramoCritico.Key}",
                $"{tramoCritico.Count().ToString("N0", CultureInfo.InvariantCulture)} créditos concentran el atraso",
                MaterialIconKind.AlertOutline,
                "Ver atrasos",
                IrCarteraCommand));
        }

        if (VerTurno && _cargados.Contains(BloqueInicio.Turno) && TurnoActivo is null && PuedeNavegar(Rutas.TurnoCaja))
        {
            alertas.Add(new AlertaOperativa(
                "Turno de caja cerrado",
                "Abra un turno para operar en ventanilla",
                MaterialIconKind.CashRegister,
                "Abrir turno",
                IrVentanillaCommand));
        }

        Alertas = alertas.ToArray();
        TodoAlDia = alertas.Count == 0;
        OnPropertyChanged(nameof(ResumenAlertas));
    }

    private void AplicarPeriodo()
    {
        var tablero = TableroInicioCalculado.Calcular(_gruposSocios, _filasMora, _movimientosCaja,
            _hoy, TieneFlujo, PresetSeleccionado, Desde, Hasta);
        SociosActivos = tablero.SociosActivos;
        SociosActivosTendencia = tablero.SociosActivosTendencia;
        SociosActivosTendenciaKind = tablero.SociosActivosTendenciaKind;
        AltasPeriodo = tablero.AltasPeriodo;
        AltasTendencia = tablero.AltasTendencia;
        AltasTendenciaKind = tablero.AltasTendenciaKind;
        Pendientes = tablero.Pendientes;
        PendientesTendencia = tablero.PendientesTendencia;
        PendientesTendenciaKind = tablero.PendientesTendenciaKind;
        CarteraRiesgo = tablero.CarteraRiesgo;
        CarteraRiesgoSub = tablero.CarteraRiesgoSub;
        CreditosMora = tablero.CreditosMora;
        CreditosMoraSub = tablero.CreditosMoraSub;
        DiasMoraProm = tablero.DiasMoraProm;
        DiasMoraPromSub = tablero.DiasMoraPromSub;
        SociosEnMora = tablero.SociosEnMora;
        SociosEnMoraSub = tablero.SociosEnMoraSub;
        PuntosAltas = tablero.PuntosAltas;
        MaxAltas = tablero.MaxAltas;
        PuntosFlujo = tablero.PuntosFlujo;
        FlujoComparativo = tablero.FlujoComparativo;
        AgrupacionFlujo = tablero.AgrupacionFlujo;
        MostrarFlujo = TieneFlujo && tablero.HayCoberturaFlujo;
        NotaCoberturaFlujo = tablero.NotaCoberturaFlujo;
        OnPropertyChanged(nameof(SociosMoraCantidad));
        OnPropertyChanged(nameof(ProporcionSociosEnMora));
        OnPropertyChanged(nameof(VerRankingCargado));
        OnPropertyChanged(nameof(ResumenMora));
        OnPropertyChanged(nameof(ResumenAltas));
        if (TieneFlujo)
        {
            MaxFlujo = tablero.MaxFlujo;
            MinFlujo = tablero.MinFlujo;
            FlujoIngresos = tablero.FlujoIngresos;
            FlujoEgresos = tablero.FlujoEgresos;
            FlujoNeto = tablero.FlujoNeto;
        }
        ConstruirAlertas();
    }
}
