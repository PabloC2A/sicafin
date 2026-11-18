using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Common.Behaviors;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Application;

public sealed class AuditoriaDatosSensiblesTests
{
    private static async Task<AuditoriaComando> Auditar<TRequest, T>(TRequest request, T valor) where TRequest : notnull
    {
        var repo = Substitute.For<IAuditoriaRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 1, 1));
        AuditoriaComando? registrado = null;
        repo.AgregarAsync(Arg.Do<AuditoriaComando>(a => registrado = a), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var behavior = new AuditLoggingBehavior<TRequest, Resultado<T>>(
            NullLogger<AuditLoggingBehavior<TRequest, Resultado<T>>>.Instance, repo, uow, fecha, new UsuarioNoAutenticado());
        await behavior.Handle(request, _ => Task.FromResult(Resultado<T>.Exitoso(valor)), CancellationToken.None);
        return Assert.IsType<AuditoriaComando>(registrado);
    }

    [Fact]
    public async Task CredencialesYPropiedades_NoSeRegistranEnTrama()
    {
        const string secreto = "VALOR-FICTICIO-PRUEBA";
        var login = await Auditar(new AutenticarUsuario("operador", secreto), new SICAFIN.Application.Seguridad.Dtos.SesionDto(
            Guid.NewGuid(), "operador", "Operador", Guid.NewGuid(), "Rol", [], DateTime.UtcNow));
        var alta = await Auditar(new RegistrarUsuario("operador", "Operador", secreto, Guid.NewGuid(), "admin"), Guid.NewGuid());
        var cambio = await Auditar(new CambiarClave(Guid.NewGuid(), secreto, secreto), Guid.NewGuid());
        var propiedad = await Auditar(new DefinirPropiedadServicio(Guid.NewGuid(), "TOKEN", secreto, true, "admin"), Guid.NewGuid());
        var servicio = await Auditar(new CrearServicioExterno("Servicio", "Otro", "https://host.invalid", secreto, "admin"), Guid.NewGuid());
        var servicioAct = await Auditar(new ActualizarServicioExterno(Guid.NewGuid(), "https://secret-endpoint.invalid", secreto, true, "admin"), Guid.NewGuid());
        foreach (var registro in new[] { login, alta, cambio, propiedad, servicio, servicioAct })
        {
            Assert.NotNull(registro.Trama);
            Assert.DoesNotContain(secreto, registro.Trama);
        }
        Assert.DoesNotContain("secret-endpoint.invalid", servicioAct.Trama);
        Assert.Contains("operador", login.Trama);
        Assert.Contains("TOKEN", propiedad.Trama);
    }

    private sealed record ComandoNoSerializable(string UsuarioId) : IComando<Guid>
    {
        public string Valor => throw new InvalidOperationException(UsuarioId);
        public override string ToString() => "VALOR-FICTICIO-PRUEBA";
    }

    [Fact]
    public async Task AlFallarSerializacion_NoUsaToStringComoRespaldo()
    {
        var registro = await Auditar(new ComandoNoSerializable("admin"), Guid.NewGuid());
        Assert.Null(registro.Trama);
    }
}
