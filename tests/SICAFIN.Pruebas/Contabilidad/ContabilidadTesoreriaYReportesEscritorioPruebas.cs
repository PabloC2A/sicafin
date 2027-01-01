using System.Globalization;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAvalonia.UI.Controls;
using Google.Protobuf;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Presentacion.Convertidores;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;
using static SICAFIN.Pruebas.Comun.MenuFluentPrueba;

namespace SICAFIN.Pruebas.Contabilidad;

[Trait("Categoria", "Escritorio")]
public sealed class ContabilidadTesoreriaYReportesEscritorioPruebas
{
    [Fact]
    public Task VistaPreviaDistingueNoConsultadaDeConsultaSinFilas() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteContabilidadTesoreriaYReportes(vistaPreviaVacia: true);
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-reportes");
            using var modelo = new PantallaReportesContablesViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.EstablecerAutorizacion(puedeBasicos: false, puedeOtros: false, puedeVistaPrevia: true);
            var vista = new PantallaReportesContables { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1200, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var estado = Assert.Single(vista.GetVisualDescendants().OfType<EstadoVacio>());
                Assert.Equal("Sin vista previa cargada", estado.Titulo);
                Assert.Contains("Vista previa", estado.Mensaje, StringComparison.Ordinal);

                await modelo.ConsultarVistaPreviaCommand.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();

                Assert.Equal("ConsultarReporteContable", Assert.Single(transporte.Metodos));
                Assert.True(modelo.PaginadorVistaPrevia.Vacio);
                Assert.Equal("Sin resultados en la vista previa", estado.Titulo);
                Assert.Contains("filtros", estado.Mensaje, StringComparison.OrdinalIgnoreCase);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task VistaPreviaConNivelFueraDeRangoNoConsultaAlServicio() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteContabilidadTesoreriaYReportes();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-reportes");
            using var modelo = new PantallaReportesContablesViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.NivelVistaPreviaTexto = "10";

            await modelo.ConsultarVistaPreviaCommand.ExecuteAsync(null);

            Assert.Empty(transporte.Metodos);
            Assert.Contains("entre 1 y 9", modelo.Mensaje);
        });

    [Fact]
    public Task AsientoManualMantieneIdentificadosDebeYHaberConImportesCargados() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new HttpClientHandler();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaAsientosContablesViewModel(canal);
            modelo.DebeLineaTexto = "21.50";
            modelo.HaberLineaTexto = "7.25";
            var vista = new PanelAsientoManual { DataContext = new FormularioAsientoManual(modelo) };
            var ventana = new Window { Content = vista, Width = 1200, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var campos = vista.GetVisualDescendants().OfType<TextBox>().ToArray();
                var debe = Assert.Single(campos, campo => campo.Text == "21.50");
                var haber = Assert.Single(campos, campo => campo.Text == "7.25");
                Assert.Equal("Debe (USD)", Assert.IsType<TextBlock>(AutomationProperties.GetLabeledBy(debe)).Text);
                Assert.Equal("Haber (USD)", Assert.IsType<TextBlock>(AutomationProperties.GetLabeledBy(haber)).Text);
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Fact]
    public Task SeparacionRoles_ContadorCajeroAuditorYOficialRespetanPermisosContables() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using (var compContador = new Composicion(new TransporteAcceso(
                "CONTADOR",
                "d8.mantener_plan_de_cuentas_y_matriz_contable",
                "d8.registrar_asiento_manual", "d8.corregir_asiento",
                "d8.cuadrar_auxiliares_con_la_contabilidad", "d8.cerrar_periodo_contable",
                "d8.cerrar_ejercicio_y_abrir_el_siguiente", "d8.liquidar_rol_de_pagos",
                "d8.elaborar_presupuesto_y_seguir_su_ejecucion", "d8.registrar_nota_de_debito_o_de_credito",
                "d9.conciliar_cuenta_bancaria", "d9.registrar_inversion",
                "d7.calificar_y_provisionar_cartera", "d7.calificar_otros_activos_de_riesgo",
                "d7.elaborar_informe_de_calificacion", "d7.castigar_credito",
                "d10.consultar_reportes_contables_basicos", "d10.consultar_otros_reportes_contables",
                "d10.emitir_estados_financieros", "d10.configurar_estructuras_de_reporte",
                "d10.generar_estructura_y_registrar_su_envio_manual")))
            {
                await AutenticarAsync(compContador);
                var pantallas = compContador.ModeloPrincipal.Pantallas;
                Assert.Contains(pantallas, p => p is PantallaContabilidadViewModel);
                Assert.Contains(pantallas, p => p is PantallaAsientosContablesViewModel);
                Assert.Contains(pantallas, p => p is PantallaCuadreAuxiliaresViewModel);
                Assert.Contains(pantallas, p => p is PantallaCierresContablesViewModel);
                Assert.Contains(pantallas, p => p is PantallaNominaViewModel);
                Assert.Contains(pantallas, p => p is PantallaPresupuestoViewModel);
                Assert.Contains(pantallas, p => p is PantallaNotasDebitoCreditoViewModel);
                Assert.Contains(pantallas, p => p is PantallaEntidadesYCuentasViewModel);
                Assert.Contains(pantallas, p => p is PantallaConciliacionBancariaViewModel);
                Assert.Contains(pantallas, p => p is PantallaInversionesViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaOrdenesTesoreriaViewModel);
                Assert.Contains(pantallas, p => p is PantallaCalificacionYProvisionesViewModel);
                Assert.Contains(pantallas, p => p is PantallaCastigoCreditoViewModel);
                Assert.Contains(pantallas, p => p is PantallaReportesContablesViewModel);
                Assert.Contains(pantallas, p => p is PantallaEstadosFinancierosViewModel);
                var est = Assert.Single(pantallas.OfType<PantallaEstructurasReporteViewModel>());
                Assert.True(est.PuedeListar);
                Assert.True(est.PuedeConfigurar);
                Assert.True(est.PuedePrepararYEnviar);
            }

            using (var compCajero = new Composicion(new TransporteAcceso(
                "CAJERO",
                "d9.registrar_orden_de_pago", "d9.registrar_orden_de_ingreso")))
            {
                await AutenticarAsync(compCajero);
                var pantallas = compCajero.ModeloPrincipal.Pantallas;
                var ordenes = Assert.Single(pantallas.OfType<PantallaOrdenesTesoreriaViewModel>());
                Assert.True(ordenes.PuedeOrdenPago);
                Assert.True(ordenes.PuedeOrdenIngreso);
                Assert.Single(compCajero.ModeloPrincipal.PantallasMenuContabilidad);
            }

            using (var compAuditor = new Composicion(new TransporteAcceso(
                "AUDITOR",
                "d10.consultar_reportes_contables_basicos",
                "d8.registrar_asiento_manual",
                "d9.conciliar_cuenta_bancaria",
                "d7.calificar_y_provisionar_cartera",
                "d7.castigar_credito",
                "d10.emitir_estados_financieros",
                "d10.configurar_estructuras_de_reporte")))
            {
                await AutenticarAsync(compAuditor);
                var pantallas = compAuditor.ModeloPrincipal.Pantallas;
                Assert.DoesNotContain(pantallas, p => p is PantallaAsientosContablesViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaConciliacionBancariaViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaCalificacionYProvisionesViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaCastigoCreditoViewModel);
                Assert.DoesNotContain(pantallas, p => p is PantallaEstadosFinancierosViewModel);

                var rep = Assert.Single(pantallas.OfType<PantallaReportesContablesViewModel>());
                Assert.True(rep.PuedeBasicos);
                Assert.False(rep.PuedeOtros);
                Assert.True(rep.PuedeVistaPrevia);

                var est = Assert.Single(pantallas.OfType<PantallaEstructurasReporteViewModel>());
                Assert.True(est.PuedeListar);
                Assert.False(est.PuedeConfigurar);
                Assert.False(est.PuedePrepararYEnviar);
            }

            using (var compAuditorSinPermisoReportes = new Composicion(new TransporteAcceso("AUDITOR")))
            {
                await AutenticarAsync(compAuditorSinPermisoReportes);
                var pantallas = compAuditorSinPermisoReportes.ModeloPrincipal.Pantallas;
                Assert.DoesNotContain(pantallas, p => p is PantallaReportesContablesViewModel);
                var est = Assert.Single(pantallas.OfType<PantallaEstructurasReporteViewModel>());
                Assert.True(est.PuedeListar);
                Assert.False(est.PuedeConfigurar);
                Assert.False(est.PuedePrepararYEnviar);
            }

            using (var compOficial = new Composicion(new TransporteAcceso(
                "OFICIAL_CREDITO",
                "d5.recibir_solicitud_de_credito")))
            {
                await AutenticarAsync(compOficial);
                Assert.Empty(compOficial.ModeloPrincipal.PantallasMenuContabilidad);
            }
        });

    [Fact]
    public Task RecorridoCompleto_CuarentaYCuatroOperacionesContabilidadTesoreriaRiesgoYReportes() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteContabilidadTesoreriaYReportes();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-fase4");
            var actorId = Guid.CreateVersion7();
            canal.Operativo.UltimoPeriodoContableId = transporte.PeriodoId;
            canal.Operativo.UltimoEjercicioId = transporte.EjercicioId;
            canal.Operativo.UltimoSocioId = transporte.SocioId;
            canal.Operativo.UltimoCreditoId = transporte.CreditoId;
            canal.Operativo.TurnoActivoId = transporte.TurnoId;

            // --- D8.1 Asientos contables (5 RPCs) ---
            using var asientosVm = new PantallaAsientosContablesViewModel(canal);
            asientosVm.CambiarUsuario(actorId);
            asientosVm.PrecargarDesdeSesionCommand.Execute(null);
            asientosVm.FechaAsiento = "2026-12-01";
            asientosVm.GlosaAsiento = "Ajuste por provisión mensual";

            asientosVm.CuentaLineaId = transporte.CuentaContableId;
            asientosVm.DebeLineaTexto = "100.00";
            asientosVm.HaberLineaTexto = "0.00";
            asientosVm.ReferenciaLinea = "DOC-SOP-01";
            asientosVm.AgregarLineaAsientoCommand.Execute(null);

            asientosVm.CuentaLineaId = transporte.CuentaContable2Id;
            asientosVm.DebeLineaTexto = "0.00";
            asientosVm.HaberLineaTexto = "50.00";
            asientosVm.AgregarLineaAsientoCommand.Execute(null);
            await asientosVm.RegistrarAsientoManualCommand.ExecuteAsync(null);
            Assert.DoesNotContain("RegistrarAsientoManual", transporte.Metodos); // descuadrado

            asientosVm.CuentaLineaId = transporte.CuentaContable2Id;
            asientosVm.DebeLineaTexto = "0.00";
            asientosVm.HaberLineaTexto = "50.00";
            asientosVm.AgregarLineaAsientoCommand.Execute(null);
            await asientosVm.RegistrarAsientoManualCommand.ExecuteAsync(null);
            Assert.Equal(transporte.AsientoId, canal.Operativo.UltimoAsientoId);
            await asientosVm.CargaActual;
            var asientoRegistrado = Assert.Single(asientosVm.PaginadorAsientos.Elementos);
            asientosVm.TextoBusqueda = asientoRegistrado.Numero;
            await asientosVm.BuscarAsientosCommand.ExecuteAsync(null);
            Assert.Equal(asientoRegistrado.AsientoId, Assert.Single(asientosVm.PaginadorAsientos.Elementos).AsientoId);
            await asientosVm.LimpiarBusquedaAsientosCommand.ExecuteAsync(null);

            await asientosVm.AprobarAsientoManualCommand.ExecuteAsync(null);
            asientosVm.MotivoRechazo = "Sustento incompleto";
            await asientosVm.RechazarAsientoManualCommand.ExecuteAsync(null);
            asientosVm.MotivoReverso = "Error en cuenta auxiliar";
            await asientosVm.CorregirAsientoCommand.ExecuteAsync(null);
            await asientosVm.AprobarReversoAsientoCommand.ExecuteAsync(null);

            // --- D8.2 Cuadre auxiliares (1 RPC) ---
            using var cuadreVm = new PantallaCuadreAuxiliaresViewModel(canal);
            cuadreVm.CambiarUsuario(actorId);
            cuadreVm.FechaCorte = "2026-12-01";
            await cuadreVm.CuadrarAuxiliaresCommand.ExecuteAsync(null);
            Assert.Equal(8, cuadreVm.PaginadorPartidas.Elementos.Count);
            Assert.Equal(2, cuadreVm.PaginadorPartidas.TotalPaginas);
            cuadreVm.PaginadorPartidas.PaginaSiguienteCommand.Execute(null);
            var partidaUltimaPagina = cuadreVm.PaginadorPartidas.Elementos[0];
            cuadreVm.TextoBusquedaPartidas = partidaUltimaPagina.CodigoCuenta;
            cuadreVm.AplicarBusquedaPartidasCommand.Execute(null);
            Assert.Contains(partidaUltimaPagina, cuadreVm.PaginadorPartidas.Elementos);
            Assert.All(cuadreVm.PaginadorPartidas.Elementos,
                partida => Assert.Contains(partidaUltimaPagina.CodigoCuenta, partida.CodigoCuenta, StringComparison.OrdinalIgnoreCase));
            cuadreVm.TextoBusquedaPartidas = "sin coincidencias";
            Assert.True(cuadreVm.PaginadorPartidas.Vacio);
            cuadreVm.LimpiarBusquedaPartidasCommand.Execute(null);
            Assert.Equal(8, cuadreVm.PaginadorPartidas.Elementos.Count);
            Assert.Equal(2, cuadreVm.PaginadorPartidas.TotalPaginas);

            // --- D8.3 Cierres contables (3 RPCs + invalidación) ---
            using var cierresVm = new PantallaCierresContablesViewModel(canal);
            cierresVm.CambiarUsuario(actorId);
            cierresVm.PrecargarDesdeSesionCommand.Execute(null);
            cierresVm.CerrarPeriodoContableCommand.Execute(null);
            Assert.True(cierresVm.MostrarConfirmacion);
            await cierresVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("2026-11", cierresVm.ResumenCierrePeriodo);

            cierresVm.PctReservaTexto = "15.00";
            await cierresVm.ConsultarPropuestaCierreCommand.ExecuteAsync(null);
            Assert.True(cierresVm.TienePropuestaVigente);

            // Cambiar parámetro invalida la propuesta y bloquea aprobación hasta recalcular.
            cierresVm.PctReservaTexto = "20.00";
            Assert.False(cierresVm.TienePropuestaVigente);
            cierresVm.AprobarCierreEjercicioCommand.Execute(null);
            Assert.False(cierresVm.MostrarConfirmacion);
            Assert.DoesNotContain("AprobarCierreEjercicio", transporte.Metodos);

            await cierresVm.ConsultarPropuestaCierreCommand.ExecuteAsync(null);
            Assert.True(cierresVm.TienePropuestaVigente);
            cierresVm.AprobarCierreEjercicioCommand.Execute(null);
            Assert.True(cierresVm.MostrarConfirmacion);
            Assert.DoesNotContain(cierresVm.EjercicioId, cierresVm.ResumenConfirmacion, StringComparison.Ordinal);
            cierresVm.AuditoriaControlId = Guid.CreateVersion7().ToString("D");
            await cierresVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.DoesNotContain("AprobarCierreEjercicio", transporte.Metodos);
            cierresVm.AuditoriaControlId = string.Empty;
            cierresVm.AprobarCierreEjercicioCommand.Execute(null);
            Assert.True(cierresVm.MostrarConfirmacion);
            await cierresVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("Cierre anual contabilizado", cierresVm.ResumenAprobacionEjercicio);

            // --- D8.4 Nómina (2 RPCs) ---
            using var nominaVm = new PantallaNominaViewModel(canal);
            nominaVm.CambiarUsuario(actorId);
            nominaVm.AplicarSesion(new ConstructorSesionEscritorio()
                .ConCapacidades(SICAFIN.Contratos.Comun.CatalogoPermisos.LiquidarRolDePagos)
                .ConstruirContextoSesion());
            nominaVm.PeriodoNominaId = transporte.PeriodoId;
            nominaVm.EmpleadoAjusteId = Guid.CreateVersion7().ToString("D");
            nominaVm.ConceptoAjusteId = Guid.CreateVersion7().ToString("D");
            nominaVm.ValorAjusteTexto = "45.00";
            nominaVm.AgregarAjusteNominaCommand.Execute(null);
            await nominaVm.LiquidarRolDePagosCommand.ExecuteAsync(null);
            Assert.Equal(transporte.RolPagosId, canal.Operativo.UltimoRolPagosId);

            nominaVm.AprobarRolDePagosCommand.Execute(null);
            Assert.True(nominaVm.MostrarConfirmacion);
            await nominaVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("COMP-ROL-01", nominaVm.ResumenAprobacion);

            // --- D8.5 Presupuesto (3 RPCs) ---
            using var presVm = new PantallaPresupuestoViewModel(canal);
            presVm.CambiarUsuario(actorId);
            presVm.EjercicioEjecucionId = transporte.EjercicioId;
            presVm.EjercicioRegistroId = transporte.EjercicioId;
            presVm.EjercicioReformaId = transporte.EjercicioId;
            presVm.ResolucionRegistroId = transporte.ResolucionId;
            presVm.CuentaPartidaId = transporte.CuentaContableId;
            presVm.MesPartidaTexto = "1";
            presVm.ValorPartidaTexto = "1500.00";
            presVm.AgregarPartidaPresupuestoCommand.Execute(null);
            await presVm.RegistrarPresupuestoCommand.ExecuteAsync(null);

            presVm.ResolucionReformaId = transporte.ResolucionId;
            presVm.CuentaReformaId = transporte.CuentaContableId;
            presVm.MesReformaTexto = "1";
            presVm.NuevoValorReformaTexto = "1800.00";
            presVm.MotivoReforma = "Ajuste operativo";
            await presVm.ReformarPresupuestoCommand.ExecuteAsync(null);
            await presVm.ConsultarEjecucionPresupuestoCommand.ExecuteAsync(null);
            var partidaPresupuestaria = Assert.Single(presVm.PaginadorEjecucion.Elementos);
            presVm.TextoBusquedaPartidas = "sin coincidencias";
            Assert.True(presVm.PaginadorEjecucion.Vacio);
            presVm.LimpiarBusquedaPartidasCommand.Execute(null);
            Assert.Same(partidaPresupuestaria, Assert.Single(presVm.PaginadorEjecucion.Elementos));

            // --- D8.6 Notas débito/crédito (1 RPC, doble firma) ---
            using var notasVm = new PantallaNotasDebitoCreditoViewModel(canal);
            notasVm.CambiarUsuario(actorId);
            notasVm.AbrirFormularioNotaCommand.Execute(null);
            Assert.IsType<FormularioNotaDebitoCredito>(notasVm.ModeloFormularioFlotante);
            notasVm.RegistrarNotaCommand.Execute(null);
            Assert.True(notasVm.MostrarFormularioFlotante);
            Assert.False(notasVm.MostrarConfirmacion);
            notasVm.NumeroCuenta = "AHO-0001";
            notasVm.TipoNota = "CREDITO";
            notasVm.MontoTexto = "120.00";
            notasVm.DocumentoSoporte = "DOC-NOTA-01";
            notasVm.Motivo = "Reajuste de comisión";
            notasVm.RegistrarNotaCommand.Execute(null);
            Assert.True(notasVm.MostrarConfirmacion);
            Assert.False(notasVm.MostrarFormularioFlotante);
            await notasVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("Pendiente de doble firma", notasVm.ResumenNota);

            notasVm.RegistrarNotaCommand.Execute(null);
            await notasVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("COMP-NOTA-01", notasVm.ResumenNota);

            // --- D9 Tesorería (9 RPCs) ---
            using var entidadesVm = new PantallaEntidadesYCuentasViewModel(canal);
            entidadesVm.CambiarUsuario(actorId);
            entidadesVm.AbrirFormularioEntidadSfnCommand.Execute(null);
            Assert.IsType<FormularioEntidadSfn>(entidadesVm.ModeloFormularioFlotante);
            entidadesVm.PersonaEntidadId = Guid.CreateVersion7().ToString("D");
            entidadesVm.CodigoEntidad = "BCO-01";
            await entidadesVm.RegistrarOActualizarEntidadSfnCommand.ExecuteAsync(null);
            Assert.False(entidadesVm.MostrarFormularioFlotante);
            Assert.Equal(transporte.EntidadSfnId, canal.Operativo.UltimaEntidadSfnId);

            entidadesVm.AbrirFormularioCuentaInstitucionalCommand.Execute(null);
            Assert.IsType<FormularioCuentaInstitucional>(entidadesVm.ModeloFormularioFlotante);
            entidadesVm.CuentaContableId = transporte.CuentaContableId;
            entidadesVm.NumeroCuenta = "2100456789";
            entidadesVm.FirmasAutorizadas = "Gerencia y Contabilidad";
            await entidadesVm.RegistrarCuentaInstitucionalCommand.ExecuteAsync(null);
            Assert.False(entidadesVm.MostrarFormularioFlotante);
            Assert.Equal(transporte.CuentaInstId, canal.Operativo.UltimaCuentaInstitucionalId);

            using var conciliacionVm = new PantallaConciliacionBancariaViewModel(canal);
            conciliacionVm.CambiarUsuario(actorId);
            conciliacionVm.PrecargarDesdeSesionCommand.Execute(null);
            conciliacionVm.FechaMovimiento = "2026-12-01";
            conciliacionVm.ValorMovimientoTexto = "500.00";
            conciliacionVm.ReferenciaMovimiento = "DEP-BCO-01";
            conciliacionVm.AgregarMovimientoBancoCommand.Execute(null);
            await conciliacionVm.RegistrarMovimientosBancariosCommand.ExecuteAsync(null);

            conciliacionVm.PeriodoConciliacion = "2026-12";
            conciliacionVm.SaldoEstadoCuentaTexto = "2500.00";
            await conciliacionVm.ConciliarCuentaBancariaCommand.ExecuteAsync(null);
            Assert.Equal(transporte.ConciliacionId, canal.Operativo.UltimaConciliacionId);
            await conciliacionVm.ConsultarConciliacionBancariaCommand.ExecuteAsync(null);
            Assert.Contains("Cuadrada: Sí", conciliacionVm.ResumenConciliacion);

            using var inversionesVm = new PantallaInversionesViewModel(canal);
            inversionesVm.CambiarUsuario(actorId);
            inversionesVm.PrecargarDesdeSesionCommand.Execute(null);
            inversionesVm.CuentaContableId = transporte.CuentaContableId;
            inversionesVm.MontoTexto = "5000.00";
            inversionesVm.TasaTexto = "6.50";
            inversionesVm.FechaApertura = "2026-12-01";
            inversionesVm.PlazoDiasTexto = "360";
            await inversionesVm.RegistrarInversionCommand.ExecuteAsync(null);
            Assert.Equal(transporte.InversionId, canal.Operativo.UltimaInversionId);
            Assert.Equal(8, inversionesVm.PaginadorCronograma.Elementos.Count);
            Assert.Equal(2, inversionesVm.PaginadorCronograma.TotalPaginas);
            inversionesVm.PaginadorCronograma.PaginaSiguienteCommand.Execute(null);
            var cuota = inversionesVm.PaginadorCronograma.Elementos[0];
            inversionesVm.BusquedaCronograma = cuota.FechaPago;
            Assert.Contains(cuota, inversionesVm.PaginadorCronograma.Elementos);
            inversionesVm.BusquedaCronograma = "sin coincidencias";
            Assert.True(inversionesVm.PaginadorCronograma.Vacio);
            Assert.True(inversionesVm.HayCuotasCronograma);
            inversionesVm.LimpiarBusquedaCronogramaCommand.Execute(null);
            Assert.Equal(8, inversionesVm.PaginadorCronograma.Elementos.Count);
            await inversionesVm.ConsultarInversionCommand.ExecuteAsync(null);

            using var ordenesVm = new PantallaOrdenesTesoreriaViewModel(canal);
            ordenesVm.CambiarUsuario(actorId);
            ordenesVm.PrecargarDesdeSesionCommand.Execute(null);
            ordenesVm.PersonaBeneficiarioId = Guid.CreateVersion7().ToString("D");
            ordenesVm.BeneficiarioNombre = "Proveedor Técnico";
            ordenesVm.DocumentoSoportePago = "FAC-001-0099";
            ordenesVm.ConceptoPago = "Servicio de mantenimiento";
            ordenesVm.MontoPagoTexto = "80.00";
            ordenesVm.RegistrarOrdenPagoCommand.Execute(null);
            Assert.True(ordenesVm.MostrarConfirmacion);
            await ordenesVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("Pendiente doble firma", ordenesVm.ResumenOrdenPago);

            ordenesVm.RegistrarOrdenPagoCommand.Execute(null);
            await ordenesVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("COMP-OP-01", ordenesVm.ResumenOrdenPago);

            ordenesVm.PersonaEntregaId = Guid.CreateVersion7().ToString("D");
            ordenesVm.QuienEntregaNombre = "Socio Aportante";
            ordenesVm.ConceptoIngreso = "Reposición caja";
            ordenesVm.MontoIngresoTexto = "150.00";
            ordenesVm.BeneficiarioFinalLicitud = "Caja Comunal";
            ordenesVm.OrigenFondosLicitud = "Efectivo";
            ordenesVm.DestinoFondosLicitud = "Tesorería";
            ordenesVm.RegistrarOrdenIngresoCommand.Execute(null);
            Assert.True(ordenesVm.MostrarConfirmacion);
            await ordenesVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("COMP-OI-01", ordenesVm.ResumenOrdenIngreso);

            // --- D7 Riesgo y provisiones (7 RPCs) ---
            using var riesgoVm = new PantallaCalificacionYProvisionesViewModel(canal);
            riesgoVm.CambiarUsuario(actorId);
            riesgoVm.FechaCorteCartera = "2026-12-01";
            await riesgoVm.CalificarCarteraCommand.ExecuteAsync(null);
            Assert.Single(riesgoVm.PaginadorCategorias.Elementos);

            riesgoVm.FechaCorteActivo = "2026-12-01";
            riesgoVm.CuentaActivoId = transporte.CuentaContableId;
            riesgoVm.SaldoActivoTexto = "1000.00";
            await riesgoVm.CalificarOtroActivoCommand.ExecuteAsync(null);

            riesgoVm.FechaCorteInforme = "2026-12-01";
            await riesgoVm.ElaborarInformeCommand.ExecuteAsync(null);
            Assert.Equal(transporte.InformeCalificacionId, canal.Operativo.UltimoInformeCalificacionId);
            await riesgoVm.ConsultarInformeCommand.ExecuteAsync(null);

            riesgoVm.FirmadoRepresentanteId = Guid.CreateVersion7().ToString("D");
            riesgoVm.ResolucionDirectivoId = transporte.ResolucionId;
            riesgoVm.ResolucionControlId = Guid.CreateVersion7().ToString("D");
            riesgoVm.ArchivoInformeId = Guid.CreateVersion7().ToString("D");
            await riesgoVm.AprobarInformeCommand.ExecuteAsync(null);

            riesgoVm.FechaPresentacionInforme = "2026-12-05";
            await riesgoVm.PresentarInformeCommand.ExecuteAsync(null);

            using var castigoVm = new PantallaCastigoCreditoViewModel(canal);
            castigoVm.CambiarUsuario(actorId);
            castigoVm.PrecargarDesdeSesionCommand.Execute(null);
            castigoVm.ResolucionId = transporte.ResolucionId;
            castigoVm.CastigarCreditoCommand.Execute(null);
            Assert.True(castigoVm.MostrarConfirmacion);
            await castigoVm.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.Contains("Castigado", castigoVm.ResumenCastigo);

            // --- D10 + Comun Reportes (14 RPCs) ---
            string? nombreGuardado = null;
            byte[]? bytesGuardados = null;
            var rutaTemp = Path.Combine(Path.GetTempPath(), $"sicafin-f4-{Guid.CreateVersion7():N}.pdf");
            try
            {
                using var reportesVm = new PantallaReportesContablesViewModel(canal);
                reportesVm.CambiarUsuario(actorId);
                reportesVm.ConectarGuardador((nombre, datos, _) =>
                {
                    nombreGuardado = nombre;
                    bytesGuardados = datos;
                    return Task.FromResult(true);
                });
                reportesVm.ConectarSelectorRuta(_ => Task.FromResult<string?>(rutaTemp));

                reportesVm.FechaCorteBasico = "2026-12-01";
                await reportesVm.ConsultarBasicoCommand.ExecuteAsync(null);
                await reportesVm.ExportarBasicoPdfCommand.ExecuteAsync(null);
                Assert.Equal("balance.pdf", nombreGuardado);
                Assert.NotNull(bytesGuardados);

                reportesVm.FechaCorteOtro = "2026-12-01";
                await reportesVm.ConsultarOtroCommand.ExecuteAsync(null);
                await reportesVm.ExportarOtroExcelCommand.ExecuteAsync(null);
                Assert.Equal("diario.xlsx", nombreGuardado);

                reportesVm.FechaCorteVistaPrevia = "2026-12-01";
                await reportesVm.ConsultarVistaPreviaCommand.ExecuteAsync(null);
                await reportesVm.ExportarVistaPreviaPdfCommand.ExecuteAsync(null);
                Assert.True(File.Exists(rutaTemp));

                using var estadosVm = new PantallaEstadosFinancierosViewModel(canal);
                estadosVm.CambiarUsuario(actorId);
                estadosVm.PrecargarDesdeSesionCommand.Execute(null);
                estadosVm.AbrirFormularioEmisionCommand.Execute(null);
                Assert.IsType<FormularioEmitirEstadoFinanciero>(estadosVm.ModeloFormularioFlotante);
                await estadosVm.EmitirEstadoFinancieroCommand.ExecuteAsync(null);
                await estadosVm.CargaActual.WaitAsync(TestContext.Current.CancellationToken);
                Assert.False(estadosVm.MostrarFormularioFlotante);
                estadosVm.AbrirFormularioEmisionCommand.Execute(null);
                await estadosVm.EmitirJuegoEstadosCommand.ExecuteAsync(null);
                await estadosVm.CargaActual.WaitAsync(TestContext.Current.CancellationToken);
                Assert.False(estadosVm.MostrarFormularioFlotante);
                Assert.NotEmpty(estadosVm.PaginadorEstados.Elementos);
                var estado = estadosVm.PaginadorEstados.Elementos[0];
                estadosVm.AbrirFormularioFirmaCommand.Execute(estado);
                estadosVm.RepresentanteDignatarioId = Guid.CreateVersion7().ToString("D");
                estadosVm.FirmarEstadoFinancieroCommand.Execute(null);
                await estadosVm.ConfirmarOperacionCommand.ExecuteAsync(null);
                await estadosVm.CargaActual.WaitAsync(TestContext.Current.CancellationToken);
                estadosVm.AbrirFormularioReemplazoCommand.Execute(Assert.Single(estadosVm.PaginadorEstados.Elementos));
                estadosVm.ReemplazarEstadoFinancieroCommand.Execute(null);
                await estadosVm.ConfirmarOperacionCommand.ExecuteAsync(null);
                await estadosVm.CargaActual.WaitAsync(TestContext.Current.CancellationToken);

                using var estVm = new PantallaEstructurasReporteViewModel(canal);
                estVm.CambiarUsuario(actorId);
                byte[]? bytesEstructura = null;
                estVm.ConectarGuardador((_, datos, _) =>
                {
                    bytesEstructura = datos;
                    return Task.FromResult(true);
                });
                await estVm.ListarEstructurasCommand.ExecuteAsync(null);
                var filaEst = Assert.Single(estVm.PaginadorEstructuras.Elementos);
                estVm.EstructuraSeleccionada = filaEst;

                estVm.EnteId = Guid.CreateVersion7().ToString("D");
                estVm.CodigoEstructuraConfig = "C01";
                estVm.VersionManual = "2.0";
                estVm.PatronNombre = "C01_{YYYYMM}.xml";
                estVm.Aplicabilidad = "TODAS";
                estVm.VigenteDesde = "2026-01-01";
                estVm.NombreCampo = "codigo_entidad";
                estVm.DominioCampo = "TEXTO";
                estVm.OrigenCampo = "ENTIDAD";
                estVm.AgregarCampoEstructuraCommand.Execute(null);
                estVm.DescripcionRegla = "Total activos";
                estVm.CuentaReglaId = transporte.CuentaContableId;
                estVm.FiltroRegla = "1.*";
                estVm.AgregarReglaCuadreCommand.Execute(null);
                await estVm.ConfigurarEstructuraCommand.ExecuteAsync(null);

                estVm.PeriodoPrepararId = transporte.PeriodoId;
                estVm.ReglaValorId = "R1";
                estVm.ValorReglaTexto = "1000.00";
                estVm.AgregarValorReglaCommand.Execute(null);
                await estVm.PrepararEstructuraCommand.ExecuteAsync(null);
                Assert.True(estVm.TieneArchivoGenerado);
                await estVm.GuardarArchivoEstructuraCommand.ExecuteAsync(null);
                Assert.NotNull(bytesEstructura);
                Assert.NotEmpty(bytesEstructura);

                await estVm.RegistrarEnvioEstructuraCommand.ExecuteAsync(null);
                estVm.AcuseRecibo = "ACUSE-SEPS-2026";
                await estVm.RegistrarAcuseEstructuraCommand.ExecuteAsync(null);
            }
            finally
            {
                if (File.Exists(rutaTemp))
                {
                    File.Delete(rutaTemp);
                }
            }

            string[] rpcEsperados =
            [
                "RegistrarAsientoManual",
                "ListarAsientosContables",
                "AprobarAsientoManual",
                "RechazarAsientoManual",
                "CorregirAsiento",
                "AprobarReversoAsiento",
                "CuadrarAuxiliares",
                "CerrarPeriodoContable",
                "CerrarEjercicio",
                "AprobarCierreEjercicio",
                "LiquidarRolDePagos",
                "AprobarRolDePagos",
                "RegistrarPresupuesto",
                "ReformarPresupuesto",
                "ConsultarEjecucionPresupuesto",
                "RegistrarNotaDebitoOCredito",
                "RegistrarOActualizarEntidadSfn",
                "RegistrarCuentaInstitucional",
                "RegistrarMovimientosBancarios",
                "ConciliarCuentaBancaria",
                "ConsultarConciliacionBancaria",
                "RegistrarInversion",
                "ConsultarInversion",
                "RegistrarOrdenPago",
                "RegistrarOrdenIngreso",
                "CalificarCartera",
                "CalificarOtroActivo",
                "ElaborarInformeCalificacion",
                "ConsultarInformeCalificacion",
                "AprobarInformeCalificacion",
                "PresentarInformeCalificacion",
                "CastigarCredito",
                "ConsultarReporteContableBasico",
                "ConsultarOtroReporteContable",
                "ConsultarReporteContable",
                "ExportarReporte",
                "EmitirEstadoFinanciero",
                "EmitirJuegoEstadosFinancieros",
                "ListarEmisionesFinancieras",
                "FirmarEstadoFinanciero",
                "ReemplazarEstadoFinanciero",
                "ListarEstructurasReporte",
                "ConfigurarEstructuraReporte",
                "PrepararEstructura",
                "RegistrarEnvioEstructura",
                "RegistrarAcuseEstructura",
            ];
            foreach (var rpc in rpcEsperados)
            {
                Assert.Contains(rpc, transporte.Metodos);
            }
        });

    [Fact]
    public Task CapturaFechasDeAsientosYReportes_PresentaDiaMesAnioYConservaIso() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var transporte = new TransporteContabilidadTesoreriaYReportes();
            using var canal = new CanalServicio(transporte);
            using var asientos = new PantallaAsientosContablesViewModel(canal) { FechaAsiento = "2026-03-07" };
            var vistaAsientos = new PanelAsientoManual { DataContext = new FormularioAsientoManual(asientos) };
            var ventanaAsientos = new Window { Content = vistaAsientos, Width = 1000, Height = 750 };
            ventanaAsientos.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                var fechaContable = Assert.IsType<CampoFecha>(vistaAsientos.FindControl<Control>("FechaAsientoCampo"));
                Assert.Equal("07/03/2026", fechaContable.Text);
                fechaContable.SetCurrentValue(CalendarDatePicker.SelectedDateProperty, new DateTime(2024, 2, 29));
                Assert.Equal("2024-02-29", asientos.FechaAsiento);
            }
            finally
            {
                ventanaAsientos.Close();
            }

            using var reportes = new PantallaReportesContablesViewModel(canal);
            var vistaReportes = new PantallaReportesContables { DataContext = reportes };
            var ventanaReportes = new Window { Content = vistaReportes, Width = 1000, Height = 750 };
            ventanaReportes.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                var fechaDesde = Assert.IsType<CampoFecha>(vistaReportes.FindControl<Control>("FechaDesdeBasicoCampo"));
                reportes.FechaDesdeBasico = "2026-04-08";
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(new DateTime(2026, 4, 8), fechaDesde.SelectedDate);
                var entrada = Assert.Single(fechaDesde.GetVisualDescendants().OfType<TextBox>(), c => c.Name == "PART_TextBox");
                Assert.Equal("08/04/2026", entrada.Text);
                fechaDesde.SetCurrentValue(CalendarDatePicker.SelectedDateProperty, null);
                Assert.Empty(reportes.FechaDesdeBasico);
                return true;
            }
            finally
            {
                ventanaReportes.Close();
            }
        });

    [Fact]
    public Task HistorialFechasDeAsientos_MuestraFechaLocalSinCambiarElDatoIso() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var transporte = new TransporteContabilidadTesoreriaYReportes();
            using var canal = new CanalServicio(transporte);
            using var asientos = new PantallaAsientosContablesViewModel(canal);
            asientos.PaginadorAsientos.RefrescarFuente(
                [new FilaAsientoSesionTabla(transporte.AsientoId, "AS-01", "2024-02-29", "Manual", "Borrador", "10.00", "10.00")]);
            var vista = new PantallaAsientosContables { DataContext = asientos };
            var ventana = new Window { Content = vista, Width = 1000, Height = 900 };
            ventana.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                var textos = vista.GetVisualDescendants().OfType<TextBlock>().Select(control => control.Text);
                Assert.Contains("AS-01", textos);
                Assert.Contains("29/02/2024", textos);
                Assert.Equal("2024-02-29", Assert.Single(asientos.PaginadorAsientos.Elementos).Fecha);
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public void TextoFechaCivil_NormalizaElFiltroYPreservaLaHoraUtc()
    {
        var formato = FechaVisibleConverter.Instancia;
        var cultura = CultureInfo.InvariantCulture;

        Assert.Equal("2024-02-29", formato.ConvertBack("29/02/2024", typeof(string), null, cultura));
        Assert.Equal("2024-02-29", formato.ConvertBack("2024-02-29", typeof(string), null, cultura));
        Assert.Equal("31/02/2024", formato.ConvertBack("31/02/2024", typeof(string), null, cultura));
        Assert.Equal("29/02/2024 23:15:01Z", formato.Convert("2024-02-29T23:15:01Z", typeof(string), null, cultura));
        Assert.Equal("2024-02-29T23:15:01Z", formato.ConvertBack("29/02/2024 23:15:01Z", typeof(string), "InstanteUtc", cultura));
    }

    [Fact]
    public Task MenuContabilidadYModalConfirmacion_FuncionanEnVentanaPrincipal() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var comp = new Composicion(new TransporteAcceso(
                "CONTADOR",
                "d8.registrar_nota_de_debito_o_de_credito",
                "d8.mantener_plan_de_cuentas_y_matriz_contable",
                "d9.conciliar_cuenta_bancaria",
                "d7.calificar_y_provisionar_cartera",
                "d7.elaborar_informe_de_calificacion",
                "d7.castigar_credito",
                "d10.emitir_estados_financieros"));
            await AutenticarAsync(comp);

            var ventana = comp.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var barraSuperior = Assert.Single(ventana.GetLogicalDescendants().OfType<BarraSuperior>());
                var menuContable = Assert.IsType<Button>(barraSuperior.FindControl<Button>("MenuContabilidad"));
                var menuReportes = Assert.IsType<Button>(barraSuperior.FindControl<Button>("MenuReportes"));
                var submenus = Elementos(Assert.IsType<FAMenuFlyout>(menuContable.Flyout).Items);
                Assert.Equal(["Registro y cierre", "Tesorería", "Riesgo de cartera"],
                    submenus.Select(TextoMenu));

                var opcionesReportes = Elementos(Assert.IsType<FAMenuFlyout>(menuReportes.Flyout).Items);
                Assert.Equal(["Ver Reportes", "Reportes contables y exportación", "Estados financieros y firmas", "Estructuras de reporte y envíos"],
                    opcionesReportes.Select(TextoMenu));
                Assert.DoesNotContain(opcionesReportes, item => TextoMenu(item) == "Créditos atrasados");
                var verReportes = Assert.IsType<FAMenuFlyoutItem>(opcionesReportes[0]);
                verReportes.Command!.Execute(verReportes.CommandParameter);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Inicio › Reportes", comp.ModeloPrincipal.SeccionAbierta?.Ruta);
                Assert.True(comp.ModeloPrincipal.EsModuloReportes);
                Assert.Contains("activo", menuReportes.Classes);

                var verRiesgo = Assert.Single(
                    Assert.IsType<FAMenuFlyoutSubItem>(submenus[2]).Items.OfType<FAMenuFlyoutItem>(),
                    item => item.Text == "Ver Riesgo de cartera");
                verRiesgo.Command!.Execute(verRiesgo.CommandParameter);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Inicio › Contabilidad › Riesgo de cartera", comp.ModeloPrincipal.SeccionAbierta?.Ruta);

                var notas = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaNotasDebitoCreditoViewModel>());
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(notas);
                Dispatcher.UIThread.RunJobs();
                var abrirNota = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(),
                    boton => boton.IsEffectivelyVisible && Equals(boton.Content, "Registrar nota"));
                Assert.True(abrirNota.Focus());
                abrirNota.Command!.Execute(null);
                Dispatcher.UIThread.RunJobs();

                var modalNota = Assert.IsType<CapaDialogo>(ventana.FindControl<CapaDialogo>("PanelFormularioFlotante"));
                Assert.True(modalNota.IsVisible);
                comp.ModeloPrincipal.LimpiarNotificacion();
                notas.RegistrarNotaCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.NotNull(notas.MensajeErrorActual);
                Assert.True(comp.ModeloPrincipal.HayNotificacionAbierta);
                Assert.True(comp.ModeloPrincipal.EsNotificacionError);
                Assert.Contains(notas.MensajeErrorActual, comp.ModeloPrincipal.MensajeNotificacion, StringComparison.Ordinal);

                notas.CerrarFormularioFlotanteCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(modalNota.IsVisible);
                Assert.Same(abrirNota, ventana.FocusManager?.GetFocusedElement());

                var calificacion = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaCalificacionYProvisionesViewModel>());
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(calificacion);
                Dispatcher.UIThread.RunJobs();
                comp.ModeloPrincipal.LimpiarNotificacion();
                await calificacion.ConsultarInformeCommand.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.True(comp.ModeloPrincipal.EsNotificacionError);
                Assert.Contains("informe", comp.ModeloPrincipal.MensajeNotificacion, StringComparison.OrdinalIgnoreCase);

                var castigoVm = Assert.Single(comp.ModeloPrincipal.Pantallas.OfType<PantallaCastigoCreditoViewModel>());
                comp.ModeloPrincipal.AbrirPantallaCommand.Execute(castigoVm);
                Dispatcher.UIThread.RunJobs();
                Assert.Same(castigoVm, comp.ModeloPrincipal.PantallaActiva);

                comp.ModeloPrincipal.LimpiarNotificacion();
                castigoVm.CastigarCreditoCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.True(comp.ModeloPrincipal.EsNotificacionError);
                Assert.False(castigoVm.MostrarConfirmacion);

                castigoVm.CreditoId = Guid.CreateVersion7().ToString("D");
                castigoVm.ResolucionId = Guid.CreateVersion7().ToString("D");
                castigoVm.CastigarCreditoCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();

                var modal = Assert.IsType<CapaDialogo>(ventana.FindControl<CapaDialogo>("ModalConfirmarOperacionCredito"));
                var barraLateral = Assert.Single(ventana.GetVisualDescendants().OfType<Control>(), c => c.Name == "BarraLateralPrincipal");
                Assert.True(modal.IsVisible);
                Assert.False(barraSuperior.IsEffectivelyEnabled);
                Assert.False(barraLateral.IsEffectivelyEnabled);

                comp.ModeloPrincipal.ConfirmacionCreditoActiva!.CancelarConfirmacionCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(modal.IsVisible);
                Assert.True(barraSuperior.IsEffectivelyEnabled);
                Assert.True(barraLateral.IsEffectivelyEnabled);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task BarraLateralYMiCuenta_NaveganColapsanYCierraSesion() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var comp = new Composicion(new TransporteAcceso(
                "CONTADOR",
                "d8.mantener_plan_de_cuentas_y_matriz_contable",
                "d8.registrar_asiento_manual",
                "d10.consultar_reportes_contables_basicos",
                "d10.emitir_estados_financieros"));
            await AutenticarAsync(comp);

            var ventana = comp.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var modelo = comp.ModeloPrincipal;
                Assert.True(modelo.TieneAccesosRapidosBarraLateral);
                Assert.True(modelo.TieneElementosMenuLateral);
                Assert.Contains(modelo.ElementosMenuLateral, e => e.Titulo == "Inicio");
                Assert.Contains(modelo.ElementosMenuLateral, e => e.Titulo == "Contabilidad");
                Assert.Contains(modelo.ElementosMenuLateral, e => e.Titulo == "Reportes");
                Assert.Equal(240, modelo.AnchoBarraLateral);

                var btnInicio = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(),
                    b => b.Name == "BotonInicioBarraLateral");
                btnInicio.Command!.Execute(btnInicio.CommandParameter);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Inicio", modelo.SeccionAbierta?.Ruta);
                Assert.Equal(["Contabilidad", "Reportes"],
                    modelo.SeccionAbierta!.Accesos.Select(a => a.Titulo));

                var navegacion = Assert.Single(ventana.GetLogicalDescendants().OfType<FANavigationView>());
                Assert.Contains(navegacion.MenuItems.OfType<FANavigationViewItemHeader>(),
                    h => (string?)h.Content == "Menú principal");
                var itemInicio = Assert.Single(navegacion.MenuItems.OfType<FANavigationViewItem>(),
                    i => i.Tag is ElementoMenuLateral elemento && elemento.Titulo == "Inicio");
                Assert.True(itemInicio.IsSelected);
                Assert.Same(itemInicio, navegacion.SelectedItem);
                Assert.Equal("Inicio", AutomationProperties.GetName(itemInicio));

                modelo.AlternarBarraLateralCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.True(modelo.BarraLateralColapsada);
                Assert.Equal(64, modelo.AnchoBarraLateral);
                Assert.False(navegacion.IsPaneOpen);
                Assert.True(btnInicio.IsEffectivelyVisible);

                var barraSuperior = Assert.Single(ventana.GetLogicalDescendants().OfType<BarraSuperior>());
                var menuMiCuenta = Assert.IsType<Button>(barraSuperior.FindControl<Button>("MenuMiCuenta"));
                var flyoutCuenta = Assert.IsType<FAMenuFlyout>(menuMiCuenta.Flyout);
                Assert.Contains("menu-modulo", flyoutCuenta.FlyoutPresenterClasses);

                var btnCerrarSesion = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(),
                    b => b.Name == "BotonCerrarSesionBarraLateral");
                btnCerrarSesion.Command!.Execute(btnCerrarSesion.CommandParameter);
                Dispatcher.UIThread.RunJobs();
                Assert.False(modelo.EstaAutenticado);
                Assert.Null(modelo.SeccionAbierta);
                Assert.IsType<PantallaAdministracionViewModel>(modelo.PantallaActiva);
                Assert.Null(modelo.MensajeEstado);
                Assert.False(modelo.MostrarBannerEstado);
                Assert.True(modelo.HayNotificacionAbierta);
                Assert.Equal(SICAFIN.Escritorio.Navegacion.TipoNotificacion.Exito, modelo.TipoNotificacionActual);
                Assert.Equal("Sesión cerrada correctamente.", modelo.MensajeNotificacion);
            }
            finally
            {
                ventana.Close();
            }
        });

    private static async Task AutenticarAsync(Composicion comp)
    {
        var acceso = Assert.IsType<PantallaAdministracionViewModel>(comp.ModeloPrincipal.PantallaActiva);
        acceso.NombreUsuario = "contador.prueba";
        acceso.Contrasenia = "ClaveSintetica";
        await acceso.IniciarSesionCommand.ExecuteAsync(null);
        Assert.True(comp.ModeloPrincipal.EstaAutenticado, acceso.MensajeError);
    }

    private sealed class TransporteAcceso(string rol, params string[] permisos) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.EndsWith("/IniciarSesion", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            var resp = ContratosGrpcPrueba.Crear(
                "ControlAcceso.IniciarSesionRespuesta",
                ("exito", true),
                ("sesion_usuario_id", Guid.CreateVersion7().ToString("D")),
                ("usuario_id", Guid.CreateVersion7().ToString("D")),
                ("nombre_usuario", "contador.prueba"),
                ("token_sesion", "token-prueba"));
            ContratosGrpcPrueba.AgregarTextos(resp, "roles", rol);
            ContratosGrpcPrueba.AgregarTextos(resp, "permisos", permisos);
            ContratosGrpcPrueba.AplicarCapacidades(resp);
            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(resp));
        }
    }

    private sealed class TransporteContabilidadTesoreriaYReportes(bool vistaPreviaVacia = false) : HttpMessageHandler
    {
        private bool _notaAutorizada;
        private bool _ordenPagoAutorizada;
        public List<string> Metodos { get; } = [];
        public string PeriodoId { get; } = Guid.CreateVersion7().ToString("D");
        public string EjercicioId { get; } = Guid.CreateVersion7().ToString("D");
        public string ResolucionId { get; } = Guid.CreateVersion7().ToString("D");
        public string CuentaContableId { get; } = Guid.CreateVersion7().ToString("D");
        public string CuentaContable2Id { get; } = Guid.CreateVersion7().ToString("D");
        public string AsientoId { get; } = Guid.CreateVersion7().ToString("D");
        public string RolPagosId { get; } = Guid.CreateVersion7().ToString("D");
        public string EntidadSfnId { get; } = Guid.CreateVersion7().ToString("D");
        public string CuentaInstId { get; } = Guid.CreateVersion7().ToString("D");
        public string ConciliacionId { get; } = Guid.CreateVersion7().ToString("D");
        public string InversionId { get; } = Guid.CreateVersion7().ToString("D");
        public string InformeCalificacionId { get; } = Guid.CreateVersion7().ToString("D");
        public string ReporteEmitidoId { get; } = Guid.CreateVersion7().ToString("D");
        public string SocioId { get; } = Guid.CreateVersion7().ToString("D");
        public string CreditoId { get; } = Guid.CreateVersion7().ToString("D");
        public string TurnoId { get; } = Guid.CreateVersion7().ToString("D");
        public string SolicitudAprobacionId { get; } = Guid.CreateVersion7().ToString("D");

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var metodo = request.RequestUri!.Segments[^1];
            Metodos.Add(metodo);
            var cuerpo = await request.Content!.ReadAsByteArrayAsync(ct);

            IMessage respuesta = metodo switch
            {
                "ListarAsientosContables" => CrearListadoAsientos(cuerpo),
                "RegistrarAsientoManual" or "AprobarAsientoManual" or "RechazarAsientoManual" =>
                    ContratosGrpcPrueba.Crear(
                        "Contabilidad.AsientoManualRespuesta",
                        ("exito", true),
                        ("asiento_id", AsientoId),
                        ("numero", "ASI-2026-0001"),
                        ("periodo_contable_id", PeriodoId),
                        ("fecha", "2026-12-01"),
                        ("tipo", "DIARIO"),
                        ("estado", metodo == "RechazarAsientoManual" ? "RECHAZADO" : "APROBADO"),
                        ("cuadra", true),
                        ("total_debe", Dinero(10000L)),
                        ("total_haber", Dinero(10000L))),
                "CorregirAsiento" or "AprobarReversoAsiento" =>
                    ContratosGrpcPrueba.Crear(
                        "Contabilidad.CorreccionAsientoRespuesta",
                        ("exito", true),
                        ("accion", "REVERSO"),
                        ("asiento_original_id", AsientoId),
                        ("asiento_resultante_id", AsientoId),
                        ("numero", "ASI-2026-0002"),
                        ("estado", "APROBADO"),
                        ("revierte_asiento_id", AsientoId),
                        ("cuadra", true),
                        ("total_debe", Dinero(10000L)),
                        ("total_haber", Dinero(10000L))),
                "CuadrarAuxiliares" => CrearCuadre(),
                "CerrarPeriodoContable" => ContratosGrpcPrueba.Crear(
                    "Contabilidad.CerrarPeriodoContableRespuesta",
                    ("exito", true),
                    ("periodo_contable_id", PeriodoId),
                    ("ejercicio_id", EjercicioId),
                    ("anio", 2026),
                    ("mes", 11),
                    ("fecha_corte", "2026-11-30"),
                    ("estado", "CERRADO"),
                    ("cantidad_saldos_congelados", 25),
                    ("siguiente_periodo_contable_id", PeriodoId),
                    ("siguiente_mes", 12),
                    ("huella_respaldo_sha256", "sha256-periodo")),
                "CerrarEjercicio" => ContratosGrpcPrueba.Crear(
                    "Contabilidad.PropuestaCierreEjercicioRespuesta",
                    ("exito", true),
                    ("ejercicio_id", EjercicioId),
                    ("anio", 2026),
                    ("resultado", Dinero(500000L)),
                    ("es_excedente", true),
                    ("pct_reserva_aplicado_millonesimas", 200000L),
                    ("valor_reserva_legal", Dinero(100000L)),
                    ("monto_distribuible", Dinero(400000L)),
                    ("base_reparto", "OPERACIONES")),
                "AprobarCierreEjercicio" => ContratosGrpcPrueba.Crear(
                    "Contabilidad.AprobarCierreEjercicioRespuesta",
                    ("exito", true),
                    ("cierre_id", Guid.CreateVersion7().ToString("D")),
                    ("ejercicio_id", EjercicioId),
                    ("anio", 2026),
                    ("estado_ejercicio", "CERRADO"),
                    ("asiento_cierre_id", AsientoId),
                    ("siguiente_ejercicio_id", EjercicioId),
                    ("siguiente_anio", 2027),
                    ("siguiente_primer_periodo_id", PeriodoId),
                    ("huella_respaldo_sha256", "sha256-ejercicio")),
                "LiquidarRolDePagos" or "AprobarRolDePagos" => ContratosGrpcPrueba.Crear(
                    "Contabilidad.RolDePagosRespuesta",
                    ("exito", true),
                    ("rol_pagos_id", RolPagosId),
                    ("periodo_contable_id", PeriodoId),
                    ("periodo", "2026-12"),
                    ("estado", metodo == "AprobarRolDePagos" ? "APROBADO" : "LIQUIDADO"),
                    ("comprobante", "COMP-ROL-01"),
                    ("numero_asiento", "ASI-ROL-01"),
                    ("total_ingresos", Dinero(200000L)),
                    ("total_descuentos", Dinero(20000L)),
                    ("neto_a_pagar", Dinero(180000L))),
                "RegistrarPresupuesto" or "ReformarPresupuesto" => ContratosGrpcPrueba.Crear(
                    "Contabilidad.PresupuestoRespuesta",
                    ("exito", true),
                    ("ejercicio_id", EjercicioId),
                    ("anio", 2026),
                    ("resolucion_id", ResolucionId),
                    ("total_presupuestado", Dinero(180000L))),
                "ConsultarEjecucionPresupuesto" => CrearEjecucionPresupuesto(),
                "RegistrarNotaDebitoOCredito" => CrearNota(),
                "RegistrarOActualizarEntidadSfn" => ContratosGrpcPrueba.Crear(
                    "Tesoreria.RegistrarOActualizarEntidadSfnRespuesta",
                    ("exito", true),
                    ("entidad", ContratosGrpcPrueba.Crear(
                        "Tesoreria.EntidadSfnContrato",
                        ("entidad_sfn_id", EntidadSfnId),
                        ("persona_id", SocioId),
                        ("tipo", "BANCO"),
                        ("codigo_entidad", "BCO-01")))),
                "RegistrarCuentaInstitucional" => ContratosGrpcPrueba.Crear(
                    "Tesoreria.RegistrarCuentaInstitucionalRespuesta",
                    ("exito", true),
                    ("cuenta", ContratosGrpcPrueba.Crear(
                        "Tesoreria.CuentaInstitucionalContrato",
                        ("cuenta_inst_id", CuentaInstId),
                        ("entidad_sfn_id", EntidadSfnId),
                        ("numero", "2100456789"),
                        ("tipo", "CORRIENTE"),
                        ("firmas_autorizadas", "Gerencia y Contabilidad"),
                        ("cuenta_contable_id", CuentaContableId)))),
                "RegistrarMovimientosBancarios" => ContratosGrpcPrueba.Crear(
                    "Tesoreria.RegistrarMovimientosBancariosRespuesta",
                    ("exito", true),
                    ("lote", ContratosGrpcPrueba.Crear(
                        "Tesoreria.MovimientosBancariosRegistradosContrato",
                        ("cuenta_inst_id", CuentaInstId),
                        ("entidad_sfn_id", EntidadSfnId)))),
                "ConciliarCuentaBancaria" => ContratosGrpcPrueba.Crear(
                    "Tesoreria.ConciliarCuentaBancariaRespuesta",
                    ("exito", true),
                    ("conciliacion", CrearConciliacionContrato())),
                "ConsultarConciliacionBancaria" => ContratosGrpcPrueba.Crear(
                    "Tesoreria.ConsultarConciliacionBancariaRespuesta",
                    ("exito", true),
                    ("conciliacion", CrearConciliacionContrato())),
                "RegistrarInversion" => ContratosGrpcPrueba.Crear(
                    "Tesoreria.RegistrarInversionRespuesta",
                    ("exito", true),
                    ("inversion", CrearInversionContrato())),
                "ConsultarInversion" => ContratosGrpcPrueba.Crear(
                    "Tesoreria.ConsultarInversionRespuesta",
                    ("exito", true),
                    ("inversion", CrearInversionContrato())),
                "RegistrarOrdenPago" => CrearOrdenPago(),
                "RegistrarOrdenIngreso" => ContratosGrpcPrueba.Crear(
                    "Tesoreria.RegistrarOrdenIngresoRespuesta",
                    ("exito", true),
                    ("pendiente_doble_firma", false),
                    ("comprobante", "COMP-OI-01"),
                    ("numero_asiento", "ASI-OI-01"),
                    ("monto", Dinero(15000L)),
                    ("saldo_sistema_turno_resultante", Dinero(515000L))),
                "CalificarCartera" => CrearCalificarCartera(),
                "CalificarOtroActivo" => ContratosGrpcPrueba.Crear(
                    "RiesgoCrediticio.CalificarOtroActivoRespuesta",
                    ("exito", true),
                    ("calificacion", ContratosGrpcPrueba.Crear(
                        "RiesgoCrediticio.CalificacionOtroActivoContrato",
                        ("calificacion_activo_id", Guid.CreateVersion7().ToString("D")),
                        ("periodo_contable_id", PeriodoId),
                        ("tipo_activo", "INVERSION"),
                        ("categoria", "A"),
                        ("provision_requerida", Dinero(1000L)),
                        ("provision_constituida", Dinero(1000L))))),
                "ElaborarInformeCalificacion" or "ConsultarInformeCalificacion" or "AprobarInformeCalificacion" or "PresentarInformeCalificacion" =>
                    ContratosGrpcPrueba.Crear(
                        "RiesgoCrediticio.InformeCalificacionRespuesta",
                        ("exito", true),
                        ("informe", ContratosGrpcPrueba.Crear(
                            "RiesgoCrediticio.InformeCalificacionContrato",
                            ("informe_calificacion_id", InformeCalificacionId),
                            ("periodo_contable_id", PeriodoId),
                            ("fecha_corte", "2026-12-01"),
                            ("estado", metodo == "PresentarInformeCalificacion" ? "PRESENTADO" : "APROBADO"),
                            ("total_ajuste_requerido", Dinero(0L))))),
                "CastigarCredito" => ContratosGrpcPrueba.Crear(
                    "RiesgoCrediticio.CastigarCreditoRespuesta",
                    ("exito", true),
                    ("castigo", ContratosGrpcPrueba.Crear(
                        "RiesgoCrediticio.CastigoCreditoContrato",
                        ("castigo_id", Guid.CreateVersion7().ToString("D")),
                        ("credito_id", CreditoId),
                        ("numero_operacion", "OP-2026-0001"),
                        ("capital", Dinero(100000L)),
                        ("intereses_regularizados", Dinero(5000L)),
                        ("comprobante", "COMP-CAST-01"),
                        ("asiento_id", AsientoId),
                        ("numero_asiento", "ASI-CAST-01"),
                        ("estado_credito_resultante", "CASTIGADO")))),
                "ConsultarReporteContableBasico" => CrearReporteBasico(cuerpo),
                "ConsultarOtroReporteContable" => CrearOtroReporte(cuerpo),
                "ConsultarReporteContable" => CrearReporteComun(vistaPreviaVacia),
                "ExportarReporte" => CrearFragmentoVistaPrevia(),
                "EmitirEstadoFinanciero" or "FirmarEstadoFinanciero" or "ReemplazarEstadoFinanciero" =>
                    ContratosGrpcPrueba.Crear(
                        "Reportes.EstadoFinancieroEmitidoRespuesta",
                        ("exito", true),
                        ("estado_financiero", CrearEstadoFinancieroDatos())),
                "EmitirJuegoEstadosFinancieros" => CrearJuegoEstados(),
                "ListarEmisionesFinancieras" => CrearListarEmisiones(),
                "ListarEstructurasReporte" => CrearListarEstructuras(),
                "ConfigurarEstructuraReporte" => ContratosGrpcPrueba.Crear(
                    "Reportes.ConfigurarEstructuraReporteRespuesta",
                    ("exito", true),
                    ("estructura", ContratosGrpcPrueba.Crear(
                        "Reportes.EstructuraReporteDatos",
                        ("estructura_id", Guid.CreateVersion7().ToString("D")),
                        ("codigo", "C01"),
                        ("version_manual", "2.0"),
                        ("formato", "XML"),
                        ("cantidad_campos", 1),
                        ("cantidad_reglas_cuadre", 1)))),
                "PrepararEstructura" => ContratosGrpcPrueba.Crear(
                    "Reportes.PrepararEstructuraRespuesta",
                    ("exito", true),
                    ("resultado", ContratosGrpcPrueba.Crear(
                        "Reportes.EstructuraPreparadaDatos",
                        ("reporte_emitido_id", ReporteEmitidoId),
                        ("codigo_estructura", "C01"),
                        ("version_manual", "2.0"),
                        ("periodo_contable_id", PeriodoId),
                        ("version", 1),
                        ("estado", "PREPARADO"),
                        ("validado", true),
                        ("nombre_archivo", "C01_202612.xml"),
                        ("contenido_base64", Convert.ToBase64String("<C01 />"u8.ToArray())),
                        ("huella_sha256", "huella-c01")))),
                "RegistrarEnvioEstructura" or "RegistrarAcuseEstructura" => ContratosGrpcPrueba.Crear(
                    "Reportes.EnvioEstructuraRespuesta",
                    ("exito", true),
                    ("resultado", ContratosGrpcPrueba.Crear(
                        "Reportes.EnvioEstructuraDatos",
                        ("reporte_emitido_id", ReporteEmitidoId),
                        ("codigo_estructura", "C01"),
                        ("estado_emision", metodo == "RegistrarAcuseEstructura" ? "ACEPTADO" : "ENVIADO"),
                        ("enviado_utc", "2026-12-02T12:00:00Z"),
                        ("acuse_recibo", "ACUSE-SEPS-2026")))),
                _ => throw new InvalidOperationException($"Método inesperado: {metodo}"),
            };

            return ContratosGrpcPrueba.Enmarcar(respuesta);
        }

        private SICAFIN.Contratos.Contabilidad.ListarAsientosContablesRespuesta CrearListadoAsientos(byte[] cuerpo)
        {
            var solicitud = SICAFIN.Contratos.Contabilidad.ListarAsientosContablesSolicitud.Parser.ParseFrom(cuerpo[5..]);
            var respuesta = new SICAFIN.Contratos.Contabilidad.ListarAsientosContablesRespuesta
            {
                Exito = true,
                Pagina = solicitud.Pagina,
                TotalRegistros = 1,
            };
            respuesta.Filas.Add(new SICAFIN.Contratos.Contabilidad.AsientoContableResumen
            {
                AsientoId = AsientoId,
                Numero = "ASI-2026-0001",
                Fecha = "2026-12-01",
                Tipo = "DIARIO",
                Estado = "BORRADOR",
                TotalDebeCentavos = 10000,
                TotalHaberCentavos = 10000,
            });
            return respuesta;
        }

        private IMessage CrearCuadre()
        {
            var resp = ContratosGrpcPrueba.Crear(
                "Contabilidad.CuadrarAuxiliaresRespuesta",
                ("exito", true),
                ("fecha_corte", "2026-12-01"),
                ("periodo_contable_id", PeriodoId),
                ("integridad_aprobada", true),
                ("auxiliares_cuadrados", true));
            for (var i = 1; i <= 10; i++)
            {
                ContratosGrpcPrueba.Agregar(resp, "partidas", ContratosGrpcPrueba.Crear(
                    "Contabilidad.DiferenciaCuadreAuxiliarResumen",
                    ("auxiliar", $"AUX-{i:D2}"),
                    ("codigo_cuenta", $"11010{i}"),
                    ("nombre_cuenta", $"Cuenta Auxiliar {i}"),
                    ("saldo_auxiliar", Dinero(10000L)),
                    ("saldo_mayor", Dinero(10000L)),
                    ("diferencia", Dinero(0L)),
                    ("cuadra", true),
                    ("fuente_mayor", "MAYOR")));
            }

            return resp;
        }

        private IMessage CrearEjecucionPresupuesto()
        {
            var resp = ContratosGrpcPrueba.Crear(
                "Contabilidad.EjecucionPresupuestoRespuesta",
                ("exito", true),
                ("ejercicio_id", EjercicioId),
                ("anio", 2026),
                ("total_presupuestado", Dinero(180000L)),
                ("total_ejecutado", Dinero(90000L)),
                ("total_variacion", Dinero(90000L)),
                ("porcentaje_ejecucion_total_millonesimas", 500000L));
            ContratosGrpcPrueba.Agregar(resp, "partidas", ContratosGrpcPrueba.Crear(
                "Contabilidad.EjecucionPartidaPresupuestoResumen",
                ("cuenta_contable_id", CuentaContableId),
                ("codigo_cuenta", "510101"),
                ("nombre_cuenta", "Gastos administrativos"),
                ("mes", 1),
                ("presupuestado", Dinero(180000L)),
                ("ejecutado", Dinero(90000L)),
                ("variacion", Dinero(90000L)),
                ("porcentaje_ejecucion_millonesimas", 500000L)));
            return resp;
        }

        private IMessage CrearNota()
        {
            if (!_notaAutorizada)
            {
                _notaAutorizada = true;
                return ContratosGrpcPrueba.Crear(
                    "Contabilidad.RegistrarNotaDebitoOCreditoRespuesta",
                    ("exito", true),
                    ("pendiente_doble_firma", true),
                    ("solicitud_aprobacion_id", SolicitudAprobacionId),
                    ("tipo_nota", "CREDITO"));
            }

            return ContratosGrpcPrueba.Crear(
                "Contabilidad.RegistrarNotaDebitoOCreditoRespuesta",
                ("exito", true),
                ("pendiente_doble_firma", false),
                ("comprobante", "COMP-NOTA-01"),
                ("asiento_id", AsientoId),
                ("numero_asiento", "ASI-NOTA-01"),
                ("cuenta_ahorro_id", Guid.CreateVersion7().ToString("D")),
                ("numero_cuenta", "AHO-0001"),
                ("tipo_nota", "CREDITO"),
                ("fecha_contable", "2026-12-01"),
                ("monto", Dinero(12000L)),
                ("saldo_resultante", Dinero(512000L)));
        }

        private IMessage CrearConciliacionContrato() =>
            ContratosGrpcPrueba.Crear(
                "Tesoreria.ConciliacionBancariaContrato",
                ("conciliacion_id", ConciliacionId),
                ("cuenta_inst_id", CuentaInstId),
                ("periodo", "2026-12"),
                ("saldo_estado_cuenta", Dinero(250000L)),
                ("saldo_libros", Dinero(250000L)),
                ("diferencia", Dinero(0L)),
                ("esta_cuadrada", true));

        private IMessage CrearInversionContrato()
        {
            var inv = ContratosGrpcPrueba.Crear(
                "Tesoreria.InversionContrato",
                ("inversion_id", InversionId),
                ("entidad_sfn_id", EntidadSfnId),
                ("codigo_entidad", "BCO-01"),
                ("tipo", "CDP"),
                ("estado", "VIGENTE"),
                ("monto", Dinero(500000L)),
                ("tasa", ContratosGrpcPrueba.Crear("Comun.Tasa", ("millonesimas", 65000L))),
                ("rendimiento_proyectado", Dinero(32500L)),
                ("comprobante", "COMP-INV-01"));
            for (var i = 1; i <= 12; i++)
            {
                ContratosGrpcPrueba.Agregar(inv, "cronograma", ContratosGrpcPrueba.Crear(
                    "Tesoreria.CuotaCronogramaInversionContrato",
                    ("numero_cuota", i),
                    ("fecha_pago", $"2027-{i:D2}-01"),
                    ("dias_periodo", 30),
                    ("rendimiento_estimado", Dinero(2700L))));
            }

            return inv;
        }

        private IMessage CrearOrdenPago()
        {
            if (!_ordenPagoAutorizada)
            {
                _ordenPagoAutorizada = true;
                return ContratosGrpcPrueba.Crear(
                    "Tesoreria.RegistrarOrdenPagoRespuesta",
                    ("exito", true),
                    ("pendiente_doble_firma", true),
                    ("solicitud_aprobacion_id", SolicitudAprobacionId));
            }

            return ContratosGrpcPrueba.Crear(
                "Tesoreria.RegistrarOrdenPagoRespuesta",
                ("exito", true),
                ("pendiente_doble_firma", false),
                ("comprobante", "COMP-OP-01"),
                ("numero_asiento", "ASI-OP-01"),
                ("monto", Dinero(8000L)),
                ("saldo_sistema_turno_resultante", Dinero(492000L)));
        }

        private IMessage CrearCalificarCartera()
        {
            var cal = ContratosGrpcPrueba.Crear(
                "RiesgoCrediticio.CalificacionCarteraContrato",
                ("fecha_corte", "2026-12-01"),
                ("periodo_contable_id", PeriodoId),
                ("total_creditos_calificados", 15),
                ("saldo_total", Dinero(1200000L)),
                ("provision_requerida_total", Dinero(25000L)),
                ("provision_contabilizada", Dinero(25000L)),
                ("asiento_id", AsientoId),
                ("numero_asiento", "ASI-CAL-01"));
            ContratosGrpcPrueba.Agregar(cal, "resumen_por_categoria", ContratosGrpcPrueba.Crear(
                "RiesgoCrediticio.ResumenCategoriaCarteraContrato",
                ("categoria", "A1"),
                ("cantidad_creditos", 15),
                ("saldo_total", Dinero(1200000L)),
                ("base_provision", Dinero(1200000L)),
                ("provision_requerida", Dinero(25000L)),
                ("provision_constituida", Dinero(25000L))));
            return ContratosGrpcPrueba.Crear(
                "RiesgoCrediticio.CalificarCarteraRespuesta",
                ("exito", true),
                ("calificacion", cal));
        }

        private static IMessage CrearReporteBasico(byte[] cuerpo)
        {
            var req = ContratosGrpcPrueba.LeerSolicitud("Reportes.ConsultarReporteContableBasicoSolicitud", cuerpo);
            var formato = ContratosGrpcPrueba.Campo<string>(req, "formato_exportacion");
            var tabla = ContratosGrpcPrueba.Crear("Reportes.TablaReporteTabular", ("titulo", "Balance General"), ("fecha_corte", "2026-12-01"));
            ContratosGrpcPrueba.Agregar(tabla, "columnas", ContratosGrpcPrueba.Crear("Reportes.ColumnaReporteTabular", ("nombre", "cuenta"), ("etiqueta", "Cuenta")));
            var fila = ContratosGrpcPrueba.Crear("Reportes.FilaReporteTabular");
            ContratosGrpcPrueba.Agregar(fila, "celdas", ContratosGrpcPrueba.Crear("Reportes.CeldaReporteTabular", ("columna", "cuenta"), ("valor", "1101 Caja")));
            ContratosGrpcPrueba.Agregar(tabla, "filas", fila);

            var resp = ContratosGrpcPrueba.Crear(
                "Reportes.ConsultarReporteContableBasicoRespuesta",
                ("exito", true),
                ("cuadra", true),
                ("tabla", tabla));
            if (formato == "PDF")
            {
                ExtensionesContratosReportes.BuscarYAsignarArchivoReporte(resp, "balance.pdf", "application/pdf", "%PDF-1.7"u8.ToArray());
            }

            return resp;
        }

        private static IMessage CrearOtroReporte(byte[] cuerpo)
        {
            var req = ContratosGrpcPrueba.LeerSolicitud("Reportes.ConsultarOtroReporteContableSolicitud", cuerpo);
            var formato = ContratosGrpcPrueba.Campo<string>(req, "formato_exportacion");
            var tabla = ContratosGrpcPrueba.Crear("Reportes.TablaReporteTabular", ("titulo", "Diario General"), ("fecha_corte", "2026-12-01"));
            var resp = ContratosGrpcPrueba.Crear(
                "Reportes.ConsultarOtroReporteContableRespuesta",
                ("exito", true),
                ("tabla", tabla));
            if (formato == "EXCEL")
            {
                ExtensionesContratosReportes.BuscarYAsignarArchivoReporte(resp, "diario.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "PK-xlsx"u8.ToArray());
            }

            return resp;
        }

        private static IMessage CrearReporteComun(bool sinFilas)
        {
            var resp = ContratosGrpcPrueba.Crear(
                "Comun.ConsultaReporteContableRespuesta",
                ("titulo", "Balance de Comprobación"),
                ("fecha_corte", "2026-12-01"));
            ContratosGrpcPrueba.Agregar(resp, "columnas", ContratosGrpcPrueba.Crear("Comun.ColumnaReporteProto", ("nombre", "codigo"), ("etiqueta", "Código")));
            if (sinFilas)
            {
                return resp;
            }

            var fila = ContratosGrpcPrueba.Crear("Comun.FilaReporteProto");
            ContratosGrpcPrueba.Agregar(fila, "celdas", ContratosGrpcPrueba.Crear("Comun.CeldaReporteProto", ("columna", "codigo"), ("valor", "1101")));
            ContratosGrpcPrueba.Agregar(resp, "filas", fila);
            return resp;
        }

        private static IMessage CrearFragmentoVistaPrevia()
        {
            var datos = Encoding.UTF8.GetBytes("%PDF-STREAMING-FASE4");
            var sha = Convert.ToHexStringLower(SHA256.HashData(datos));
            return ContratosGrpcPrueba.Crear(
                "Comun.FragmentoArchivoReporte",
                ("nombre_archivo", "reporte-vista previa.pdf"),
                ("tipo_contenido", "application/pdf"),
                ("huella_sha256", sha),
                ("indice", 0),
                ("es_ultimo", true),
                ("datos", ByteString.CopyFrom(datos)));
        }

        private IMessage CrearEstadoFinancieroDatos() =>
            ContratosGrpcPrueba.Crear(
                "Reportes.EstadoFinancieroEmitidoDatos",
                ("reporte_emitido_id", ReporteEmitidoId),
                ("periodo_contable_id", PeriodoId),
                ("fecha_corte", "2026-12-01"),
                ("tipo_estado", "SITUACION_FINANCIERA"),
                ("version", 1),
                ("estado", "EMITIDO"),
                ("cantidad_lineas", 12));

        private IMessage CrearJuegoEstados()
        {
            var resp = ContratosGrpcPrueba.Crear(
                "Reportes.EmitirJuegoEstadosFinancierosRespuesta",
                ("exito", true),
                ("periodo_contable_id", PeriodoId),
                ("fecha_corte", "2026-12-01"));
            ContratosGrpcPrueba.Agregar(resp, "estados", CrearEstadoFinancieroDatos());
            return resp;
        }

        private IMessage CrearListarEmisiones()
        {
            var resp = ContratosGrpcPrueba.Crear("Reportes.ListarEmisionesFinancierasRespuesta",
                ("exito", true), ("pagina", 1), ("total_registros", 1L));
            ContratosGrpcPrueba.Agregar(resp, "filas", ContratosGrpcPrueba.Crear(
                "Reportes.EmisionFinancieraResumen",
                ("reporte_emitido_id", ReporteEmitidoId),
                ("periodo", "2026-12"),
                ("fecha_corte", "2026-12-01"),
                ("tipo_estado", "SITUACION_FINANCIERA"),
                ("version", 1),
                ("estado", "EMITIDO"),
                ("cantidad_lineas", 12)));
            return resp;
        }

        private static IMessage CrearListarEstructuras()
        {
            var resp = ContratosGrpcPrueba.Crear("Reportes.ListarEstructurasReporteRespuesta", ("exito", true));
            ContratosGrpcPrueba.Agregar(resp, "estructuras", ContratosGrpcPrueba.Crear(
                "Reportes.EstructuraReporteDatos",
                ("estructura_id", Guid.CreateVersion7().ToString("D")),
                ("codigo", "C01"),
                ("version_manual", "2.0"),
                ("formato", "XML"),
                ("aplicabilidad", "TODAS"),
                ("vigente_desde", "2026-01-01"),
                ("cantidad_campos", 10),
                ("cantidad_reglas_cuadre", 2)));
            return resp;
        }

        private static IMessage Dinero(long centavos) =>
            ContratosGrpcPrueba.Crear("Comun.Dinero", ("centavos", centavos));
    }
}

internal static class ExtensionesContratosReportes
{
    public static void BuscarYAsignarArchivoReporte(IMessage respuesta, string nombre, string tipo, byte[] contenido)
    {
        var arch = ContratosGrpcPrueba.Crear(
            "Reportes.ArchivoExportadoReporte",
            ("nombre_archivo", nombre),
            ("tipo_contenido", tipo),
            ("contenido", ByteString.CopyFrom(contenido)),
            ("huella_sha256", Convert.ToHexStringLower(SHA256.HashData(contenido))));
        respuesta.Descriptor.FindFieldByName("archivo")!.Accessor.SetValue(respuesta, arch);
    }
}
