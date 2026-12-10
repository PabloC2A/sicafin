using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
public sealed class ServiciosEscritorioPruebas
{
    [Fact]
    public async Task VistaPreviaReporte_ConsultarAsync_ProyectaFilasPreliminarYTraduceErroresSinFugas()
    {
        var ct = TestContext.Current.CancellationToken;
        var servidor = new ServidorGrpcSimulado()
            .Registrar<ConsultaReporteContableSolicitud, ConsultaReporteContableRespuesta>(
                "/ConsultarReporteContable",
                _ => new ConsultaReporteContableRespuesta
                {
                    Titulo = "Balance de Comprobación",
                    EsPreliminar = true,
                    Columnas =
                    {
                        new ColumnaReporteProto { Nombre = "codigo", Etiqueta = "Código" },
                        new ColumnaReporteProto { Nombre = "nombre", Etiqueta = "Cuenta" },
                        new ColumnaReporteProto { Nombre = "saldo", Etiqueta = "Saldo" },
                    },
                    Filas =
                    {
                        new FilaReporteProto
                        {
                            Celdas =
                            {
                                new CeldaReporteProto { Columna = "saldo", Valor = "$ 1.250,00" },
                                new CeldaReporteProto { Columna = "codigo", Valor = "1101" },
                            },
                        },
                    },
                });

        using var canal = new ConstructorSesionEscritorio()
            .ConServidor(servidor)
            .ConstruirCanal();

        var vista = new VistaPreviaReporteViewModel(
            canal,
            new ConsultaReporteContableSolicitud { FechaCorte = "2026-11-26" },
            static _ => Task.FromResult<string?>(null));

        await vista.ConsultarAsync(ct);

        Assert.Equal("Balance de Comprobación", vista.Titulo);
        Assert.True(vista.EsPreliminar);
        Assert.Equal(["Código", "Cuenta", "Saldo"], vista.Columnas);
        var fila = Assert.Single(vista.Filas);
        Assert.Equal(["1101", string.Empty, "$ 1.250,00"], fila.Celdas);
        Assert.Equal(string.Empty, vista.Mensaje);

        servidor.RegistrarErrorGrpc("/ConsultarReporteContable", StatusCode.Unavailable, "detalle interno sqlcipher");
        await vista.ConsultarAsync(ct);

        Assert.False(string.IsNullOrWhiteSpace(vista.Mensaje));
        Assert.DoesNotContain("sqlcipher", vista.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task VerificadorComprobanteComando_RechazaTablaDistintaToleraJsonCorruptoYDeserializaRecibo()
    {
        var ct = TestContext.Current.CancellationToken;
        var comandoId = Guid.CreateVersion7();
        var respuestaActual = new ConsultaEstadoComandoRespuesta
        {
            Encontrado = true,
            Operacion = "MantenerCuentaContable",
            EntidadTabla = "con_plan_cuenta",
            ResultadoJson = """{"codigo":"1101","nombre":"Caja general"}""",
        };

        var servidor = new ServidorGrpcSimulado()
            .Registrar<ConsultaEstadoComandoSolicitud, ConsultaEstadoComandoRespuesta>(
                "/ConsultarEstadoComando",
                _ => respuestaActual);

        using var canal = new ConstructorSesionEscritorio()
            .ConServidor(servidor)
            .ConstruirCanal();

        var valido = await VerificadorComprobanteComando.ConsultarComprobanteAsync<ReciboPrueba>(
            canal,
            comandoId,
            "MantenerCuentaContable",
            EntidadComando.PlanCuentas,
            TimeSpan.FromSeconds(10),
            ct);

        Assert.NotNull(valido);
        Assert.NotNull(valido.Value.Recibo);
        Assert.Equal("1101", valido.Value.Recibo!.Codigo);
        Assert.Equal("Caja general", valido.Value.Recibo.Nombre);

        // Tabla distinta no coincide con la entidad de dominio esperada.
        respuestaActual = new ConsultaEstadoComandoRespuesta
        {
            Encontrado = true,
            Operacion = "MantenerCuentaContable",
            EntidadTabla = "tes_caja",
            ResultadoJson = """{"codigo":"1101","nombre":"Caja general"}""",
        };

        var tablaDistinta = await VerificadorComprobanteComando.ConsultarComprobanteAsync<ReciboPrueba>(
            canal,
            comandoId,
            "MantenerCuentaContable",
            EntidadComando.PlanCuentas,
            TimeSpan.FromSeconds(10),
            ct);
        Assert.Null(tablaDistinta);

        var (estadoCrudo, coincide) = await VerificadorComprobanteComando.ConsultarEstadoAsync(
            canal,
            comandoId,
            "MantenerCuentaContable",
            EntidadComando.PlanCuentas,
            TimeSpan.FromSeconds(10),
            ct);
        Assert.True(estadoCrudo.Encontrado);
        Assert.False(coincide);

        // JSON corrupto se tolera devolviendo comprobante nulo sin lanzar excepción.
        respuestaActual = new ConsultaEstadoComandoRespuesta
        {
            Encontrado = true,
            Operacion = "MantenerCuentaContable",
            EntidadTabla = "con_plan_cuenta",
            ResultadoJson = "{json-corrupto",
        };

        var corrupto = await VerificadorComprobanteComando.ConsultarComprobanteAsync<ReciboPrueba>(
            canal,
            comandoId,
            "MantenerCuentaContable",
            EntidadComando.PlanCuentas,
            TimeSpan.FromSeconds(10),
            ct);
        Assert.NotNull(corrupto);
        Assert.Null(corrupto.Value.Recibo);
    }

    private sealed record ReciboPrueba(string Codigo, string Nombre);
}
