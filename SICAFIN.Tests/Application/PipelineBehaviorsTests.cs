using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Common.Behaviors;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Application;

public sealed class PipelineBehaviorsTests
{
    // DTO y Comando de prueba
    public sealed record ComandoPrueba(string Codigo, string UsuarioId) : IComando<Guid>;

    public sealed class ValidadorComandoPrueba : AbstractValidator<ComandoPrueba>
    {
        public ValidadorComandoPrueba()
        {
            RuleFor(x => x.Codigo).NotEmpty().WithMessage("El código es obligatorio.");
            RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario es obligatorio.");
        }
    }

    public sealed record ConsultaPrueba(string Filtro) : IConsulta<string>;

    [Fact]
    public async Task ValidationBehavior_ComandoValido_InvocaHandlerExitosamente()
    {
        var validador = new ValidadorComandoPrueba();
        var behavior = new ValidationBehavior<ComandoPrueba, Resultado<Guid>>([validador]);

        var comando = new ComandoPrueba("COD-001", "cajero1");
        var esperadoId = Guid.CreateVersion7();

        var resultado = await behavior.Handle(
            comando,
            _ => Task.FromResult(Resultado<Guid>.Exitoso(esperadoId)),
            CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(esperadoId, resultado.Valor);
    }

    [Fact]
    public async Task ValidationBehavior_ComandoInvalido_RetornaResultadoFallidoSinInvocarHandler()
    {
        var validador = new ValidadorComandoPrueba();
        var behavior = new ValidationBehavior<ComandoPrueba, Resultado<Guid>>([validador]);

        var comandoInvalido = new ComandoPrueba("", "cajero1");
        var handlerFueInvocado = false;

        var resultado = await behavior.Handle(
            comandoInvalido,
            _ =>
            {
                handlerFueInvocado = true;
                return Task.FromResult(Resultado<Guid>.Exitoso(Guid.NewGuid()));
            },
            CancellationToken.None);

        Assert.False(handlerFueInvocado);
        Assert.False(resultado.EsExitoso);
        Assert.Single(resultado.Errores);
        Assert.Contains("El código es obligatorio", resultado.Errores[0].Mensaje);
    }

    [Fact]
    public async Task ValidationBehavior_MultiplesErrores_AcumulaTodosLosErroresEnResultado()
    {
        var validador = new ValidadorComandoPrueba();
        var behavior = new ValidationBehavior<ComandoPrueba, Resultado<Guid>>([validador]);

        var comandoVacio = new ComandoPrueba("", "");

        var resultado = await behavior.Handle(
            comandoVacio,
            _ => Task.FromResult(Resultado<Guid>.Exitoso(Guid.NewGuid())),
            CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal(2, resultado.Errores.Count);
    }

    [Fact]
    public async Task AuditLoggingBehavior_ComandoExitoso_RegistraAuditoriaComoExitosa()
    {
        var logger = Substitute.For<ILogger<AuditLoggingBehavior<ComandoPrueba, Resultado<Guid>>>>();
        var auditoria = Substitute.For<IAuditoriaRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        var fechaOperativa = Substitute.For<IFechaOperativa>();
        fechaOperativa.Hoy.Returns(new DateOnly(2026, 1, 15));

        var behavior = new AuditLoggingBehavior<ComandoPrueba, Resultado<Guid>>(logger, auditoria, uow, fechaOperativa, new UsuarioNoAutenticado());

        var comando = new ComandoPrueba("COD-001", "operador1");
        var esperadoId = Guid.CreateVersion7();

        var resultado = await behavior.Handle(
            comando,
            _ => Task.FromResult(Resultado<Guid>.Exitoso(esperadoId)),
            CancellationToken.None);

        Assert.True(resultado.EsExitoso);

        await auditoria.Received(1).AgregarAsync(
            Arg.Is<AuditoriaComando>(a =>
                a.UsuarioId == "operador1" &&
                a.Accion == nameof(ComandoPrueba) &&
                a.FechaOperativa == new DateOnly(2026, 1, 15) &&
                a.Exitoso == true &&
                a.Error == null),
            Arg.Any<CancellationToken>());

        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AuditLoggingBehavior_ComandoFallido_RegistraAuditoriaConMensajeDeError()
    {
        var logger = Substitute.For<ILogger<AuditLoggingBehavior<ComandoPrueba, Resultado<Guid>>>>();
        var auditoria = Substitute.For<IAuditoriaRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        var fechaOperativa = Substitute.For<IFechaOperativa>();
        fechaOperativa.Hoy.Returns(new DateOnly(2026, 1, 15));

        var behavior = new AuditLoggingBehavior<ComandoPrueba, Resultado<Guid>>(logger, auditoria, uow, fechaOperativa, new UsuarioNoAutenticado());

        var comando = new ComandoPrueba("COD-001", "operador2");

        var resultado = await behavior.Handle(
            comando,
            _ => Task.FromResult(Resultado<Guid>.Fallido(DomainError.BusinessRule("Saldo insuficiente"))),
            CancellationToken.None);

        Assert.False(resultado.EsExitoso);

        await auditoria.Received(1).AgregarAsync(
            Arg.Is<AuditoriaComando>(a =>
                a.UsuarioId == "operador2" &&
                a.Accion == nameof(ComandoPrueba) &&
                a.Exitoso == false &&
                a.Error == "Saldo insuficiente"),
            Arg.Any<CancellationToken>());

        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AuditLoggingBehavior_Consulta_NoRegistraEnAuditoriaComando()
    {
        var logger = Substitute.For<ILogger<AuditLoggingBehavior<ConsultaPrueba, Resultado<string>>>>();
        var auditoria = Substitute.For<IAuditoriaRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        var fechaOperativa = Substitute.For<IFechaOperativa>();

        var behavior = new AuditLoggingBehavior<ConsultaPrueba, Resultado<string>>(logger, auditoria, uow, fechaOperativa, new UsuarioNoAutenticado());

        var consulta = new ConsultaPrueba("buscar");

        var resultado = await behavior.Handle(
            consulta,
            _ => Task.FromResult(Resultado<string>.Exitoso("datos")),
            CancellationToken.None);

        Assert.True(resultado.EsExitoso);

        await auditoria.DidNotReceive().AgregarAsync(
            Arg.Any<AuditoriaComando>(),
            Arg.Any<CancellationToken>());

        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AuditLoggingBehavior_ExcepcionNoControlada_RegistraFalloYRelanzaExcepcion()
    {
        var logger = Substitute.For<ILogger<AuditLoggingBehavior<ComandoPrueba, Resultado<Guid>>>>();
        var auditoria = Substitute.For<IAuditoriaRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        var fechaOperativa = Substitute.For<IFechaOperativa>();
        fechaOperativa.Hoy.Returns(new DateOnly(2026, 1, 15));

        var behavior = new AuditLoggingBehavior<ComandoPrueba, Resultado<Guid>>(logger, auditoria, uow, fechaOperativa, new UsuarioNoAutenticado());

        var comando = new ComandoPrueba("COD-001", "operador3");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            behavior.Handle(
                comando,
                _ => throw new InvalidOperationException("Falla de infraestructura"),
                CancellationToken.None));

        await auditoria.Received(1).AgregarAsync(
            Arg.Is<AuditoriaComando>(a =>
                a.UsuarioId == "operador3" &&
                a.Exitoso == false &&
                a.Error == "Falla de infraestructura"),
            Arg.Any<CancellationToken>());

        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    public sealed record ComandoSinValor(string Codigo) : IComando;

    public sealed class ValidadorComandoSinValor : AbstractValidator<ComandoSinValor>
    {
        public ValidadorComandoSinValor()
        {
            RuleFor(x => x.Codigo).NotEmpty().WithMessage("El código es requerido.");
        }
    }

    [Fact]
    public async Task ValidationBehavior_ComandoUnitInvalido_RetornaResultadoUnitFallido()
    {
        var validador = new ValidadorComandoSinValor();
        var behavior = new ValidationBehavior<ComandoSinValor, Resultado<Unit>>([validador]);

        var comandoInvalido = new ComandoSinValor("");

        var resultado = await behavior.Handle(
            comandoInvalido,
            _ => Task.FromResult(Resultado<Unit>.Exitoso(Unit.Value)),
            CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Single(resultado.Errores);
        Assert.Contains("El código es requerido", resultado.Errores[0].Mensaje);
    }

    public sealed record ComandoConEjecutadoPor(Guid EntidadId, string EjecutadoPor) : IComando<Guid>;

    [Fact]
    public async Task AuditLoggingBehavior_ComandoConEjecutadoPor_ExtraeUsuarioCorrectamente()
    {
        var logger = Substitute.For<ILogger<AuditLoggingBehavior<ComandoConEjecutadoPor, Resultado<Guid>>>>();
        var auditoria = Substitute.For<IAuditoriaRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        var fechaOperativa = Substitute.For<IFechaOperativa>();
        fechaOperativa.Hoy.Returns(new DateOnly(2026, 3, 20));

        var behavior = new AuditLoggingBehavior<ComandoConEjecutadoPor, Resultado<Guid>>(logger, auditoria, uow, fechaOperativa, new UsuarioNoAutenticado());

        var comando = new ComandoConEjecutadoPor(Guid.NewGuid(), "auditor_seguridad");

        var resultado = await behavior.Handle(
            comando,
            _ => Task.FromResult(Resultado<Guid>.Exitoso(Guid.NewGuid())),
            CancellationToken.None);

        Assert.True(resultado.EsExitoso);

        await auditoria.Received(1).AgregarAsync(
            Arg.Is<AuditoriaComando>(a =>
                a.UsuarioId == "auditor_seguridad" &&
                a.Accion == nameof(ComandoConEjecutadoPor)),
            Arg.Any<CancellationToken>());

        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PipelineCompleto_ComandoInvalido_AuditaFalloConTodosLosErroresConcatenados()
    {
        var logger = Substitute.For<ILogger<AuditLoggingBehavior<ComandoPrueba, Resultado<Guid>>>>();
        var auditoria = Substitute.For<IAuditoriaRepositorio>();
        var uow = Substitute.For<IUnitOfWork>();
        var fechaOperativa = Substitute.For<IFechaOperativa>();
        fechaOperativa.Hoy.Returns(new DateOnly(2026, 5, 10));

        var validador = new ValidadorComandoPrueba();
        var validationBehavior = new ValidationBehavior<ComandoPrueba, Resultado<Guid>>([validador]);
        var auditBehavior = new AuditLoggingBehavior<ComandoPrueba, Resultado<Guid>>(logger, auditoria, uow, fechaOperativa, new UsuarioNoAutenticado());

        // Simulamos la cadena: AuditLogging -> Validation -> Handler
        var comandoVacio = new ComandoPrueba("", "");

        var resultadoFinal = await auditBehavior.Handle(
            comandoVacio,
            ct => validationBehavior.Handle(
                comandoVacio,
                _ => Task.FromResult(Resultado<Guid>.Exitoso(Guid.NewGuid())),
                ct),
            CancellationToken.None);

        Assert.False(resultadoFinal.EsExitoso);
        Assert.Equal(2, resultadoFinal.Errores.Count);

        // Verifica que la auditoría registró exitoso: false con ambos errores concatenados
        await auditoria.Received(1).AgregarAsync(
            Arg.Is<AuditoriaComando>(a =>
                a.UsuarioId == "sistema" &&
                a.Accion == nameof(ComandoPrueba) &&
                a.Exitoso == false &&
                a.Error != null &&
                a.Error.Contains("El código es obligatorio") &&
                a.Error.Contains("El usuario es obligatorio")),
            Arg.Any<CancellationToken>());

        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MediatREndToEnd_ComandoConValidadorReal_FallaAntesDelHandlerYAudita()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        services.AddLogging();

        var auditoriaMock = Substitute.For<IAuditoriaRepositorio>();
        var fechaOperativaMock = Substitute.For<IFechaOperativa>();
        fechaOperativaMock.Hoy.Returns(new DateOnly(2026, 6, 1));

        services.AddSingleton(auditoriaMock);
        services.AddSingleton(fechaOperativaMock);
        services.AddSingleton<IUsuarioActual, UsuarioNoAutenticado>();

        // Mocks para las dependencias que necesitaría RegistrarClienteHandler si llegara a ejecutarse
        var clientesMock = Substitute.For<SICAFIN.Domain.Clientes.IClienteRepositorio>();
        var sucursalesMock = Substitute.For<SICAFIN.Domain.Clientes.ISucursalRepositorio>();
        var secuenciasMock = Substitute.For<SICAFIN.Domain.Clientes.ISecuenciaNumeroCliente>();
        var uowMock = Substitute.For<IUnitOfWork>();

        services.AddSingleton(clientesMock);
        services.AddSingleton(sucursalesMock);
        services.AddSingleton(secuenciasMock);
        services.AddSingleton(uowMock);

        // Registro idéntico al de produccion en DependencyInjection.cs
        services.AddValidatorsFromAssemblyContaining<IUnitOfWork>(includeInternalTypes: true);
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssemblyContaining<IUnitOfWork>();
            cfg.AddOpenBehavior(typeof(AuditLoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        using var sp = services.BuildServiceProvider();
        var mediator = sp.GetRequiredService<IMediator>();

        // Enviamos un RegistrarCliente con cédula inválida
        var comandoInvalido = new SICAFIN.Application.Clientes.Comandos.RegistrarCliente(
            NumeroDocumento: "1234567890", // Cédula no válida según algoritmo módulo 10
            TipoDocumento: "Cedula",
            Nombres: "Prueba",
            Apellidos: "Integracion",
            SucursalId: Guid.NewGuid(),
            UsuarioId: "operador_qa");

        var resultado = await mediator.Send(comandoInvalido);

        // El pipeline interceptó y retornó fallido sin llamar a la base de datos
        Assert.False(resultado.EsExitoso);
        Assert.Contains(resultado.Errores, e => e.Mensaje.Contains("La cédula ecuatoriana no es válida"));

        // El handler NUNCA tocó sucursal ni clientes
        await sucursalesMock.DidNotReceive().ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());

        // Pero la auditoría SÍ registró el intento fallido
        await auditoriaMock.Received(1).AgregarAsync(
            Arg.Is<AuditoriaComando>(a =>
                a.UsuarioId == "operador_qa" &&
                a.Accion == nameof(SICAFIN.Application.Clientes.Comandos.RegistrarCliente) &&
                a.Exitoso == false &&
                a.Error != null &&
                a.Error.Contains("La cédula ecuatoriana no es válida")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MediatREndToEnd_AsientoManualDescuadrado_FallaEnPipelineYAudita()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        services.AddLogging();

        var auditoriaMock = Substitute.For<IAuditoriaRepositorio>();
        var fechaOperativaMock = Substitute.For<IFechaOperativa>();
        fechaOperativaMock.Hoy.Returns(new DateOnly(2026, 6, 1));

        services.AddSingleton(auditoriaMock);
        services.AddSingleton(fechaOperativaMock);
        services.AddSingleton<IUsuarioActual, UsuarioNoAutenticado>();

        var asientosMock = Substitute.For<SICAFIN.Domain.Contabilidad.IAsientoRepositorio>();
        var cuentasMock = Substitute.For<SICAFIN.Domain.Contabilidad.ICuentaContableRepositorio>();
        var periodosMock = Substitute.For<SICAFIN.Domain.Contabilidad.IPeriodoRepositorio>();
        var uowMock = Substitute.For<IUnitOfWork>();

        services.AddSingleton(asientosMock);
        services.AddSingleton(cuentasMock);
        services.AddSingleton(periodosMock);
        services.AddSingleton(uowMock);

        services.AddValidatorsFromAssemblyContaining<IUnitOfWork>(includeInternalTypes: true);
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssemblyContaining<IUnitOfWork>();
            cfg.AddOpenBehavior(typeof(AuditLoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        using var sp = services.BuildServiceProvider();
        var mediator = sp.GetRequiredService<IMediator>();

        var partidas = new List<SICAFIN.Application.Contabilidad.Dtos.PartidaDto>
        {
            new("1.1.01", 500m, 0m),
            new("2.1.01", 0m, 450m) // Descuadrado por 50
        };
        var comandoInvalido = new SICAFIN.Application.Contabilidad.Comandos.RegistrarAsientoManual(
            "Diario",
            DateOnly.FromDateTime(DateTime.Today),
            "Asiento descuadrado e2e",
            null,
            "contador_qa",
            partidas);

        var resultado = await mediator.Send(comandoInvalido);

        Assert.False(resultado.EsExitoso);
        Assert.Contains(resultado.Errores, e => e.Mensaje.Contains("El asiento contable no está cuadrado"));

        // El repositorio de asientos NUNCA fue llamado
        await asientosMock.DidNotReceive().AgregarAsync(Arg.Any<SICAFIN.Domain.Contabilidad.AsientoContable>(), Arg.Any<CancellationToken>());

        // Se auditó el fallo en tiempo real
        await auditoriaMock.Received(1).AgregarAsync(
            Arg.Is<AuditoriaComando>(a =>
                a.UsuarioId == "contador_qa" &&
                a.Accion == nameof(SICAFIN.Application.Contabilidad.Comandos.RegistrarAsientoManual) &&
                a.Exitoso == false &&
                a.Error != null &&
                a.Error.Contains("El asiento contable no está cuadrado")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MediatREndToEnd_PipelineCompletoConAutorizacion_BloqueaNoAutorizadoYAudita()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        var auditoriaMock = Substitute.For<IAuditoriaRepositorio>();
        var fechaOperativaMock = Substitute.For<IFechaOperativa>();
        fechaOperativaMock.Hoy.Returns(new DateOnly(2026, 6, 1));

        services.AddSingleton(auditoriaMock);
        services.AddSingleton(fechaOperativaMock);
        services.AddSingleton<IUsuarioActual>(new AutorizacionBehaviorTests.UsuarioPrueba("cajero1", SICAFIN.Domain.Seguridad.Permisos.ClientesConsultar));

        var clientesMock = Substitute.For<SICAFIN.Domain.Clientes.IClienteRepositorio>();
        var sucursalesMock = Substitute.For<SICAFIN.Domain.Clientes.ISucursalRepositorio>();
        var secuenciasMock = Substitute.For<SICAFIN.Domain.Clientes.ISecuenciaNumeroCliente>();
        var uowMock = Substitute.For<IUnitOfWork>();

        services.AddSingleton(clientesMock);
        services.AddSingleton(sucursalesMock);
        services.AddSingleton(secuenciasMock);
        services.AddSingleton(uowMock);

        services.AddValidatorsFromAssemblyContaining<IUnitOfWork>(includeInternalTypes: true);
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssemblyContaining<IUnitOfWork>();
            cfg.AddOpenBehavior(typeof(AuditLoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(AutorizacionBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        using var sp = services.BuildServiceProvider();
        var mediator = sp.GetRequiredService<IMediator>();

        var comando = new SICAFIN.Application.Clientes.Comandos.RegistrarCliente(
            NumeroDocumento: "1234567890",
            TipoDocumento: "Cedula",
            Nombres: "Prueba",
            Apellidos: "Autorizacion",
            SucursalId: Guid.NewGuid(),
            UsuarioId: "cajero1");

        var resultado = await mediator.Send(comando);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("FORBIDDEN", resultado.Errores[0].Codigo);
        await sucursalesMock.DidNotReceive().ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await auditoriaMock.Received(1).AgregarAsync(
            Arg.Is<AuditoriaComando>(a =>
                a.UsuarioId == "cajero1" &&
                a.Accion == nameof(SICAFIN.Application.Clientes.Comandos.RegistrarCliente) &&
                !a.Exitoso &&
                a.Error != null &&
                a.Error.Contains("No tiene el permiso")),
            Arg.Any<CancellationToken>());
    }
}
