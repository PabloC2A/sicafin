using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Inicio;
using SICAFIN.Domain.Common;

namespace SICAFIN.Desktop.ViewModels.Inicio;

public sealed partial class InicioViewModel
{
    private Task CargarAsync(CancellationToken ct) => CargarBloquesAsync(BloquesVisibles, ct);

    [RelayCommand]
    private Task ReintentarBloqueAsync(BloqueInicio bloque, CancellationToken ct)
    {
        if (IsBusy || !Visible(bloque)) return Task.CompletedTask;
        return CargarBloquesAsync(bloque == BloqueInicio.Turno && VerProyeccion
            ? [bloque, BloqueInicio.Proyeccion] : [bloque], ct);
    }

    private async Task CargarBloquesAsync(IReadOnlyList<BloqueInicio> bloques, CancellationToken ct)
    {
        if (bloques.Count == 0 || TokenVida.IsCancellationRequested) return;
        var revision = ++_revisionConsulta;
        var version = _sesion.Version;
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        bool Vigente() => !ligada.IsCancellationRequested && revision == _revisionConsulta && version == _sesion.Version;

        if (VerPeriodo && (DesdeInvalida || HastaInvalida))
        {
            ErrorConsulta = "Corrija las fechas antes de actualizar.";
            return;
        }

        ActualizarErrores();
        await EjecutarOperacionAsync(async () =>
        {
            foreach (var bloque in bloques)
            {
                if (!Vigente()) return;
                if (!Visible(bloque)) continue;
                await CargarBloqueAsync(bloque, Vigente, ligada.Token);
            }
            if (Vigente()) ActualizarIndicadores();
        }, ex =>
        {
            if (Vigente()) _navigationStore.MostrarErrorInesperado(ex);
        }, sigueVigente: Vigente);
    }

    private async Task CargarBloqueAsync(BloqueInicio bloque, Func<bool> vigente, CancellationToken ct)
    {
        async Task<IReadOnlyList<DomainError>> Consultar<T>(IRequest<Resultado<T>> solicitud, Action<T> publicar)
        {
            var respuesta = await EnviarAsync(solicitud, ct);
            if (!vigente()) throw new OperationCanceledException();
            if (respuesta.EsExitoso) publicar(respuesta.Valor);
            return respuesta.Errores;
        }

        Task<IReadOnlyList<DomainError>> ConsultarProyeccionAsync()
        {
            if (TurnoActivo is not { EstaAbierto: true } turno)
            {
                Complementarios.ProyeccionNoDisponible(_cargados.Contains(BloqueInicio.Turno)
                    ? "Abra un turno y actualice Inicio para calcular la estimación."
                    : "El saldo del turno no está disponible.");
                return Task.FromResult<IReadOnlyList<DomainError>>([]);
            }

            return Consultar(new ObtenerHistorialProyeccionInicio(turno.Id),
                historial => Complementarios.PublicarProyeccion(
                    ProyeccionCajaCalculada.Calcular(turno, historial, _hoy), turno.SaldoSistema));
        }

        try
        {
            IReadOnlyList<DomainError> errores = bloque switch
            {
                BloqueInicio.Turno => await Consultar(new ObtenerTurnoDelOperador(), t => TurnoActivo = t),
                BloqueInicio.Proyeccion => await ConsultarProyeccionAsync(),
                BloqueInicio.Socios => await CargarSociosAsync(vigente, ct),
                BloqueInicio.Mora => await Consultar(new ListarCarteraVencida(), f => _filasMora = f),
                BloqueInicio.Resumen => await Consultar(new ObtenerResumenInicio(), Complementarios.Publicar),
                BloqueInicio.Flujo => await Consultar(new ListarMovimientosCaja(_hoy.AddDays(-364), _hoy), m =>
                {
                    _movimientosCaja = m;
                    TieneFlujo = true;
                }),
                BloqueInicio.Ranking => await Consultar(new ListarMayoresAhorrosInicio(), Complementarios.PublicarMayoresAhorros),
                _ => throw new ArgumentOutOfRangeException(nameof(bloque))
            };
            if (!vigente()) return;
            if (errores.Count == 0)
            {
                _cargados.Add(bloque);
                _errores.Remove(bloque);
            }
            else
            {
                RegistrarFallo(bloque, errores.Any(e => e.Codigo == "FORBIDDEN"));
            }
        }
        catch (OperationCanceledException) when (!vigente()) { return; }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning($"[InicioViewModel] Error al cargar bloque {bloque}: {ex}");
            if (!vigente()) return;
            RegistrarFallo(bloque, denegado: false);
        }
        ActualizarErrores();
    }

    private async Task<IReadOnlyList<DomainError>> CargarSociosAsync(Func<bool> vigente, CancellationToken ct)
    {
        var acumulados = new List<ClienteDto>();
        var pagina = 1;
        int totalPaginas;
        do
        {
            var respuesta = await EnviarAsync(new ListarClientes(Pagina: pagina, TamanoPagina: 100), ct);
            if (!vigente()) throw new OperationCanceledException();
            if (!respuesta.EsExitoso) return respuesta.Errores;
            acumulados.AddRange(respuesta.Valor.Items);
            totalPaginas = respuesta.Valor.TotalPaginas;
            pagina++;
        } while (pagina <= totalPaginas);
        _todosSocios = acumulados;
        return [];
    }

    private void RegistrarFallo(BloqueInicio bloque, bool denegado)
    {
        _cargados.Remove(bloque);
        // Una falla transitoria no reemplaza un padrón completo por datos parciales.
        if (denegado || bloque is not (BloqueInicio.Socios or BloqueInicio.Flujo)) LimpiarBloque(bloque);
        if (bloque == BloqueInicio.Flujo) TieneFlujo = false;
        if (bloque == BloqueInicio.Turno) LimpiarBloque(BloqueInicio.Proyeccion);
        if (denegado)
        {
            _denegados.Add(bloque);
            _errores.Remove(bloque);
            if (bloque == BloqueInicio.Turno) _errores.Remove(BloqueInicio.Proyeccion);
            ActualizarBloques();
            return;
        }

        var seccion = bloque switch
        {
            BloqueInicio.Turno => "el turno de caja",
            BloqueInicio.Proyeccion => "la proyección de caja",
            BloqueInicio.Socios => "el padrón de socios",
            BloqueInicio.Mora => "la cartera vencida",
            BloqueInicio.Resumen => "el resumen institucional",
            BloqueInicio.Flujo => "el flujo de caja",
            BloqueInicio.Ranking => "el ranking de ahorros",
            _ => throw new ArgumentOutOfRangeException(nameof(bloque))
        };
        _errores[bloque] = $"No se pudo actualizar {seccion}.";
    }

    private void ActualizarIndicadores()
    {
        CreditosEnMora = _filasMora.Count;
        (SegmentosSocios, TotalSociosTablero, BarrasMora, MaxMora, TotalMoraTablero) =
            TableroInicioCalculado.CalcularComposicion(_todosSocios, _filasMora);
        AplicarPeriodo();
    }
}
