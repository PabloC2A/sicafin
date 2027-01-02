using System.Net.Http;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Contabilidad;

[Trait("Categoria", "Escritorio")]
public sealed class ContabilidadYNominaFase8Pruebas
{
    [Fact]
    public Task Contabilidad_AbreCajonesYTraduceModuloYComponente() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            using var vm = new PantallaContabilidadViewModel(canal);
            vm.CambiarUsuario(Guid.CreateVersion7());

            Assert.Equal(8, vm.PaginadorPlanCuentas.TamanoPagina);
            Assert.Equal(8, vm.PaginadorMatrizContable.TamanoPagina);
            Assert.Equal(8, vm.PaginadorConceptosSesion.TamanoPagina);

            var fila = new FilaPlanCuentaTabla(
                Guid.CreateVersion7().ToString("D"),
                "1101",
                "Fondos disponibles",
                2,
                "1",
                "Deudora",
                "Desde 01/01/2026",
                false,
                true);
            vm.UsarCuentaComoPadreFilaCommand.Execute(fila);
            Assert.Equal("1101", vm.Cuenta.CodigoPadre);
            Assert.IsType<PanelFormularioCuentaContable>(vm.ModeloFormularioFlotante);
            Assert.True(vm.FormularioFlotanteEsLateral);

            vm.CerrarFormularioFlotanteCommand.Execute(null);
            vm.AbrirFormularioMatrizCommand.Execute(null);
            Assert.IsType<PanelFormularioMatrizContable>(vm.ModeloFormularioFlotante);
            Assert.True(vm.FormularioFlotanteEsLateral);

            var reglaSinEstado = new FilaMatrizContableTabla(
                Guid.CreateVersion7().ToString("D"), "DEP_AHO", "Ahorro", "Capital", "110105 · Caja", "210105 · Ahorro", "—", "2026-01-01");
            Assert.False(reglaSinEstado.TieneEstadoCartera);
            return Task.CompletedTask;
        });

    [Fact]
    public Task AsientosContables_AbreDrawerYModalesYFiltraEnVivo() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            using var vm = new PantallaAsientosContablesViewModel(canal);
            vm.CambiarUsuario(Guid.CreateVersion7());
            vm.AplicarSesion(new ConstructorSesionEscritorio()
                .ConCapacidades(CatalogoPermisos.RegistrarAsientoManual, CatalogoPermisos.CorregirAsiento)
                .ConstruirContextoSesion());

            vm.AbrirFormularioAsientoCommand.Execute(null);
            Assert.IsType<FormularioAsientoManual>(vm.ModeloFormularioFlotante);
            Assert.True(vm.FormularioFlotanteEsLateral);

            var fila = new FilaAsientoSesionTabla(
                Guid.CreateVersion7().ToString("D"), "AS-101", "2026-11-27", "DIARIO", "PENDIENTE", "$ 10.00", "$ 10.00");
            vm.AbrirRevisionAsientoCommand.Execute(fila);
            Assert.IsType<FormularioRevisarAsiento>(vm.ModeloFormularioFlotante);
            Assert.False(vm.FormularioFlotanteEsLateral);
            Assert.Equal(fila.AsientoId, vm.AsientoRevisionId);

            vm.AbrirReversoAsientoCommand.Execute(fila);
            Assert.IsType<FormularioReversoAsiento>(vm.ModeloFormularioFlotante);
            Assert.Equal(fila.AsientoId, vm.AsientoReversoId);
            return Task.CompletedTask;
        });

    [Fact]
    public void CierresContables_EtiquetaBaseRepartoYOcultaUuidDeSocio()
    {
        Assert.Equal("Ahorro promedio", EtiquetaBaseRepartoConverter.Instancia.Convert("AHORRO_PROMEDIO", typeof(string), null, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal("Intereses pagados", EtiquetaBaseRepartoConverter.Instancia.Convert("INTERESES_PAGADOS", typeof(string), null, System.Globalization.CultureInfo.InvariantCulture));

        var fila = new FilaExcedenteSocioTabla(1, Guid.CreateVersion7().ToString("D"), "$ 100.00", "$ 10.00");
        Assert.Equal("Socio #1", fila.ReferenciaVisible);
        Assert.DoesNotContain("Ref.", fila.ReferenciaVisible, StringComparison.Ordinal);
    }

    [Fact]
    public Task Nomina_CierraModalAntesDeAbrirConfirmacion() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            using var vm = new PantallaNominaViewModel(canal);
            vm.CambiarUsuario(Guid.CreateVersion7());
            vm.AplicarSesion(new ConstructorSesionEscritorio()
                .ConCapacidades(CatalogoPermisos.LiquidarRolDePagos)
                .ConstruirContextoSesion());

            vm.AbrirLiquidarRolCommand.Execute(null);
            Assert.IsType<FormularioLiquidarRolPagos>(vm.ModeloFormularioFlotante);
            Assert.True(vm.FormularioFlotanteEsLateral);

            var rol = new FilaRolSesionTabla(
                Guid.CreateVersion7().ToString("D"), "2026-11", "LIQUIDADO", "$ 1,000.00", "$ 100.00", "$ 900.00");
            Assert.Equal("Liquidado", rol.EstadoVisible);

            vm.AbrirAprobarRolCommand.Execute(rol);
            Assert.IsType<FormularioAprobarRolPagos>(vm.ModeloFormularioFlotante);
            Assert.Equal(rol.RolPagosId, vm.RolPagosAprobarId);

            vm.AprobarRolDePagosCommand.Execute(null);
            Assert.Null(vm.ModeloFormularioFlotante);
            Assert.True(vm.MostrarConfirmacion);
            return Task.CompletedTask;
        });

    [Fact]
    public Task Presupuesto_AbreDrawerYModalConPartidaPrecargada() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            using var vm = new PantallaPresupuestoViewModel(canal);
            vm.CambiarUsuario(Guid.CreateVersion7());

            vm.AbrirRegistrarPresupuestoCommand.Execute(null);
            Assert.IsType<FormularioRegistrarPresupuesto>(vm.ModeloFormularioFlotante);
            Assert.True(vm.FormularioFlotanteEsLateral);

            var cuentaId = Guid.CreateVersion7().ToString("D");
            var partida = new FilaEjecucionPresupuestoTabla(cuentaId, "5101", "Sueldos", 6, "$ 500.00", "$ 400.00", "$ 100.00", "80.00 %");
            vm.AbrirReformaPartidaCommand.Execute(partida);
            Assert.IsType<FormularioReformarPresupuesto>(vm.ModeloFormularioFlotante);
            Assert.False(vm.FormularioFlotanteEsLateral);
            Assert.Equal(cuentaId, vm.CuentaReformaId);
            Assert.Equal("6", vm.MesReformaTexto);
            return Task.CompletedTask;
        });
}
