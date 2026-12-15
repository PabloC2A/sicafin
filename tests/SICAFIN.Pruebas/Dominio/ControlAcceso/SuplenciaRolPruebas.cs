using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;

namespace SICAFIN.Pruebas.Dominio.ControlAcceso;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-32")]
public sealed class SuplenciaRolPruebas
{
    private static readonly Guid UsuarioRepLegalId = Guid.CreateVersion7();

    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-7")]
    public void Registrar_RepLegalVigenteAsumiendoOcSinResolucion_NaceVigente()
    {
        var desde = new DateOnly(2026, 3, 2); // Lunes
        var hasta = new DateOnly(2026, 3, 13); // Viernes (10 días hábiles)

        var resultado = SuplenciaRol.Registrar(
            Guid.CreateVersion7(),
            UsuarioRepLegalId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            resolucionOrganoControlId: null,
            desde,
            hasta,
            "Ausencia temporal del Oficial de Cumplimiento titular",
            registradoPor: UsuarioRepLegalId,
            CrearAsignacionesRepLegal(new DateOnly(2026, 1, 1), null),
            suplenciasExistentes: [],
            plazoMaximoDiasTermino: 30);

        Assert.True(resultado.EsExito);
        Assert.Equal(EstadoSuplenciaRol.Vigente, resultado.Valor.Estado);
        Assert.Null(resultado.Valor.ResolucionOrganoControlId);
        Assert.Null(resultado.Valor.CerradoPor);
        Assert.Null(resultado.Valor.FechaCierre);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Criterio", "SCRUM-32/CA-10")]
    public void Registrar_ParDeRolesNoAutorizado_RechazaConEAud017(bool titularDistintoDeRepLegal)
    {
        var titular = titularDistintoDeRepLegal ? Rol.AuditorId : Rol.RepresentanteLegalId;
        var suplido = titularDistintoDeRepLegal ? Rol.OficialCumplimientoId : Rol.AuditorId;

        var resultado = SuplenciaRol.Registrar(
            Guid.CreateVersion7(),
            UsuarioRepLegalId,
            titular,
            suplido,
            null,
            new DateOnly(2026, 3, 2),
            new DateOnly(2026, 3, 6),
            "Intento no autorizado",
            UsuarioRepLegalId,
            CrearAsignacionesRepLegal(new DateOnly(2026, 1, 1), null),
            [],
            30);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-AUD-017", resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-13")]
    public void Registrar_PorUsuarioDistintoAlRepresentanteLegal_RechazaConEAud017()
    {
        var adminId = Guid.CreateVersion7();

        var resultado = SuplenciaRol.Registrar(
            Guid.CreateVersion7(),
            UsuarioRepLegalId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            null,
            new DateOnly(2026, 3, 2),
            new DateOnly(2026, 3, 6),
            "Registro delegado rechazado",
            registradoPor: adminId,
            CrearAsignacionesRepLegal(new DateOnly(2026, 1, 1), null),
            [],
            30);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-AUD-017", resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-11")]
    public void ContarDiasHabilesYRegistrar_DescuentaFinesDeSemanaYFeriadosVigentesEnDiasLaborables()
    {
        var desde = new DateOnly(2026, 11, 2); // Lunes
        var hasta = new DateOnly(2026, 12, 15); // 32 días calendario lunes..viernes sin feriados = 32 hábiles

        // Sin feriados: del 2026-11-02 al 2026-12-15 hay 32 días laborables (> 30) -> rechaza
        Assert.Equal(32, SuplenciaRol.ContarDiasHabiles(desde, hasta));
        Assert.Throws<ArgumentOutOfRangeException>(() => SuplenciaRol.ContarDiasHabiles(hasta, desde));
        Assert.Throws<ArgumentOutOfRangeException>(() => SuplenciaRol.ContarDiasHabiles(default, hasta));

        // Con 2 feriados entre semana (2 y 3 de noviembre) + 1 sábado feriado que no descuenta dos veces: quedan 30 hábiles
        DateOnly[] feriados =
        [
            new DateOnly(2026, 11, 2),
            new DateOnly(2026, 11, 3),
            new DateOnly(2026, 11, 7), // Sábado: no descuenta sobre días laborables
        ];
        Assert.Equal(30, SuplenciaRol.ContarDiasHabiles(desde, hasta, feriados));

        var sinFeriados = SuplenciaRol.Registrar(
            Guid.CreateVersion7(),
            UsuarioRepLegalId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            null,
            desde,
            hasta,
            "Suplencia con exceso sin feriados",
            UsuarioRepLegalId,
            CrearAsignacionesRepLegal(new DateOnly(2026, 1, 1), null),
            [],
            30,
            feriadosVigentes: []);
        Assert.True(sinFeriados.EsFallo);
        Assert.Equal("E-AUD-018", sinFeriados.Error.Codigo);

        var conFeriados = SuplenciaRol.Registrar(
            Guid.CreateVersion7(),
            UsuarioRepLegalId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            null,
            desde,
            hasta,
            "Suplencia exacta dentro de 30 días término",
            UsuarioRepLegalId,
            CrearAsignacionesRepLegal(new DateOnly(2026, 1, 1), null),
            [],
            30,
            feriados);
        Assert.True(conFeriados.EsExito);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-12")]
    public void Registrar_RespetaParametroMasEstrictoYRechazaTopeMayorA30()
    {
        var desde = new DateOnly(2026, 3, 2);
        var hasta11Habiles = new DateOnly(2026, 3, 16); // 11 días hábiles

        var excedeParametro10 = SuplenciaRol.Registrar(
            Guid.CreateVersion7(),
            UsuarioRepLegalId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            null,
            desde,
            hasta11Habiles,
            "Parametro institucional reducido a 10",
            UsuarioRepLegalId,
            CrearAsignacionesRepLegal(new DateOnly(2026, 1, 1), null),
            [],
            plazoMaximoDiasTermino: 10);
        Assert.True(excedeParametro10.EsFallo);
        Assert.Equal("E-AUD-018", excedeParametro10.Error.Codigo);

        var parametroIlegal31 = SuplenciaRol.Registrar(
            Guid.CreateVersion7(),
            UsuarioRepLegalId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            null,
            desde,
            new DateOnly(2026, 3, 6),
            "Tope ilegal mayor a 30",
            UsuarioRepLegalId,
            CrearAsignacionesRepLegal(new DateOnly(2026, 1, 1), null),
            [],
            plazoMaximoDiasTermino: 31);
        Assert.True(parametroIlegal31.EsFallo);
        Assert.Equal("E-REG-007", parametroIlegal31.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-8")]
    public void PermiteAsignacionTemporal_ExigeHastaNoNulaYContenidoEstricto()
    {
        var suplencia = SuplenciaRol.Registrar(
            Guid.CreateVersion7(),
            UsuarioRepLegalId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            null,
            new DateOnly(2026, 3, 5),
            new DateOnly(2026, 3, 18),
            "Rango aprobado",
            UsuarioRepLegalId,
            CrearAsignacionesRepLegal(new DateOnly(2026, 1, 1), null),
            [],
            30).Valor;

        Assert.True(suplencia.PermiteAsignacionTemporal(
            UsuarioRepLegalId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            new DateOnly(2026, 3, 6),
            new DateOnly(2026, 3, 18)));

        Assert.False(suplencia.PermiteAsignacionTemporal(
            UsuarioRepLegalId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            new DateOnly(2026, 3, 6),
            hasta: null));

        Assert.False(suplencia.PermiteAsignacionTemporal(
            UsuarioRepLegalId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            new DateOnly(2026, 3, 4),
            new DateOnly(2026, 3, 18)));

        Assert.False(suplencia.PermiteAsignacionTemporal(
            UsuarioRepLegalId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            new DateOnly(2026, 3, 5),
            new DateOnly(2026, 3, 19)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Criterio", "SCRUM-32/CA-9")]
    public void FinalizarYRevocar_CumpleES24YRechazaCierreInvalidoORepetido(bool finalizar)
    {
        var suplencia = SuplenciaRol.Registrar(
            Guid.CreateVersion7(),
            UsuarioRepLegalId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            null,
            new DateOnly(2026, 3, 10),
            new DateOnly(2026, 3, 20),
            "Suplencia cerrable",
            UsuarioRepLegalId,
            CrearAsignacionesRepLegal(new DateOnly(2026, 1, 1), null),
            [],
            30).Valor;

        var fechaAnterior = finalizar
            ? suplencia.Finalizar(UsuarioRepLegalId, new DateOnly(2026, 3, 9))
            : suplencia.Revocar(UsuarioRepLegalId, new DateOnly(2026, 3, 9));
        Assert.True(fechaAnterior.EsFallo);
        Assert.Equal("E-AUD-016", fechaAnterior.Error.Codigo);

        var ok = finalizar
            ? suplencia.Finalizar(UsuarioRepLegalId, new DateOnly(2026, 3, 15))
            : suplencia.Revocar(UsuarioRepLegalId, new DateOnly(2026, 3, 15));
        Assert.True(ok.EsExito);
        Assert.Equal(finalizar ? EstadoSuplenciaRol.Finalizada : EstadoSuplenciaRol.Revocada, suplencia.Estado);
        Assert.Equal(new DateOnly(2026, 3, 15), suplencia.FechaCierre);

        var segundoCierre = suplencia.Revocar(UsuarioRepLegalId, new DateOnly(2026, 3, 16));
        Assert.True(segundoCierre.EsFallo);
        Assert.Equal("E-AUD-016", segundoCierre.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-32/CA-7")]
    public void Registrar_SolapamientoOVigenciaInsuficienteRepLegal_Rechaza()
    {
        var existente = SuplenciaRol.Registrar(
            Guid.CreateVersion7(),
            UsuarioRepLegalId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            null,
            new DateOnly(2026, 3, 2),
            new DateOnly(2026, 3, 10),
            "Suplencia previa",
            UsuarioRepLegalId,
            CrearAsignacionesRepLegal(new DateOnly(2026, 1, 1), null),
            [],
            30).Valor;

        var solapada = SuplenciaRol.Registrar(
            Guid.CreateVersion7(),
            UsuarioRepLegalId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            null,
            new DateOnly(2026, 3, 10),
            new DateOnly(2026, 3, 16),
            "Solapada",
            UsuarioRepLegalId,
            CrearAsignacionesRepLegal(new DateOnly(2026, 1, 1), null),
            [existente],
            30);
        Assert.True(solapada.EsFallo);
        Assert.Equal("E-DAT-006", solapada.Error.Codigo);

        var repLegalVenceAntes = SuplenciaRol.Registrar(
            Guid.CreateVersion7(),
            UsuarioRepLegalId,
            Rol.RepresentanteLegalId,
            Rol.OficialCumplimientoId,
            null,
            new DateOnly(2026, 4, 1),
            new DateOnly(2026, 4, 10),
            "Mandato insuficiente",
            UsuarioRepLegalId,
            CrearAsignacionesRepLegal(new DateOnly(2026, 1, 1), new DateOnly(2026, 4, 5)),
            [],
            30);
        Assert.True(repLegalVenceAntes.EsFallo);
        Assert.Equal("E-AUD-017", repLegalVenceAntes.Error.Codigo);
    }

    private static IReadOnlyCollection<AsignacionRolUsuario> CrearAsignacionesRepLegal(
        DateOnly desde,
        DateOnly? hasta) =>
        [new AsignacionRolUsuario(Rol.RepresentanteLegalId, desde, hasta, Usuario.UsuarioSistemaId)];
}
