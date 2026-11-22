using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Inicio;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Common;

namespace SICAFIN.Desktop.ViewModels.Inicio;

public sealed partial class InicioViewModel
{
    private Task CargarAsync(CancellationToken ct) => CargarBloquesAsync(BloquesVisibles, ct);

    [RelayCommand]
    private Task ReintentarBloqueAsync(BloqueInicio bloque, CancellationToken ct)
    {
        if (IsBusy || !Visible(bloque)) return Task.CompletedTask;
        return CargarBloquesAsync(bloque == BloqueInicio.Turno && Visible(BloqueInicio.Proyeccion)
            ? [bloque, BloqueInicio.Proyeccion] : [bloque], ct);
    }

    private async Task CargarBloquesAsync(IReadOnlyList<BloqueInicio> bloques, CancellationToken ct)
    {
        if (bloques.Count == 0 || TokenVida.IsCancellationRequested) return;
        if (VerPeriodo && (DesdeInvalida || HastaInvalida))
        {
            ErrorConsulta = "Corrija las fechas antes de actualizar.";
            return;
        }

        var pendientes = bloques.ToList();
        if (CargandoProyeccion && !pendientes.Contains(BloqueInicio.Proyeccion)) pendientes.Add(BloqueInicio.Proyeccion);
        if (CargandoFlujo && !pendientes.Contains(BloqueInicio.Flujo)) pendientes.Add(BloqueInicio.Flujo);
        if (CargandoVencimientos && !pendientes.Contains(BloqueInicio.Vencimientos)) pendientes.Add(BloqueInicio.Vencimientos);
        var hoy = _fecha.Hoy;
        if (_hoy != hoy)
        {
            _hoy = hoy;
            FechaActual = FormatoFecha.Larga(hoy);
            // Un nuevo día cambia la ventana del historial. Evita publicar el período nuevo con los datos de ayer.
            if (Visible(BloqueInicio.Flujo))
            {
                LimpiarBloque(BloqueInicio.Flujo);
                if (!pendientes.Contains(BloqueInicio.Flujo)) pendientes.Add(BloqueInicio.Flujo);
            }
            if (Visible(BloqueInicio.Vencimientos))
            {
                LimpiarBloque(BloqueInicio.Vencimientos);
                if (!pendientes.Contains(BloqueInicio.Vencimientos)) pendientes.Add(BloqueInicio.Vencimientos);
            }
        }
        bloques = pendientes;
        var revision = ++_revisionConsulta;
        _consultaEnCurso?.Cancel();
        var version = _sesion.Version;
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        _consultaEnCurso = ligada;
        bool Vigente() => !ligada.IsCancellationRequested && revision == _revisionConsulta && version == _sesion.Version;

        CargandoProyeccion = bloques.Contains(BloqueInicio.Proyeccion) && Visible(BloqueInicio.Proyeccion);
        CargandoFlujo = bloques.Contains(BloqueInicio.Flujo) && Visible(BloqueInicio.Flujo);
        CargandoVencimientos = bloques.Contains(BloqueInicio.Vencimientos) && Visible(BloqueInicio.Vencimientos);
        ActualizarErrores();
        try
        {
            await EjecutarOperacionAsync(async () =>
            {
                foreach (var bloque in bloques.Where(b => b is not (BloqueInicio.Flujo or BloqueInicio.Proyeccion or BloqueInicio.Vencimientos)))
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

            // Las consultas costosas se ejecutan en secuencia, después de publicar
            // los indicadores actuales y liberar el estado ocupado de la pantalla.
            if (Vigente() && CargandoProyeccion && Visible(BloqueInicio.Proyeccion))
            {
                await CargarBloqueAsync(BloqueInicio.Proyeccion, Vigente, ligada.Token);
                if (Vigente()) CargandoProyeccion = false;
            }
            if (Vigente() && CargandoVencimientos && Visible(BloqueInicio.Vencimientos))
            {
                await CargarBloqueAsync(BloqueInicio.Vencimientos, Vigente, ligada.Token);
                if (Vigente()) CargandoVencimientos = false;
            }
            if (Vigente() && CargandoFlujo && Visible(BloqueInicio.Flujo))
            {
                await CargarBloqueAsync(BloqueInicio.Flujo, Vigente, ligada.Token);
                if (Vigente()) ActualizarIndicadores();
            }
        }
        finally
        {
            if (revision == _revisionConsulta && version == _sesion.Version)
            {
                CargandoProyeccion = false;
                CargandoFlujo = false;
                CargandoVencimientos = false;
            }
            if (ReferenceEquals(_consultaEnCurso, ligada)) _consultaEnCurso = null;
        }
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

            var fechaProyeccion = _fecha.Hoy;
            return Consultar(new ObtenerHistorialProyeccionInicio(turno.Id),
                historial => Complementarios.PublicarProyeccion(
                    ProyeccionCajaCalculada.Calcular(turno, historial, fechaProyeccion), turno.SaldoSistema));
        }

        try
        {
            IReadOnlyList<DomainError> errores = bloque switch
            {
                BloqueInicio.Turno => await Consultar(new ObtenerTurnoDelOperador(), t => TurnoActivo = t),
                BloqueInicio.Proyeccion => await ConsultarProyeccionAsync(),
                BloqueInicio.Socios => await Consultar(new ObtenerAltasSociosInicio(), socios => _gruposSocios = socios),
                BloqueInicio.Mora => await Consultar(new ListarCarteraVencida(), f => _filasMora = f),
                BloqueInicio.Vencimientos => await Consultar(new ObtenerVencimientosCreditoInicio(), PublicarVencimientos),
                BloqueInicio.SupervisionCaja => await Consultar(new ObtenerSupervisionCajaInicio(), PublicarSupervisionCaja),
                BloqueInicio.Resumen => await Consultar(new ObtenerResumenInicio(), Complementarios.Publicar),
                BloqueInicio.Flujo => await Consultar(new ObtenerFlujoCajaInicio(_hoy.AddDays(-364), _hoy), dias =>
                {
                    _flujoPorDia = dias.ToDictionary(d => d.Fecha, d => (d.Ingresos, d.Egresos));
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

    private void RegistrarFallo(BloqueInicio bloque, bool denegado)
    {
        _cargados.Remove(bloque);
        // Una falla transitoria no reemplaza un padrón completo por datos parciales.
        if (denegado || bloque is not (BloqueInicio.Socios or BloqueInicio.Flujo)) LimpiarBloque(bloque);
        else if (bloque == BloqueInicio.Flujo)
        {
            _flujoPorDia = [];
            TieneFlujo = false;
        }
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
            BloqueInicio.Vencimientos => "los próximos vencimientos de crédito",
            BloqueInicio.SupervisionCaja => "la supervisión de caja",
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
            TableroInicioCalculado.CalcularComposicion(_gruposSocios, _filasMora);
        AplicarPeriodo();
    }
}
