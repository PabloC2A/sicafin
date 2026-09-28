using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Common.Behaviors;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Application;

/// <summary>
/// La auditoría toma el "quién" de la sesión y nunca persiste las mutaciones
/// a medias de un comando fallido.
/// </summary>
public sealed class AuditoriaIdentidadTests
{
    public sealed record ComandoAuditado(string UsuarioId) : IComando<Guid>;

    private sealed class Sesion(string codigo) : IUsuarioActual
    {
        public bool Autenticado => true;
        public string Codigo => codigo;
        public bool Tiene(string permiso) => true;
    }

    private static (AuditLoggingBehavior<ComandoAuditado, Resultado<Guid>> Behavior,
        IAuditoriaRepositorio Auditoria, IUnitOfWork Uow) Crear(IUsuarioActual usuario)
    {
        var auditoria = Substitute.For<IAuditoriaRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 9, 23));
        var behavior = new AuditLoggingBehavior<ComandoAuditado, Resultado<Guid>>(
            NullLogger<AuditLoggingBehavior<ComandoAuditado, Resultado<Guid>>>.Instance,
            auditoria, uow, fecha, usuario);
        return (behavior, auditoria, uow);
    }

    [Fact]
    public async Task ConSesion_AuditaAlUsuarioDeLaSesion_NoAlDelComando()
    {
        var (behavior, auditoria, _) = Crear(new Sesion("cajero1"));

        await behavior.Handle(new ComandoAuditado("admin"),
            _ => Task.FromResult(Resultado<Guid>.Exitoso(Guid.CreateVersion7())), CancellationToken.None);

        await auditoria.Received(1).AgregarAsync(
            Arg.Is<AuditoriaComando>(a => a.UsuarioId == "cajero1"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ComandoFallido_DescartaCambiosAntesDeGuardarLaAuditoria()
    {
        var (behavior, _, uow) = Crear(new Sesion("cajero1"));

        await behavior.Handle(new ComandoAuditado("cajero1"),
            _ => Task.FromResult(Resultado<Guid>.Fallido(DomainError.BusinessRule("falla"))),
            CancellationToken.None);

        Received.InOrder(() =>
        {
            uow.DescartarCambios();
            uow.GuardarCambiosAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task ComandoConExcepcion_DescartaCambiosYRelanza()
    {
        var (behavior, _, uow) = Crear(new Sesion("cajero1"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => behavior.Handle(
            new ComandoAuditado("cajero1"),
            _ => throw new InvalidOperationException("boom"),
            CancellationToken.None));

        uow.Received(1).DescartarCambios();
    }

    [Fact]
    public async Task ComandoExitoso_NoDescartaCambios()
    {
        var (behavior, _, uow) = Crear(new Sesion("cajero1"));

        await behavior.Handle(new ComandoAuditado("cajero1"),
            _ => Task.FromResult(Resultado<Guid>.Exitoso(Guid.CreateVersion7())), CancellationToken.None);

        uow.DidNotReceive().DescartarCambios();
    }
}
