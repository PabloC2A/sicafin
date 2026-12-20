using System.Net.Http;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.PrevencionLavado;

public sealed class PrevencionCorreccionesUxPruebas
{
    [Trait("Categoria", "Escritorio")]
    [Fact]
    public Task PrecargaResuPermiteConfirmarSinFilaSeleccionada() => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        canal.EstablecerSesion("sesion-prevencion");
        canal.Operativo.UltimoReporteEmitidoId = Guid.CreateVersion7().ToString("D");
        using var modelo = new PantallaReportesResuViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        modelo.PrecargarDesdeSesionCommand.Execute(null);
        modelo.FechaEnvio = "2026-02-10";
        modelo.AcuseRecibo = "ACUSE-01";
        modelo.SolicitarEnvioResuCommand.Execute(null);
        Assert.Null(modelo.TablaResu.Seleccionada);
        Assert.True(modelo.MostrarConfirmacion);
        return Task.CompletedTask;
    });

    [Trait("Categoria", "Escritorio")]
    [Fact]
    public Task CambiarFiltroRosDescartaListadoAnterior() => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaReportesRosViewModel(canal);
        modelo.TablaRos.Cargar([new FilaTexto("ROS", Id: Guid.CreateVersion7().ToString("D"))]);
        modelo.FiltroEnvio = "ENVIADO";
        Assert.True(modelo.TablaRos.Paginador.Vacio);
        Assert.Equal("—", modelo.TotalRosConsulta);
        Assert.Equal("—", modelo.RosPendientesConsulta);
        Assert.Equal("—", modelo.RosEnviadosConsulta);
        return Task.CompletedTask;
    });

    [Trait("Categoria", "Escritorio")]
    [Fact]
    public Task AlertaAceptaUuidEquivalenteAlConfirmar() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new Transporte();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-prevencion");
        using var modelo = new PantallaAlertasLavadoViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        var id = Guid.CreateVersion7();
        modelo.AlertaLavadoId = id.ToString("N").ToUpperInvariant();
        modelo.Analisis = "Análisis inicial";
        modelo.DecisionCierre = modelo.Decisiones[1];
        modelo.SolicitarCierreCommand.Execute(null);
        Assert.True(modelo.MostrarConfirmacion);
        modelo.AlertaLavadoId = $" {id:D} ";
        await modelo.ConfirmarOperacionCommand.ExecuteAsync(null);
        Assert.Equal(1, transporte.Cierres);
    });

    [Theory]
    [Trait("Categoria", "Escritorio")]
    [InlineData(true)]
    [InlineData(false)]
    public Task ReconsultaResuSoloPermiteEnviarUnaEmisionVigente(bool incluida) => SesionAvalonia.EjecutarAsync(async () =>
    {
        var id = Guid.CreateVersion7();
        using var transporte = new TransporteResu(id, incluida);
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-prevencion");
        canal.Operativo.UltimoReporteEmitidoId = id.ToString("D");
        using var modelo = new PantallaReportesResuViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        if (incluida)
        {
            modelo.PrecargarDesdeSesionCommand.Execute(null);
            modelo.ReporteEmitidoId = id.ToString("N").ToUpperInvariant();
        }

        await modelo.ConsultarResuCommand.ExecuteAsync(null);
        if (!incluida)
        {
            modelo.PrecargarDesdeSesionCommand.Execute(null);
        }

        Assert.Equal(incluida ? id.ToString("D") : string.Empty, modelo.ReporteEmitidoId);
        modelo.FechaEnvio = "2026-02-10";
        modelo.AcuseRecibo = "ACUSE-01";
        modelo.SolicitarEnvioResuCommand.Execute(null);
        Assert.Equal(incluida, modelo.MostrarConfirmacion);
        await modelo.ConfirmarOperacionCommand.ExecuteAsync(null);
        Assert.Equal(incluida ? 1 : 0, transporte.Envios);
        Assert.Equal(incluida ? id.ToString("D") : null, transporte.ReporteEnviado);
        if (incluida)
        {
            Assert.Contains("ACUSE-01", modelo.ResumenResu, StringComparison.Ordinal);
        }
    });

    [Fact]
    [Trait("Categoria", "Escritorio")]
    public Task FalloDeConsultaRosDescartaFilasEIndicadoresAnteriores() => SesionAvalonia.EjecutarAsync(async () =>
    {
        var id = Guid.CreateVersion7();
        using var transporte = new TransporteRos(id);
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-prevencion");
        using var modelo = new PantallaReportesRosViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());

        await modelo.ConsultarRosCommand.ExecuteAsync(null);
        Assert.False(modelo.TablaRos.Paginador.Vacio);
        Assert.Equal("2", modelo.TotalRosConsulta);
        Assert.Equal("1", modelo.RosPendientesConsulta);
        Assert.Equal("1", modelo.RosEnviadosConsulta);

        transporte.FallarConsulta = true;
        await modelo.ConsultarRosCommand.ExecuteAsync(null);
        Assert.Equal(2, transporte.Consultas);
        Assert.True(modelo.TablaRos.Paginador.Vacio);
        Assert.Equal("—", modelo.TotalRosConsulta);
        Assert.Equal("—", modelo.RosPendientesConsulta);
        Assert.Equal("—", modelo.RosEnviadosConsulta);
    });

    [Theory]
    [Trait("Categoria", "Escritorio")]
    [InlineData(true)]
    [InlineData(false)]
    public Task ConfirmacionRosSoloEnviaSiElIdentificadorEsEquivalente(bool equivalente) => SesionAvalonia.EjecutarAsync(async () =>
    {
        var id = Guid.CreateVersion7();
        using var transporte = new TransporteRos(id);
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-prevencion");
        using var modelo = new PantallaReportesRosViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        modelo.RosId = id.ToString("N").ToUpperInvariant();
        modelo.FechaEnvio = "2026-02-10";
        modelo.NumeroUafe = "UAFE-01";

        modelo.SolicitarEnvioRosCommand.Execute(null);
        Assert.True(modelo.MostrarConfirmacion);
        modelo.RosId = equivalente ? $" {id:D} " : Guid.CreateVersion7().ToString("D");
        await modelo.ConfirmarOperacionCommand.ExecuteAsync(null);

        Assert.Equal(equivalente ? 1 : 0, transporte.Envios);
        Assert.Equal(equivalente ? id.ToString("D") : null, transporte.RosEnviado);
        if (equivalente)
        {
            Assert.Contains("Constancia manual registrada", modelo.ResumenRos, StringComparison.Ordinal);
        }
        if (!equivalente)
        {
            Assert.Contains("Los datos cambiaron", modelo.Mensaje, StringComparison.Ordinal);
        }
    });

    private sealed class TransporteRos(Guid id) : HttpMessageHandler
    {
        public bool FallarConsulta { get; set; }
        public int Consultas { get; private set; }
        public int Envios { get; private set; }
        public string? RosEnviado { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var ruta = request.RequestUri?.AbsolutePath;
            if (ruta?.EndsWith("/ConsultarReportesRos", StringComparison.Ordinal) == true)
            {
                Consultas++;
                var respuesta = ContratosGrpcPrueba.Crear("PrevencionLavado.ConsultarReportesRosRespuesta", ("exito", !FallarConsulta));
                if (!FallarConsulta)
                {
                    ContratosGrpcPrueba.Agregar(respuesta, "reportes",
                        ContratosGrpcPrueba.Crear("PrevencionLavado.ReporteRosResumenContrato", ("ros_id", id.ToString("D"))),
                        ContratosGrpcPrueba.Crear("PrevencionLavado.ReporteRosResumenContrato",
                            ("ros_id", Guid.CreateVersion7().ToString("D")), ("enviado", true)));
                }

                return ContratosGrpcPrueba.Enmarcar(respuesta);
            }

            if (ruta?.EndsWith("/RegistrarEnvioRos", StringComparison.Ordinal) == true && request.Content is not null)
            {
                var cuerpo = await request.Content.ReadAsByteArrayAsync(cancellationToken);
                var solicitud = ContratosGrpcPrueba.LeerSolicitud("PrevencionLavado.RegistrarEnvioRosSolicitud", cuerpo);
                RosEnviado = ContratosGrpcPrueba.Campo<string>(solicitud, "ros_id");
                Envios++;
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                    "PrevencionLavado.ReporteRosRespuesta", ("exito", true), ("ros_id", RosEnviado!),
                    ("fecha_envio", "2026-02-10"), ("numero_uafe", "UAFE-01"), ("dentro_de_plazo", true)));
            }

            throw new HttpRequestException("Transporte de prueba.");
        }
    }

    private sealed class TransporteResu(Guid id, bool incluida) : HttpMessageHandler
    {
        public int Envios { get; private set; }
        public string? ReporteEnviado { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var ruta = request.RequestUri?.AbsolutePath;
            if (ruta?.EndsWith("/ConsultarReportesResu", StringComparison.Ordinal) == true)
            {
                var respuesta = ContratosGrpcPrueba.Crear("PrevencionLavado.ConsultarReportesResuRespuesta", ("exito", true));
                if (incluida)
                {
                    ContratosGrpcPrueba.Agregar(respuesta, "reportes",
                        ContratosGrpcPrueba.Crear("PrevencionLavado.ReporteResuResumenContrato",
                            ("reporte_emitido_id", id.ToString("D")), ("fecha_corte", "2026-01-31"), ("version", 1)));
                }

                return ContratosGrpcPrueba.Enmarcar(respuesta);
            }

            if (ruta?.EndsWith("/RegistrarEnvioResu", StringComparison.Ordinal) == true && request.Content is not null)
            {
                var cuerpo = await request.Content.ReadAsByteArrayAsync(cancellationToken);
                var solicitud = ContratosGrpcPrueba.LeerSolicitud("PrevencionLavado.RegistrarEnvioResuSolicitud", cuerpo);
                ReporteEnviado = ContratosGrpcPrueba.Campo<string>(solicitud, "reporte_emitido_id");
                Envios++;
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                    "PrevencionLavado.ReporteResuRespuesta", ("exito", true),
                    ("reporte_emitido_id", ReporteEnviado!), ("acuse_recibo", "ACUSE-01"),
                    ("estado", "ENVIADO"), ("dentro_de_plazo", true)));
            }

            throw new HttpRequestException("Transporte de prueba.");
        }
    }

    private sealed class Transporte : HttpMessageHandler
    {
        public int Cierres { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsolutePath.EndsWith("/CerrarAlerta", StringComparison.Ordinal) == true)
            {
                Cierres++;
            }

            throw new HttpRequestException("Transporte de prueba.");
        }
    }
}
