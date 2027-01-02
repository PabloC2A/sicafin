using System.Net.Http;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Grpc.Core;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
public sealed class AyudaContabilidadPruebas
{
    private const string PlanCuentas = SICAFIN.Contratos.Comun.CatalogoPermisos.MantenerPlanDeCuentasYMatrizContable;
    private const string AsientoManual = SICAFIN.Contratos.Comun.CatalogoPermisos.RegistrarAsientoManual;
    private const string ReportesBasicos = SICAFIN.Contratos.Comun.CatalogoPermisos.ConsultarReportesContablesBasicos;
    private const string CierrePeriodo = SICAFIN.Contratos.Comun.CatalogoPermisos.CerrarPeriodoContable;

    [Fact]
    public void CatalogoPostLogin_TieneGuiasCompletasYExcluyeElAcceso()
    {
        var acceso = typeof(PantallaAdministracionViewModel);
        var operativas = RegistroDescriptoresPantallas.TiposRegistrados.Where(tipo => tipo != acceso).ToArray();

        Assert.Equal(82, operativas.Length);
        Assert.All(operativas, tipo =>
        {
            var guia = GuiasEscritorio.ParaTipo(tipo);
            Assert.True(guia is not null, $"Falta la guía contextual de {tipo.Name}.");
            Assert.False(string.IsNullOrWhiteSpace(guia.Titulo));
            Assert.False(string.IsNullOrWhiteSpace(guia.Temas));
            Assert.InRange(guia.Pasos.Count, 3, 4);
            Assert.All(guia.Pasos, paso =>
            {
                Assert.False(string.IsNullOrWhiteSpace(paso.Titulo));
                Assert.False(string.IsNullOrWhiteSpace(paso.Explicacion));
                Assert.DoesNotMatch(@"(?i)\b(UUID|UTC|tu caja)\b", $"{paso.Titulo} {paso.Explicacion}");
            });
        });
        Assert.Null(GuiasEscritorio.ParaTipo(acceso));
    }

    [Fact]
    public Task GuiasContables_NaveganYConservanElAvancePorPantalla() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var sesion = new SesionAyuda(
                [PlanCuentas, AsientoManual, ReportesBasicos, CierrePeriodo],
                canal => [new PantallaContabilidadViewModel(canal), new PantallaAsientosContablesViewModel(canal),
                    new PantallaReportesContablesViewModel(canal), new PantallaCierresContablesViewModel(canal)]);
            await sesion.IniciarSesionAsync();
            var modelo = sesion.Modelo;
            Assert.Equal("Inicio", modelo.SeccionAbierta?.Titulo);

            modelo.AbrirAsistenteCommand.Execute(null);
            modelo.ModuloAsistente = "Contabilidad";
            Assert.Equal(3, modelo.GruposAsistente.Count);
            modelo.ModuloAsistente = "Reportes";
            Assert.Single(modelo.GruposAsistente);

            var idReportes = GuiasEscritorio.IdGuiaPantalla(typeof(PantallaReportesContablesViewModel));
            var idCierres = GuiasEscritorio.IdGuiaPantalla(typeof(PantallaCierresContablesViewModel));
            var idCuentas = GuiasEscritorio.IdGuiaPantalla(typeof(PantallaContabilidadViewModel));

            modelo.AbrirGrupoAsistenteCommand.Execute(idReportes);
            Assert.Contains("reportes", modelo.TituloAyuda, StringComparison.OrdinalIgnoreCase);
            Assert.IsType<PantallaReportesContablesViewModel>(modelo.PantallaActiva);
            modelo.AvanzarPasoAyudaCommand.Execute(null);
            Assert.Equal("Paso 2 de 4", modelo.ProgresoAyuda);

            modelo.CerrarAyudaCommand.Execute(null);
            modelo.AbrirAsistenteCommand.Execute(null);
            modelo.AbrirGrupoAsistenteCommand.Execute(idCierres);
            Assert.Equal("Paso 1 de 4", modelo.ProgresoAyuda);
            Assert.IsType<PantallaCierresContablesViewModel>(modelo.PantallaActiva);

