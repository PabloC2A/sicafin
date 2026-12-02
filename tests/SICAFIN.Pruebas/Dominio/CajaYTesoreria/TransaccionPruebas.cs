using SICAFIN.Dominio.CajaYTesoreria;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Pruebas.Dominio.CajaYTesoreria;

[Trait("Historia", "SCRUM-83")]
public sealed class TransaccionPruebas
{
    private static readonly TipoTransaccionDatos TipoDepositoEfectivo = new(
        Guid.CreateVersion7(),
        "DEP_AHO",
        "AHO",
        "I",
        AfectaEfectivo: true,
        PermitidaNorma: true,
        RequiereDobleFirma: false,
        Dinero.Cero);

    private static readonly TipoTransaccionDatos TipoCapitalizacion = new(
        Guid.CreateVersion7(),
        "CAPITALIZACION",
        "AHO",
        "I",
        AfectaEfectivo: false,
        PermitidaNorma: true,
        RequiereDobleFirma: false,
        Dinero.Cero);

    private static AsientoContable CrearAsientoAprobado(DateOnly fecha, long centavos)
    {
        var asiento = AsientoContable.CrearBorrador(
            "ASI-202611-000001",
            Guid.CreateVersion7(),
            fecha,
            TipoAsiento.Diario,
            OrigenAsiento.Automatico,
            "Asiento de prueba",
            AsientoContable.UsuarioSistemaId).Valor;
        Assert.True(asiento.Debitar(Guid.CreateVersion7(), Dinero.DeCentavos(centavos)).EsExito);
        Assert.True(asiento.Acreditar(Guid.CreateVersion7(), Dinero.DeCentavos(centavos)).EsExito);
        Assert.True(asiento.Aprobar(AsientoContable.UsuarioSistemaId).EsExito);
        return asiento;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-1")]
    public void RegistrarYContabilizar_ConAsientoAprobado_VinculaAsientoYGeneraHuellaSha256()
    {
        var fecha = new DateOnly(2026, 11, 26);
        var ahora = new DateTimeOffset(2026, 11, 26, 14, 30, 0, TimeSpan.FromHours(-5));
        var cajeroId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();

        var registro = Transaccion.Registrar(
            TipoDepositoEfectivo,
            "CMP-20261126-000001",
            Dinero.DeDolares(25m),
            fecha,
            ahora,
            cajeroId,
            turnoId: turnoId,
            socioId: socioId,
            documentoSoporte: "DOC-001");

        Assert.True(registro.EsExito);
        var tx = registro.Valor;
        Assert.Equal("V", tx.EstadoCodigo);
        Assert.Equal(TimeSpan.Zero, tx.FechaHoraRealUtc.Offset);
        Assert.Equal(64, tx.HashRegistro.Length);

        var asiento = CrearAsientoAprobado(fecha, 2_500);
        var vinculacion = tx.Contabilizar(asiento);

        Assert.True(vinculacion.EsExito);
        Assert.Equal(asiento.AsientoId, tx.AsientoId);
        Assert.Equal(64, tx.HashRegistro.Length);
        Assert.All(tx.HashRegistro, c => Assert.True(c is (>= '0' and <= '9') or (>= 'a' and <= 'f')));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-1")]
    public void Registrar_OperacionSinEfectivo_PermiteTurnoNulo()
    {
        var registro = Transaccion.Registrar(
            TipoCapitalizacion,
            "CMP-20261126-000002",
            Dinero.DeDolares(10m),
            new DateOnly(2026, 11, 26),
            DateTimeOffset.UtcNow,
            Guid.CreateVersion7(),
            turnoId: null);

        Assert.True(registro.EsExito);
        Assert.Null(registro.Valor.TurnoId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-3")]
    public void Registrar_OperacionEfectivoSinTurno_RechazaConETes012()
    {
        var registro = Transaccion.Registrar(
            TipoDepositoEfectivo,
            "CMP-20261126-000003",
            Dinero.DeDolares(10m),
            new DateOnly(2026, 11, 26),
            DateTimeOffset.UtcNow,
            Guid.CreateVersion7(),
            turnoId: null);

        Assert.True(registro.EsFallo);
        Assert.Equal(CodigosError.Tes012, registro.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-2")]
    public void Registrar_TipoNoPermitidoYSocioConProveedor_Rechazan()
    {
        var tipoProhibido = TipoDepositoEfectivo with { PermitidaNorma = false };
        var noPermitida = Transaccion.Registrar(
            tipoProhibido,
            "CMP-20261126-000004",
            Dinero.DeDolares(10m),
            new DateOnly(2026, 11, 26),
            DateTimeOffset.UtcNow,
            Guid.CreateVersion7(),
            turnoId: Guid.CreateVersion7());

        Assert.True(noPermitida.EsFallo);
        Assert.Equal(CodigosError.Tes010, noPermitida.Error.Codigo);

        var ambosTitulares = Transaccion.Registrar(
            TipoDepositoEfectivo,
            "CMP-20261126-000005",
            Dinero.DeDolares(10m),
            new DateOnly(2026, 11, 26),
            DateTimeOffset.UtcNow,
            Guid.CreateVersion7(),
            turnoId: Guid.CreateVersion7(),
            socioId: Guid.CreateVersion7(),
            proveedorId: Guid.CreateVersion7());

        Assert.True(ambosTitulares.EsFallo);
        Assert.Equal(CodigosError.PersistenciaValidacion, ambosTitulares.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-2")]
    public void Contabilizar_AsientoNoAprobadoValorOFechaDistinta_RechazaConETes005()
    {
        var fecha = new DateOnly(2026, 11, 26);
        var tx = Transaccion.Registrar(
            TipoCapitalizacion,
            "CMP-20261126-000006",
            Dinero.DeDolares(50m),
            fecha,
            DateTimeOffset.UtcNow,
            Guid.CreateVersion7()).Valor;

        var borrador = AsientoContable.CrearBorrador(
            "ASI-202611-000002",
            Guid.CreateVersion7(),
            fecha,
            TipoAsiento.Diario,
            OrigenAsiento.Automatico,
            "Borrador",
            AsientoContable.UsuarioSistemaId).Valor;
        borrador.Debitar(Guid.CreateVersion7(), Dinero.DeDolares(50m));
        borrador.Acreditar(Guid.CreateVersion7(), Dinero.DeDolares(50m));

        Assert.Equal(CodigosError.Tes005, tx.Contabilizar(borrador).Error.Codigo);
        Assert.Equal(CodigosError.Tes005, tx.Contabilizar(CrearAsientoAprobado(fecha, 4_000)).Error.Codigo);
        Assert.Equal(CodigosError.Tes005, tx.Contabilizar(CrearAsientoAprobado(fecha.AddDays(1), 5_000)).Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-2")]
    public void Registrar_OperacionConDobleFirma_ExigeSolicitudYAprobadorDistinto()
    {
        var tipoConUmbral = TipoDepositoEfectivo with
        {
            RequiereDobleFirma = true,
            MontoDobleFirma = Dinero.DeDolares(100m),
        };

        var tipoSiempreDobleFirma = TipoDepositoEfectivo with
        {
            Codigo = "RET_AHO",
            Naturaleza = "E",
            RequiereDobleFirma = true,
            MontoDobleFirma = Dinero.Cero,
        };

        var bajoUmbral = Transaccion.Registrar(
            tipoConUmbral,
            "CMP-20261126-000010",
            Dinero.DeDolares(99.99m),
            new DateOnly(2026, 11, 26),
            DateTimeOffset.UtcNow,
            Guid.CreateVersion7(),
            turnoId: Guid.CreateVersion7());
        Assert.True(bajoUmbral.EsExito);

        var cajeroId = Guid.CreateVersion7();
        var supervisorId = Guid.CreateVersion7();
        var solicitudId = Guid.CreateVersion7();

        var enUmbralSinSolicitud = Transaccion.Registrar(
            tipoConUmbral,
            "CMP-20261126-000011",
            Dinero.DeDolares(100m),
            new DateOnly(2026, 11, 26),
            DateTimeOffset.UtcNow,
            cajeroId,
            turnoId: Guid.CreateVersion7(),
            aprobadoPor: supervisorId,
            solicitudAprobacionId: null);
        Assert.True(enUmbralSinSolicitud.EsFallo);
        Assert.Equal(CodigosError.Tes013, enUmbralSinSolicitud.Error.Codigo);

        var enUmbralSinAprobador = Transaccion.Registrar(
            tipoConUmbral,
            "CMP-20261126-000012",
            Dinero.DeDolares(100m),
            new DateOnly(2026, 11, 26),
            DateTimeOffset.UtcNow,
            cajeroId,
            turnoId: Guid.CreateVersion7(),
            aprobadoPor: null,
            solicitudAprobacionId: solicitudId);
        Assert.True(enUmbralSinAprobador.EsFallo);
        Assert.Equal(CodigosError.Tes013, enUmbralSinAprobador.Error.Codigo);

        var siempreDobleFirmaSinAprobador = Transaccion.Registrar(
            tipoSiempreDobleFirma,
            "CMP-20261126-000013",
            Dinero.DeDolares(10m),
            new DateOnly(2026, 11, 26),
            DateTimeOffset.UtcNow,
            cajeroId,
            turnoId: Guid.CreateVersion7(),
            aprobadoPor: null,
            solicitudAprobacionId: solicitudId);
        Assert.True(siempreDobleFirmaSinAprobador.EsFallo);
        Assert.Equal(CodigosError.Tes013, siempreDobleFirmaSinAprobador.Error.Codigo);

        var autoAprobada = Transaccion.Registrar(
            tipoConUmbral,
            "CMP-20261126-000014",
            Dinero.DeDolares(100m),
            new DateOnly(2026, 11, 26),
            DateTimeOffset.UtcNow,
            cajeroId,
            turnoId: Guid.CreateVersion7(),
            aprobadoPor: cajeroId,
            solicitudAprobacionId: solicitudId);
        Assert.True(autoAprobada.EsFallo);
        Assert.Equal(CodigosError.Tes013, autoAprobada.Error.Codigo);

        var conSolicitudYAprobador = Transaccion.Registrar(
            tipoConUmbral,
            "CMP-20261126-000015",
            Dinero.DeDolares(100m),
            new DateOnly(2026, 11, 26),
            DateTimeOffset.UtcNow,
            cajeroId,
            turnoId: Guid.CreateVersion7(),
            aprobadoPor: supervisorId,
            solicitudAprobacionId: solicitudId);
        Assert.True(conSolicitudYAprobador.EsExito);
        Assert.Equal(cajeroId, conSolicitudYAprobador.Valor.RegistradoPor);
        Assert.Equal(supervisorId, conSolicitudYAprobador.Valor.AprobadoPor);
        Assert.Equal(solicitudId, conSolicitudYAprobador.Valor.SolicitudAprobacionId);

        var sinDobleFirmaAutoAprobada = Transaccion.Registrar(
            TipoDepositoEfectivo,
            "CMP-20261126-000016",
            Dinero.DeDolares(10m),
            new DateOnly(2026, 11, 26),
            DateTimeOffset.UtcNow,
            cajeroId,
            turnoId: Guid.CreateVersion7(),
            aprobadoPor: cajeroId);
        Assert.True(sinDobleFirmaAutoAprobada.EsFallo);
        Assert.Equal(CodigosError.PersistenciaValidacion, sinDobleFirmaAutoAprobada.Error.Codigo);
    }
}
