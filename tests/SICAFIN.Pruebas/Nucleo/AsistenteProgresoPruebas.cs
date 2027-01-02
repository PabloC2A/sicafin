using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
public sealed class AsistenteProgresoPruebas : IDisposable
{
    private const string Principal = "principal";
    private readonly DirectoryInfo _directorio = Directory.CreateTempSubdirectory("sicafin-guias-");
    private readonly Guid _usuario = Guid.CreateVersion7();

    [Fact]
    public void Progreso_PersisteSoloParaElUsuarioYOlvidaElEstadoAlCerrarSesion()
    {
        var servicio = NuevoServicio();
        servicio.CambiarUsuario(_usuario);
        servicio.Sugerencias = true;
        servicio.Visitar(Principal, 0);
        servicio.Visitar(Principal, 2, finalizado: true);
        servicio.Visitar(Principal, 0);

        var recargado = NuevoServicio();
        recargado.CambiarUsuario(_usuario);
        var estado = recargado.Obtener(Principal);
        Assert.Equal([0, 2], estado.Visitados.Order());
        Assert.Equal(0, estado.UltimoPaso);
        Assert.True(estado.Finalizado);
        Assert.True(recargado.Sugerencias);

        var otroUsuario = Guid.CreateVersion7();
        recargado.CambiarUsuario(otroUsuario);
        ComprobarVacio(recargado);
        recargado.Visitar(Principal, 4);
        recargado.CambiarUsuario(null);
        ComprobarVacio(recargado);
        recargado.Visitar(Principal, 7);
        recargado.Sugerencias = true;
        ComprobarVacio(recargado);

        recargado.CambiarUsuario(otroUsuario);
        Assert.Equal(4, recargado.Obtener(Principal).UltimoPaso);
        recargado.CambiarUsuario(_usuario);
        Assert.Equal(0, recargado.Obtener(Principal).UltimoPaso);
        recargado.Reiniciar(Principal);
        recargado.CambiarUsuario(otroUsuario);
        recargado.CambiarUsuario(_usuario);
        Assert.Empty(recargado.Obtener(Principal).Visitados);
        Assert.True(recargado.Sugerencias);
        Assert.Equal(
            new[] { $"{_usuario:N}.json", $"{otroUsuario:N}.json" }.Order(StringComparer.Ordinal),
            _directorio.GetFiles().Select(archivo => archivo.Name).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("{ no es JSON")]
    [InlineData("""{"Sugerencias":true,"Guias":{"principal":{"Visitados":[0],"UltimoPaso":1,"Finalizado":true}}}""")]
    [InlineData("""{"Sugerencias":true,"Guias":{"principal":{"Visitados":[0,0],"UltimoPaso":0,"Finalizado":true}}}""")]
    [InlineData("""{"Sugerencias":true,"Guias":{"principal":{"Visitados":[-1],"UltimoPaso":-1,"Finalizado":true}}}""")]
    public void Progreso_DescartaUnArchivoInvalidoSinImpedirUnaEscrituraPosterior(string contenido)
    {
        File.WriteAllText(RutaUsuario(), contenido);
        var servicio = NuevoServicio();
        servicio.CambiarUsuario(_usuario);
        ComprobarVacio(servicio);

        servicio.Visitar(Principal, 3);
        var recargado = NuevoServicio();
        recargado.CambiarUsuario(_usuario);
        Assert.Equal(3, recargado.Obtener(Principal).UltimoPaso);
    }

    [Fact]
    public void Progreso_DescartaArchivosQueSuperanLosLimites()
    {
        var documentos = new[]
        {
            new string(' ', 256 * 1024),
            DocumentoConGrupos(Enumerable.Range(0, 129).Select(i => $"\"grupo-{i}\":{{\"Visitados\":[0],\"UltimoPaso\":0,\"Finalizado\":true}}")),
            DocumentoConGrupos([$"\"principal\":{{\"Visitados\":[{string.Join(',', Enumerable.Repeat(0, 513))}],\"UltimoPaso\":0,\"Finalizado\":true}}"]),
        };

        foreach (var documento in documentos)
        {
            File.WriteAllText(RutaUsuario(), documento);
            var servicio = NuevoServicio();
            servicio.CambiarUsuario(_usuario);
            ComprobarVacio(servicio);
        }
    }

    [Fact]
    public void Progreso_ConservaElAvanceDuranteLaSesionSiNoPuedeEscribir()
    {
        var archivo = Path.Combine(_directorio.FullName, "archivo-en-lugar-de-directorio");
        File.WriteAllText(archivo, "intacto");
        var servicio = new ServicioProgresoGuias(archivo);
        servicio.CambiarUsuario(_usuario);
        servicio.Visitar(Principal, 0);
        servicio.Sugerencias = true;

        Assert.Equal(0, servicio.Obtener(Principal).UltimoPaso);
        Assert.True(servicio.Sugerencias);
        Assert.Equal("intacto", File.ReadAllText(archivo));
    }

    [Fact]
    public void Catalogo_FallaCerradoYUsaCapacidadesEfectivasParaModulosYPasos()
    {
        using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
        using var planContable = new PantallaContabilidadViewModel(canal);
        using var cajas = new PantallaCajasViewModel(canal);
        using var turnos = new PantallaTurnosCajaViewModel(canal);
        using var reportes = new PantallaReportesContablesViewModel(canal);
        using var baja = new PantallaBajaSocioViewModel(canal);
        IPantalla[] pantallas = [planContable, cajas, turnos, reportes, baja];

        Assert.Empty(GuiasEscritorio.CrearGrupos(pantallas, null));
        var contexto = Sesion([
            ContextoSesionCliente.CapacidadLectura(CatalogoPermisos.MantenerPlanDeCuentasYMatrizContable),
            CatalogoPermisos.ConsultarReportesContablesBasicos,
            .. baja.Permisos]);
        var grupos = GuiasEscritorio.CrearGrupos(pantallas, contexto);

        var recorrido = Assert.Single(grupos, grupo => grupo.Id == Principal);
        Assert.Equal(
            ["BotonInicioBarraLateral", "MenuContabilidad", "MenuReportes", "AbrirBusquedaGlobal", "MenuMiCuenta", "AlternarMenuLateral"],
            recorrido.Pasos.Select(paso => paso.Ancla));
        Assert.Equal(
            [typeof(PantallaContabilidadViewModel), typeof(PantallaReportesContablesViewModel)],
            grupos.Where(grupo => grupo.Id != Principal).SelectMany(grupo => grupo.Pasos)
                .Select(paso => paso.TipoPantalla).Distinct());

        var gruposCaja = GuiasEscritorio.CrearGrupos(pantallas,
            Sesion(CatalogoPermisos.ConfigurarCajasYTiposDeTransaccion, CatalogoPermisos.AbrirTurno));
        var prepararCaja = Assert.Single(gruposCaja, grupo => grupo.Id == GuiasEscritorio.IdRecorridoCaja);
        Assert.Equal([typeof(PantallaCajasViewModel), typeof(PantallaTurnosCajaViewModel)],
            prepararCaja.Pasos.Select(paso => paso.TipoPantalla).Distinct());
        Assert.DoesNotContain(GuiasEscritorio.CrearGrupos(pantallas, Sesion(CatalogoPermisos.AbrirTurno)),
            grupo => grupo.Id == GuiasEscritorio.IdRecorridoCaja);
    }

    private ContextoSesionCliente Sesion(params string[] capacidades) =>
        new(new ResultadoInicioSesionCliente(Guid.CreateVersion7(), _usuario, "operador.guias",
            "sesion-sintetica", [], [], capacidades));

    private ServicioProgresoGuias NuevoServicio() => new(_directorio.FullName);

    private string RutaUsuario() => Path.Combine(_directorio.FullName, $"{_usuario:N}.json");

    private static string DocumentoConGrupos(IEnumerable<string> grupos) =>
        $"{{\"Sugerencias\":true,\"Guias\":{{{string.Join(',', grupos)}}}}}";

    private static void ComprobarVacio(ServicioProgresoGuias servicio)
    {
        var estado = servicio.Obtener(Principal);
        Assert.Empty(estado.Visitados);
        Assert.Equal(-1, estado.UltimoPaso);
        Assert.False(estado.Finalizado);
        Assert.False(servicio.Sugerencias);
    }

    public void Dispose() => _directorio.Delete(recursive: true);
}