            modelo.CerrarAyudaCommand.Execute(null);
            modelo.AbrirAsistenteCommand.Execute(null);
            modelo.AbrirGrupoAsistenteCommand.Execute(idReportes);
            Assert.Equal("Paso 2 de 4", modelo.ProgresoAyuda);
            modelo.CerrarAyudaCommand.Execute(null);

            modelo.AbrirAsistenteCommand.Execute(null);
            modelo.ReiniciarGrupoAsistenteCommand.Execute(idReportes);
            modelo.AbrirGrupoAsistenteCommand.Execute(idReportes);
            Assert.Equal("Paso 1 de 4", modelo.ProgresoAyuda);
            modelo.CerrarAyudaCommand.Execute(null);

            modelo.AbrirPantallaCommand.Execute(Assert.Single(modelo.Pantallas.OfType<PantallaContabilidadViewModel>()));
            var ventana = new MainWindow { DataContext = modelo };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var contextual = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), boton =>
                    boton.IsEffectivelyVisible && Equals(boton.Content, "Guía de esta pantalla"));
                contextual.Focus();
                contextual.Command?.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains("plan de cuentas", modelo.TituloAyuda, StringComparison.OrdinalIgnoreCase);
                var capa = Assert.IsType<CapaAsistenteGuiado>(ventana.FindControl<CapaAsistenteGuiado>("CapaAsistente"));
                var carcasa = Assert.IsType<Grid>(ventana.FindControl<Grid>("CarcasaPrincipal"));
                Assert.True(capa.IsEffectivelyVisible);
                Assert.False(carcasa.IsEffectivelyEnabled);

                ventana.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, string.Empty);
                Dispatcher.UIThread.RunJobs();
                Assert.False(modelo.MostrarAyudaEscritorio);
                Assert.True(carcasa.IsEffectivelyEnabled);
                Assert.Same(contextual, ventana.FocusManager?.GetFocusedElement());
                Assert.IsType<PantallaContabilidadViewModel>(modelo.PantallaActiva);
                modelo.AbrirAsistenteCommand.Execute(null);
                modelo.ModuloAsistente = "Contabilidad";
                Assert.Contains(modelo.GruposAsistente, tarjeta => tarjeta.Id == idCuentas && tarjeta.Porcentaje > 0);
                modelo.CerrarAyudaCommand.Execute(null);

                modelo.AbrirSeccionCommand.Execute("Inicio");
                Dispatcher.UIThread.RunJobs();
                Assert.Null(modelo.ComandoGuiaPagina);
                Assert.DoesNotContain(ventana.GetVisualDescendants().OfType<Button>(),
                    boton => boton.IsEffectivelyVisible && Equals(boton.Content, "Guía de esta pantalla"));
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task Asistente_ListaTodasLasGuiasAutorizadasSinLimitarElMenu() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var sesion = new SesionAyuda();
            await sesion.IniciarSesionAsync();
            var modelo = sesion.Modelo;

            modelo.AbrirAsistenteCommand.Execute(null);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var modulo in modelo.ModulosAsistente)
            {
                modelo.ModuloAsistente = modulo;
                ids.UnionWith(modelo.GruposAsistente.Select(tarjeta => tarjeta.Id));
            }

            var operativas = modelo.Pantallas.Where(pantalla =>
                RegistroDescriptoresPantallas.Obtener(pantalla.GetType())?.ModuloMenu is not ModuloMenuSuperior.Ninguno);
            Assert.True(ids.Count > 20);
            Assert.All(operativas, pantalla => Assert.Contains(GuiasEscritorio.IdGuiaPantalla(pantalla.GetType()), ids));
            Assert.DoesNotContain(GuiasEscritorio.IdGuiaPantalla(typeof(PantallaBajaSocioViewModel)), ids);
            Assert.Contains(GuiasEscritorio.IdRecorridoPrincipal, ids);
        });

    [Theory]
    [InlineData(typeof(PantallaTurnosCajaViewModel), SICAFIN.Contratos.Comun.CatalogoPermisos.AbrirTurno)]
    [InlineData(typeof(PantallaFichaSocioViewModel), SICAFIN.Contratos.Comun.CatalogoPermisos.RegistrarPersona)]
    [InlineData(typeof(PantallaCobrosVentanillaViewModel), SICAFIN.Contratos.Comun.CatalogoPermisos.CobrarCuotaDeCredito)]
    public Task GuiasOperativas_SoloAparecenParaPantallasAutorizadas(Type destino, string capacidad) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var sesion = new SesionAyuda([capacidad], canal =>
                [new PantallaTurnosCajaViewModel(canal), new PantallaFichaSocioViewModel(canal), new PantallaCobrosVentanillaViewModel(canal)]);
            await sesion.IniciarSesionAsync();
            var modelo = sesion.Modelo;
            var pantalla = Assert.Single(modelo.Pantallas);
            Assert.IsType(destino, pantalla);

            modelo.AbrirAsistenteCommand.Execute(null);
            modelo.ModuloAsistente = "Institución";
            var guia = Assert.Single(modelo.GruposAsistente);
            Assert.Equal(GuiasEscritorio.IdGuiaPantalla(destino), guia.Id);
            Assert.False(modelo.PuedeAbrirCajaAsistente);
            modelo.AbrirGrupoAsistenteCommand.Execute(guia.Id);
            Assert.Equal("Paso 1 de 4", modelo.ProgresoAyuda);
            modelo.AvanzarPasoAyudaCommand.Execute(null);
            Assert.Equal("Paso 2 de 4", modelo.ProgresoAyuda);
            Assert.Same(pantalla, modelo.PantallaActiva);
            Assert.Null(modelo.SeccionAbierta);
        });

    [Fact]
    public Task CapacidadRevocada_CierraLaGuiaYRechazaGruposAnteriores() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var sesion = new SesionAyuda([PlanCuentas, AsientoManual], canal =>
                [new PantallaContabilidadViewModel(canal), new PantallaAsientosContablesViewModel(canal)]);
            await sesion.IniciarSesionAsync();
            var modelo = sesion.Modelo;
            modelo.AbrirAsistenteCommand.Execute(null);
            var id = GuiasEscritorio.IdGuiaPantalla(typeof(PantallaContabilidadViewModel));
            modelo.AbrirGrupoAsistenteCommand.Execute(id);
            Assert.True(modelo.MostrarGuiaAyuda);

            sesion.Capacidades = [AsientoManual];
            await sesion.IniciarSesionAsync();
            Assert.DoesNotContain(modelo.Pantallas, pantalla => pantalla is PantallaContabilidadViewModel);
            Assert.False(modelo.MostrarAyudaEscritorio);
            Assert.False(modelo.MostrarGuiaAyuda);
            Assert.Null(modelo.PantallaGuiaAyuda);

            modelo.AbrirAsistenteCommand.Execute(null);
            modelo.ModuloAsistente = "Contabilidad";
            Assert.Equal(GuiasEscritorio.IdGuiaPantalla(typeof(PantallaAsientosContablesViewModel)), Assert.Single(modelo.GruposAsistente).Id);
            modelo.AbrirGrupoAsistenteCommand.Execute(id);
            Assert.True(modelo.MostrarAyudaEscritorio);
            Assert.False(modelo.MostrarGuiaAyuda);
            Assert.Equal("Inicio", modelo.SeccionAbierta?.Titulo);
        });

    [Fact]
    public Task Asistente_CambioDeCapacidadesNoConfundeIndicesDeRecorridos() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            const string socios = SICAFIN.Contratos.Comun.CatalogoPermisos.RegistrarPersona;
            using var sesion = new SesionAyuda([PlanCuentas, socios], canal =>
                [new PantallaContabilidadViewModel(canal), new PantallaFichaSocioViewModel(canal)]);
            await sesion.IniciarSesionAsync();
            var modelo = sesion.Modelo;
            var usuario = sesion.UsuarioId;
            modelo.AbrirAsistenteCommand.Execute(null);
            modelo.AbrirRecorridoAsistenteCommand.Execute(null);
            modelo.AvanzarPasoAyudaCommand.Execute(null);
            Assert.Equal("Institución", modelo.TituloPasoAyuda);
            modelo.CerrarAyudaCommand.Execute(null);

            modelo.AbrirAsistenteCommand.Execute(null);
            modelo.ModuloAsistente = "Inicio";
            modelo.AbrirGrupoAsistenteCommand.Execute(GuiasEscritorio.IdRecorridoPrincipal);
            modelo.AvanzarPasoAyudaCommand.Execute(null);
            Assert.Equal("Institución", modelo.TituloPasoAyuda);
            modelo.CerrarAyudaCommand.Execute(null);

            // El mismo usuario vuelve a acceder sin la capacidad del segundo paso.
            sesion.Capacidades = [PlanCuentas];
            await sesion.IniciarSesionAsync();
            Assert.Equal(usuario, sesion.UsuarioId);
            modelo.AbrirAsistenteCommand.Execute(null);
            Assert.Equal("Recorrido completo", modelo.TextoRecorridoAsistente);
            modelo.ModuloAsistente = "Inicio";
            var principal = Assert.Single(modelo.GruposAsistente, tarjeta => tarjeta.Id == GuiasEscritorio.IdRecorridoPrincipal);
            Assert.Equal(0d, principal.Porcentaje);
            modelo.AbrirRecorridoAsistenteCommand.Execute(null);
            Assert.Equal("Inicio", modelo.TituloPasoAyuda);
            modelo.AvanzarPasoAyudaCommand.Execute(null);
            Assert.Equal("Contabilidad", modelo.TituloPasoAyuda);
            modelo.CerrarAyudaCommand.Execute(null);

            modelo.AbrirAsistenteCommand.Execute(null);
            modelo.AbrirGrupoAsistenteCommand.Execute(principal.Id);
            Assert.Equal("Inicio", modelo.TituloPasoAyuda);
            modelo.CerrarAyudaCommand.Execute(null);

            // Al recuperar la composición previa, se recupera su avance exacto.
            sesion.Capacidades = [PlanCuentas, socios];
            await sesion.IniciarSesionAsync();
            modelo.AbrirAsistenteCommand.Execute(null);
            modelo.AbrirRecorridoAsistenteCommand.Execute(null);
            Assert.Equal("Institución", modelo.TituloPasoAyuda);
            modelo.CerrarAyudaCommand.Execute(null);
            modelo.AbrirAsistenteCommand.Execute(null);
            modelo.AbrirGrupoAsistenteCommand.Execute(principal.Id);
            Assert.Equal("Institución", modelo.TituloPasoAyuda);
        });

    [Fact]
    public Task Asistente_RetomaRecorridoYSeAislaEntreUsuarios() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var sesion = new SesionAyuda([PlanCuentas], canal => [new PantallaContabilidadViewModel(canal)]);
            await sesion.IniciarSesionAsync();
            var modelo = sesion.Modelo;
            var usuarioInicial = sesion.UsuarioId;
            modelo.AbrirAsistenteCommand.Execute(null);
            modelo.SugerenciasAsistente = true;
            modelo.AbrirRecorridoAsistenteCommand.Execute(null);
            var primerPaso = modelo.TituloPasoAyuda;
            Assert.Equal("Lateral", modelo.RegionPasoAsistente);
            modelo.AvanzarPasoAyudaCommand.Execute(null);
            var segundoPaso = modelo.TituloPasoAyuda;
            Assert.NotEqual(primerPaso, segundoPaso);
            modelo.CerrarAyudaCommand.Execute(null);

            modelo.AbrirAsistenteCommand.Execute(null);
            Assert.Contains("Retomar", modelo.TextoRecorridoAsistente, StringComparison.Ordinal);
            modelo.AbrirRecorridoAsistenteCommand.Execute(null);
            Assert.Equal(segundoPaso, modelo.TituloPasoAyuda);

            sesion.UsuarioId = Guid.CreateVersion7();
            await sesion.IniciarSesionAsync();
            modelo.AbrirAsistenteCommand.Execute(null);
            Assert.False(modelo.SugerenciasAsistente);
            modelo.AbrirRecorridoAsistenteCommand.Execute(null);
            Assert.Equal(primerPaso, modelo.TituloPasoAyuda);

            sesion.UsuarioId = usuarioInicial;
            await sesion.IniciarSesionAsync();
            modelo.AbrirAsistenteCommand.Execute(null);
            Assert.True(modelo.SugerenciasAsistente);
            modelo.AbrirRecorridoAsistenteCommand.Execute(null);
            Assert.Equal(segundoPaso, modelo.TituloPasoAyuda);
        });

    [Fact]
    public Task Asistente_RecorridoCambioDePantallaFinalizacionYLogout() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var sesion = new SesionAyuda([PlanCuentas, AsientoManual], canal =>
                [new PantallaContabilidadViewModel(canal), new PantallaAsientosContablesViewModel(canal)]);
            await sesion.IniciarSesionAsync();
            var modelo = sesion.Modelo;
            modelo.AbrirAsistenteCommand.Execute(null);
            modelo.AbrirRecorridoAsistenteCommand.Execute(null);

            var destinos = new HashSet<Type>();
            for (var indice = 0; indice < modelo.TotalPasosAyuda; indice++)
            {
                if (modelo.RegionPasoAsistente == "Contenido" && modelo.PantallaActiva is { } pantalla)
                {
                    destinos.Add(pantalla.GetType());
                }

                if (modelo.AyudaPuedeAvanzar)
                {
                    modelo.AvanzarPasoAyudaCommand.Execute(null);
                }
            }

            Assert.Contains(typeof(PantallaContabilidadViewModel), destinos);
            Assert.Contains(typeof(PantallaAsientosContablesViewModel), destinos);
            Assert.False(modelo.AyudaPuedeAvanzar);
            modelo.FinalizarGuiaAsistenteCommand.Execute(null);
            Assert.True(modelo.MostrarListaAyuda);
            Assert.True(modelo.MostrarAyudaEscritorio);
            Assert.Equal(100d, modelo.ProgresoGlobalAsistente);

            modelo.CerrarAyudaCommand.Execute(null);
            modelo.AbrirBusquedaGlobalCommand.Execute(true);
            Assert.True(modelo.MostrarBusquedaGlobal);
            modelo.AbrirAsistenteCommand.Execute(null);
            Assert.False(modelo.MostrarAyudaEscritorio);
            modelo.CerrarBusquedaGlobalCommand.Execute(null);
            modelo.AbrirAsistenteCommand.Execute(null);
            Assert.True(modelo.MostrarAyudaEscritorio);
            await modelo.CerrarSesionCommand.ExecuteAsync(null);
            Assert.False(modelo.EstaAutenticado);
            Assert.False(modelo.MostrarAyudaEscritorio);
            Assert.Empty(modelo.ModulosAsistente);
            Assert.False(modelo.SugerenciasAsistente);
        });

    [Fact]
    public Task Asistente_ConexionPerdidaCierraYBloqueaLaReapertura() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var sesion = new SesionAyuda([PlanCuentas], canal => [new PantallaContabilidadViewModel(canal)]);
            await sesion.IniciarSesionAsync();
            var modelo = sesion.Modelo;
            modelo.AbrirAsistenteCommand.Execute(null);
            Assert.True(modelo.MostrarAyudaEscritorio);

            await sesion.ProvocarDesconexionAsync();
            Dispatcher.UIThread.RunJobs();
            Assert.True(modelo.MostrarDialogoConexion);
            Assert.False(modelo.MostrarAyudaEscritorio);
            modelo.AbrirAsistenteCommand.Execute(null);
            modelo.AbrirRecorridoAsistenteCommand.Execute(null);
            Assert.False(modelo.MostrarAyudaEscritorio);
        });

    [Fact]
    public Task Asistente_AtajosSinHuecosYReinicioSoloConAvance() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var sesion = new SesionAyuda([PlanCuentas], canal => [new PantallaContabilidadViewModel(canal)]);
            await sesion.IniciarSesionAsync();
            var modelo = sesion.Modelo;
            var ventana = new MainWindow { DataContext = modelo };
            try
            {
                ventana.Show();
                modelo.AbrirAsistenteCommand.Execute(null);
                ventana.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                var capa = Assert.IsType<CapaAsistenteGuiado>(ventana.FindControl<CapaAsistenteGuiado>("CapaAsistente"));
                var botones = capa.GetVisualDescendants().OfType<Button>().Where(boton => boton.IsEffectivelyVisible).ToArray();
                Assert.DoesNotContain(botones, boton => Equals(boton.Content, "Reiniciar") || Equals(boton.Content, "Reiniciar una guía"));
                var atajo = Assert.Single(botones, boton => boton.Command == modelo.AbrirRecorridoAsistenteCommand);
                Assert.Equal(0, Grid.GetColumn(atajo));

                modelo.AbrirGrupoAsistenteCommand.Execute(GuiasEscritorio.IdRecorridoPrincipal);
                modelo.CerrarAyudaCommand.Execute(null);
                modelo.AbrirAsistenteCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains(capa.GetVisualDescendants().OfType<Button>(),
                    boton => boton.IsEffectivelyVisible && Equals(boton.Content, "Reiniciar"));
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task Asistente_InstitucionTieneAnclasDeControlesRealesEnCadaPaso() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
            var catalogo = new CatalogoPantallas(canal);
            Type[] tipos =
            [
                typeof(PantallaSociosViewModel), typeof(PantallaFichaSocioViewModel),
                typeof(PantallaAdmisionSocioViewModel), typeof(PantallaLiquidacionHaberesViewModel),
                typeof(PantallaConsentimientoViewModel), typeof(PantallaMultasSociosViewModel),
                typeof(PantallaListadoCreditoViewModel), typeof(PantallaSolicitudCreditoViewModel),
                typeof(PantallaComiteYDesembolsoViewModel), typeof(PantallaCobranzaYPrecancelacionViewModel),
                typeof(PantallaGarantiasYGarantesViewModel), typeof(PantallaAperturaAhorroViewModel),
                typeof(PantallaOperacionesAhorroViewModel), typeof(PantallaBloqueosCuentaViewModel),
                typeof(PantallaRecaudacionCompuestaViewModel), typeof(PantallaTurnosCajaViewModel),
                typeof(PantallaCobrosVentanillaViewModel), typeof(PantallaMovimientosBovedaViewModel),
                typeof(PantallaSupervisionCajaViewModel), typeof(PantallaCajasViewModel),
            ];
            try
            {
                foreach (var tipo in tipos)
                {
                    var pantalla = Assert.Single(catalogo.Pantallas, p => p.GetType() == tipo);
                    var guia = Assert.IsType<GuiaEscritorio>(GuiasEscritorio.Para(pantalla));
                    var vista = Assert.IsAssignableFrom<Control>(new LocalizadorVistas().Build(pantalla));
                    vista.DataContext = pantalla;
                    foreach (var paso in guia.Pasos)
                    {
                        Assert.True(paso.Ancla is not null || paso.NombreObjetivo is not null, $"{tipo.Name}: {paso.Titulo}");
                        var objetivo = paso.Ancla is { } ancla ? vista.FindControl<Control>(ancla) : null;
                        var porNombre = vista.GetLogicalDescendants().OfType<Control>().Concat(vista.GetVisualDescendants().OfType<Control>())
                            .Any(control => Avalonia.Automation.AutomationProperties.GetName(control) == paso.NombreObjetivo && paso.NombreObjetivo is not null);
                        Assert.True(objetivo is not null || porNombre, $"{tipo.Name}: {paso.Titulo} ({paso.Ancla ?? paso.NombreObjetivo})");
                    }
                }
            }
            finally
            {
                foreach (var pantalla in catalogo.Pantallas.OfType<IDisposable>())
                {
                    pantalla.Dispose();
                }
            }

            return Task.CompletedTask;
        });

    [Fact]
    public Task Asistente_FlujoSociosEnfocaLaVistaYOmiteDestinosSinPermiso() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var sesion = new SesionAyuda([SICAFIN.Contratos.Comun.CatalogoPermisos.RegistrarPersona], canal =>
                [new PantallaSociosViewModel(canal), new PantallaFichaSocioViewModel(canal),
                    new PantallaAdmisionSocioViewModel(canal), new PantallaBajaSocioViewModel(canal)]);
            await sesion.IniciarSesionAsync();
            var modelo = sesion.Modelo;
            var ventana = new MainWindow { DataContext = modelo };
            try
            {
                ventana.Show();
                modelo.AbrirAsistenteCommand.Execute(null);
                modelo.ModuloAsistente = "Institución";
                Assert.Contains(modelo.GruposAsistente, tarjeta => tarjeta.Id == "flujo-socios");
                modelo.AbrirGrupoAsistenteCommand.Execute("flujo-socios");
                ventana.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                ventana.UpdateLayout();
                var buscador = Assert.Single(ventana.GetVisualDescendants().OfType<Control>(),
                    control => control.IsEffectivelyVisible && control.Name == "GuiaFiltroPadronSocios");
                var capa = Assert.IsType<CapaAsistenteGuiado>(ventana.FindControl<CapaAsistenteGuiado>("CapaAsistente"));
                var marco = Assert.IsType<Border>(capa.FindControl<Border>("MarcoObjetivo"));
                Assert.True(marco.IsEffectivelyVisible);
                var buscadorCentro = buscador.TranslatePoint(new Point(buscador.Bounds.Width / 2, buscador.Bounds.Height / 2), capa);
                var marcoCentro = marco.TranslatePoint(new Point(marco.Bounds.Width / 2, marco.Bounds.Height / 2), capa);
                Assert.NotNull(buscadorCentro);
                Assert.NotNull(marcoCentro);
                Assert.InRange(Math.Abs(buscadorCentro.Value.X - marcoCentro.Value.X), 0, 1);
                Assert.InRange(Math.Abs(buscadorCentro.Value.Y - marcoCentro.Value.Y), 0, 1);

                var destinos = new HashSet<Type>();
                while (modelo.MostrarGuiaAyuda)
                {
                    if (modelo.PantallaGuiaAyuda is { } pantalla)
                    {
                        destinos.Add(pantalla.GetType());
                    }
                    if (!modelo.AyudaPuedeAvanzar)
                    {
                        break;
                    }
                    modelo.AvanzarPasoAyudaCommand.Execute(null);
                }
                Assert.Equal(2, destinos.Count);
                Assert.Contains(typeof(PantallaSociosViewModel), destinos);
                Assert.Contains(typeof(PantallaFichaSocioViewModel), destinos);
                Assert.DoesNotContain(typeof(PantallaAdmisionSocioViewModel), destinos);
                Assert.DoesNotContain(typeof(PantallaBajaSocioViewModel), destinos);
            }
            finally
            {
                ventana.Close();
            }
        });

    private sealed class SesionAyuda : IDisposable
    {
        private readonly TransporteSesion _transporte;
        private readonly CanalServicio _canal;
        private readonly PantallaAdministracionViewModel _acceso;
        private readonly IPantalla[] _pantallas;
        private readonly DirectoryInfo _directorioGuias = Directory.CreateTempSubdirectory("sicafin-ayuda-");

        public SesionAyuda(IReadOnlyList<string>? capacidades = null, Func<CanalServicio, IPantalla[]>? crearPantallas = null)
        {
            _transporte = new TransporteSesion();
            _canal = new ConstructorSesionEscritorio().ConServidor(_transporte).ConstruirCanal();
            var catalogo = crearPantallas is null
                ? new CatalogoPantallas(_canal)
                : new CatalogoPantallas([new PantallaAdministracionViewModel(_canal), .. crearPantallas(_canal)]);
            _acceso = catalogo.Pantallas.OfType<PantallaAdministracionViewModel>().Single();
            _pantallas = [.. catalogo.Pantallas.Where(pantalla => !ReferenceEquals(pantalla, _acceso))];
            _transporte.Capacidades = capacidades ?? [.. _pantallas.SelectMany(pantalla => pantalla.Permisos).Distinct(StringComparer.Ordinal)];
            Modelo = new MainWindowViewModel(catalogo, _canal, apariencia: null, despachadorUi: null, reloj: null,
                progresoGuias: new ServicioProgresoGuias(_directorioGuias.FullName));
        }

        public MainWindowViewModel Modelo { get; }

        public Guid UsuarioId
        {
            get => _transporte.UsuarioId;
            set => _transporte.UsuarioId = value;
        }

        public IReadOnlyList<string> Capacidades
        {
            set => _transporte.Capacidades = value;
        }

        public async Task IniciarSesionAsync()
        {
            _acceso.NombreUsuario = "operador.ayuda";
            _acceso.Contrasenia = "ClaveSintetica";
            await _acceso.IniciarSesionCommand.ExecuteAsync(null);
            Assert.True(Modelo.EstaAutenticado);
        }

        public async Task ProvocarDesconexionAsync()
        {
            _transporte.Disponible = false;
            var cliente = _canal.Cliente<ServicioSocios.ServicioSociosClient>();
            await Assert.ThrowsAsync<RpcException>(async () =>
            {
                using var consulta = cliente.ListarPadronSociosAsync(new ListarPadronSociosSolicitud(),
                    cancellationToken: TestContext.Current.CancellationToken);
                await consulta.ResponseAsync;
            });
        }

        public void Dispose()
        {
            Modelo.Dispose();
            foreach (var pantalla in _pantallas.OfType<IDisposable>())
            {
                pantalla.Dispose();
            }

            _canal.Dispose();
            _directorioGuias.Delete(recursive: true);
        }
    }

    private sealed class TransporteSesion : HttpMessageHandler
    {
        public Guid UsuarioId { get; set; } = Guid.CreateVersion7();

        public bool Disponible { get; set; } = true;

        public IReadOnlyList<string> Capacidades { get; set; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct)
        {
            if (solicitud.RequestUri?.AbsolutePath.EndsWith("/IniciarSesion", StringComparison.Ordinal) != true)
            {
                return Task.FromResult(Disponible
                    ? ContratosGrpcPrueba.Enmarcar(new Google.Protobuf.WellKnownTypes.Empty())
                    : ServidorGrpcSimulado.CrearRespuestaError(StatusCode.Unavailable));
            }

            var respuesta = ContratosGrpcPrueba.Crear(
                "ControlAcceso.IniciarSesionRespuesta",
                ("exito", true),
                ("sesion_usuario_id", Guid.CreateVersion7().ToString("D")),
                ("usuario_id", UsuarioId.ToString("D")),
                ("nombre_usuario", "operador.ayuda"),
                ("token_sesion", "sesion-sintetica-ayuda"));
            ContratosGrpcPrueba.AgregarTextos(respuesta, "capacidades", [.. Capacidades]);
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(respuesta));
        }
    }
}
