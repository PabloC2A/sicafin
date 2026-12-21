using System.Net.Http;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

public sealed class AvisosCarcasaPrincipalPruebas
{
    [Fact]
    public Task ErrorDeConsultaLocalSoloApareceComoNotificacionAlPresentarseEnModal() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            using var pantalla = new PantallaAviso(canal);
            using var carcasa = new MainWindowViewModel(new CatalogoPantallas([pantalla]), canal)
            {
                PantallaActiva = pantalla,
            };
            var globales = new List<AvisoPantalla>();
            pantalla.AvisoEmitido += (_, aviso) => globales.Add(aviso);

            await pantalla.FallarConsultaAsync(TestContext.Current.CancellationToken);

            Assert.Equal(PantallaAviso.Detalle, pantalla.ErrorEnVista);
            Assert.Empty(globales);
            Assert.False(carcasa.HayNotificacionAbierta);

            pantalla.Abrir();
            await pantalla.FallarConsultaAsync(TestContext.Current.CancellationToken);

            Assert.Equal(PantallaAviso.Detalle, pantalla.ErrorEnVista);
            Assert.Empty(globales);
            Assert.True(carcasa.EsNotificacionError);
            Assert.Equal(PantallaAviso.Detalle, carcasa.MensajeNotificacion);
        });

    private sealed class PantallaAviso(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla
    {
        public const string Detalle = "No se pudo cargar la consulta.";

        public string Titulo => "Consulta";
        public string Modulo => "Pruebas";
        public IReadOnlyList<string> Permisos => [];
        public string? ErrorEnVista { get; private set; }

        public void Abrir() => AbrirModalFlotante(new object());

        public Task FallarConsultaAsync(CancellationToken cancellationToken) =>
            EjecutarConsultaAsync(
                () => true,
                _ => Task.FromResult(new Error { Mensaje = Detalle }),
                _ => false,
                error => error,
                _ => { },
                () => { },
                () => false,
                Detalle,
                cancellationToken,
                mostrarErrorEnVista: detalle => ErrorEnVista = detalle);
    }
}

public sealed class FormatosAuditoriaPruebas
{
    [Fact]
    public void ReferenciasConservanLosFormatosDeCadaPantallaSinMostrarElUuidCompleto()
    {
        const string id = "aabbccdd-699e-4fb9-9bd0-fe0072890042";
        Assert.Equal("Ref. aabbccdd", ReferenciaAuditoria.Corta(id));
        Assert.Equal("Ref. AABBCCDD", FormatosOperativos.FormatearReferencia(id, FormatosOperativos.EstiloReferencia.UuidMayusculas));
        Assert.Equal("Ref. aabbccdd", FormatosOperativos.FormatearReferencia(id, FormatosOperativos.EstiloReferencia.UuidMinusculas));
        Assert.Equal("AABBCCDD…", FormatosOperativos.FormatearReferencia(id, FormatosOperativos.EstiloReferencia.CompactaConElipsis));
        Assert.Equal("Referencia no disponible", FormatosOperativos.FormatearReferencia("no válido", FormatosOperativos.EstiloReferencia.UuidMinusculas));
    }

    [Fact]
    public void EtiquetasConservanTildesYSiglasDeCodigosConocidosYNoCatalogados()
    {
        Assert.Equal("Crítico", ReferenciaAuditoria.Etiqueta("CRITICO"));
        Assert.Equal("Revisión ROS UAFE", EtiquetaPrevencion.DeCodigo("REVISION_ROS_UAFE"));
        Assert.Equal("Integración SFPS", EtiquetasRegulacion.Visible("INTEGRACION_SFPS"));
        Assert.Equal("Consentimiento LOPDP", PantallaGestionDocumentalViewModel.Etiqueta("CONSENTIMIENTO_LOPDP"));
        Assert.Equal("Validación JPRF y SEPS", FormatosOperativos.HumanizarCodigo("VALIDACIÓN_JPRF_Y_SEPS"));
    }
}
