using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.GestionDocumental;


namespace SICAFIN.Pruebas.Dominio.CajaYTesoreria;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-48")]
public sealed class ArqueoCajaPruebas
{
    private static readonly DateOnly FechaOperativa = new(2026, 11, 26);
    private static readonly DateTimeOffset AhoraUtc = new(2026, 11, 26, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Criterio", "SCRUM-48/CA-4")]
    public void Contar_EjemploNormativoSac2020_CalculaFisicoYDiferenciaFaltanteExacta()
    {
        var cajeroId = Guid.CreateVersion7();
        var turno = CrearTurnoAbierto(cajeroId, 41_000L);
        var arqueo = ArqueoCaja.Crear(TipoArqueo.CierreDiario, turno, AhoraUtc, cajeroId).Valor;

        Assert.True(arqueo.Contar(Dinero.DeCentavos(10_000L), 3).EsExito);
        Assert.True(arqueo.Contar(Dinero.DeCentavos(2_000L), 5).EsExito);
        Assert.True(arqueo.Contar(Dinero.DeCentavos(100L), 7).EsExito);

        Assert.Equal(Dinero.DeCentavos(40_700L), arqueo.TotalFisico);
        Assert.Equal(Dinero.DeCentavos(-300L), arqueo.Diferencia);
        Assert.Equal(ResultadoArqueo.Faltante, arqueo.Resultado);
        Assert.True(arqueo.PendienteRegularizar);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-48/CA-2")]
    public void Cerrar_ExigeTestigoSinTestigoOMismoCajeroOSinJustificacion_RechazaConCodigoFuncional()
    {
        var cajeroId = Guid.CreateVersion7();
        var testigoId = Guid.CreateVersion7();
        var turno = CrearTurnoAbierto(cajeroId, 41_000L);
        var arqueo = ArqueoCaja.Crear(TipoArqueo.CierreDiario, turno, AhoraUtc, cajeroId).Valor;
        Assert.True(arqueo.Contar(Dinero.DeCentavos(10_000L), 4).EsExito);
        Assert.True(arqueo.Contar(Dinero.DeCentavos(100L), 7).EsExito);

        var sinTestigo = arqueo.Cerrar((Guid?)null, "Faltante justificado", exigeTestigo: true);
        Assert.True(sinTestigo.EsFallo);
        Assert.Equal("E-TES-007", sinTestigo.Error.Codigo);

        var mismoCajero = arqueo.Cerrar(cajeroId, "Faltante justificado", exigeTestigo: true);
        Assert.True(mismoCajero.EsFallo);
        Assert.Equal("E-TES-011", mismoCajero.Error.Codigo);

        var sinJustificacion = arqueo.Cerrar(testigoId, "   ", exigeTestigo: true);
        Assert.True(sinJustificacion.EsFallo);
        Assert.Equal("E-TES-ARQUEO-JUSTIFICACION-REQUERIDA", sinJustificacion.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-48/CA-3")]
    public void Cerrar_CajaNoExigeTestigo_CierraYMarcaExcepcionR05()
    {
        var cajeroId = Guid.CreateVersion7();
        var turno = CrearTurnoAbierto(cajeroId, 10_000L);
        var arqueo = ArqueoCaja.Crear(TipoArqueo.CierreDiario, turno, AhoraUtc, cajeroId).Valor;
        Assert.True(arqueo.Contar(Dinero.DeCentavos(10_000L), 1).EsExito);

        var cierre = arqueo.Cerrar((Guid?)null, "Cierre sin supervisor en agencia rural.", exigeTestigo: false);

        Assert.True(cierre.EsExito);
        Assert.Equal(EstadoArqueo.Cerrado, arqueo.Estado);
        Assert.Null(arqueo.TestigoId);
        Assert.True(arqueo.ExcepcionSinTestigo);
        Assert.Equal("Cierre sin supervisor en agencia rural.", arqueo.JustificacionExcepcionSinTestigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-48/CA-1")]
    public void CerrarTurno_RequiereArqueoCerradoConActaAdjunta()
    {
        var cajeroId = Guid.CreateVersion7();
        var testigoId = Guid.CreateVersion7();
        var turno = CrearTurnoAbierto(cajeroId, 10_000L);
        var arqueo = ArqueoCaja.Crear(TipoArqueo.CierreDiario, turno, AhoraUtc, cajeroId).Valor;
        Assert.True(arqueo.Contar(Dinero.DeCentavos(10_000L), 1).EsExito);
        Assert.True(arqueo.Cerrar(testigoId, null, exigeTestigo: true).EsExito);

        var sinActa = turno.Cerrar(arqueo);
        Assert.True(sinActa.EsFallo);
        Assert.Equal("E-TES-ARQUEO-NO-CERRADO", sinActa.Error.Codigo);

        var acta = ArchivoDigital.RegistrarActa(
            Guid.CreateVersion7(),
            "acta-arqueo.pdf",
            ClasificacionArchivo.Interna,
            "%PDF-1.7 acta firmada"u8,
            AhoraUtc,
            cajeroId,
            Guid.CreateVersion7()).Valor;
        Assert.True(arqueo.AdjuntarActa(acta).EsExito);

        var cierreTurno = turno.Cerrar(arqueo);
        Assert.True(cierreTurno.EsExito);
        Assert.Equal(EstadoTurno.Cerrado, turno.Estado);
    }

    private static TurnoCaja CrearTurnoAbierto(Guid cajeroId, long saldoSistemaCentavos) =>
        TurnoCaja.Reconstruir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            cajeroId,
            FechaOperativa,
            Dinero.DeCentavos(saldoSistemaCentavos),
            Dinero.DeCentavos(saldoSistemaCentavos),
            EstadoTurno.Abierto);
}
