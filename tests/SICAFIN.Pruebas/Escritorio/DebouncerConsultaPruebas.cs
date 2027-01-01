using Microsoft.Extensions.Time.Testing;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Pruebas.Escritorio;

[Trait("Categoria", "Escritorio")]
public sealed class DebouncerConsultaPruebas
{
    [Fact]
    public void RechazaRelojYAccionNulosYEsperaNegativa()
    {
        var reloj = new FakeTimeProvider();
        using var debouncer = new DebouncerConsulta(reloj);
        Assert.Throws<ArgumentNullException>("reloj", static () => new DebouncerConsulta(default(TimeProvider)!));
        Assert.Throws<ArgumentOutOfRangeException>("espera", () => new DebouncerConsulta(reloj, TimeSpan.FromTicks(-1)));
        Assert.Throws<ArgumentNullException>("accion", () => debouncer.Programar(default(Func<Task>)!));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancelarOLiberarDescartaLaAccionPendiente(bool liberar)
    {
        var reloj = new FakeTimeProvider();
        using var debouncer = new DebouncerConsulta(reloj);
        var ejecuciones = 0;
        Task EjecutarAsync()
        {
            ejecuciones++;
            return Task.CompletedTask;
        }

        debouncer.Programar(EjecutarAsync);
        reloj.Advance(TimeSpan.FromMilliseconds(299));

        if (liberar)
        {
            debouncer.Dispose();
            debouncer.Dispose();
        }
        else
        {
            debouncer.Cancelar();
        }

        reloj.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(0, ejecuciones);

        debouncer.Programar(EjecutarAsync);
        reloj.Advance(TimeSpan.FromMilliseconds(300));
        Assert.Equal(liberar ? 0 : 1, ejecuciones);
    }

    [Fact]
    public async Task ProgramarMientrasSeRegistraLaEsperaSoloEjecutaLaConsultaVigente()
    {
        var ct = TestContext.Current.CancellationToken;
        using var liberacion = new ManualResetEventSlim();
        var reloj = new RelojConPrimerTemporizadorBloqueado(liberacion, ct);
        using var debouncer = new DebouncerConsulta(reloj);
        var anteriores = 0;
        var vigente = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Task anterior = Task.Run(() => debouncer.Programar(() =>
        {
            Interlocked.Increment(ref anteriores);
            return Task.CompletedTask;
        }), ct);

        try
        {
            await reloj.RegistroIniciado.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            debouncer.Programar(() =>
            {
                vigente.TrySetResult();
                return Task.CompletedTask;
            });
        }
        finally
        {
            liberacion.Set();
        }

        await anterior.WaitAsync(TimeSpan.FromSeconds(5), ct);
        reloj.Avanzar(TimeSpan.FromMilliseconds(300));
        await vigente.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Equal(0, Volatile.Read(ref anteriores));
    }

    private sealed class RelojConPrimerTemporizadorBloqueado(
        ManualResetEventSlim liberacion,
        CancellationToken cancellationToken) : TimeProvider
    {
        private readonly FakeTimeProvider _reloj = new();
        private int _registros;

        public TaskCompletionSource RegistroIniciado { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            if (Interlocked.Increment(ref _registros) == 1)
            {
                RegistroIniciado.TrySetResult();
                liberacion.Wait(cancellationToken);
            }

            return _reloj.CreateTimer(callback, state, dueTime, period);
        }

        public void Avanzar(TimeSpan lapso) => _reloj.Advance(lapso);
    }
}
