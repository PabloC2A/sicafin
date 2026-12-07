using SICAFIN.Dominio.CajaYTesoreria;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Pruebas.Dominio.ContabilidadYNomina;

[Trait("Historia", "SCRUM-83")]
public sealed class AsientoContablePruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-1")]
    public void CrearBorradorYAprobarAutomatico_ConPartidaDoble_MantieneHashInmutable()
    {
        var periodoId = Guid.CreateVersion7();
        var creacion = AsientoContable.CrearBorrador(
            "ASI-202611-000001",
            periodoId,
            new DateOnly(2026, 11, 26),
            TipoAsiento.Diario,
            OrigenAsiento.Automatico,
            "Depósito de ahorro",
            AsientoContable.UsuarioSistemaId);

        Assert.True(creacion.EsExito);
        var asiento = creacion.Valor;
        Assert.Equal(EstadoAsiento.Borrador, asiento.Estado);
        Assert.Null(asiento.AprobadoPor);

        Assert.True(asiento.Debitar(Guid.CreateVersion7(), Dinero.DeDolares(100m), referencia: "Caja").EsExito);
        Assert.False(asiento.Cuadra);
        Assert.True(asiento.Acreditar(Guid.CreateVersion7(), Dinero.DeDolares(100m), referencia: "Ahorros").EsExito);
        Assert.True(asiento.Cuadra);

        var hashAntesDeAprobar = asiento.HashRegistro;
        var aprobacion = asiento.Aprobar(AsientoContable.UsuarioSistemaId);

        Assert.True(aprobacion.EsExito);
        Assert.Equal(EstadoAsiento.Aprobado, asiento.Estado);
        Assert.Equal(AsientoContable.UsuarioSistemaId, asiento.AprobadoPor);
        Assert.Equal(hashAntesDeAprobar, asiento.HashRegistro);

        // No se pueden agregar partidas después de aprobar (E-CON-009).
        var lineaTardia = asiento.Debitar(Guid.CreateVersion7(), Dinero.DeDolares(10m));
        Assert.True(lineaTardia.EsFallo);
        Assert.Equal(CodigosError.Con009, lineaTardia.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-3")]
    public void CrearBorradorAutomatico_ConUsuarioHumano_RechazaConECon007()
    {
        var humano = Guid.CreateVersion7();
        var creacion = AsientoContable.CrearBorrador(
            "ASI-202611-000002",
            Guid.CreateVersion7(),
            new DateOnly(2026, 11, 26),
            TipoAsiento.Diario,
            OrigenAsiento.Automatico,
            "Intento humano como automático",
            humano);

        Assert.True(creacion.EsFallo);
        Assert.Equal(CodigosError.Con007, creacion.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-2")]
    public void Aprobar_DescuadradoOManualAutoaprobado_RechazaConCodigoEsperado()
    {
        var descuadrado = AsientoContable.CrearBorrador(
            "ASI-202611-000003",
            Guid.CreateVersion7(),
            new DateOnly(2026, 11, 26),
            TipoAsiento.Diario,
            OrigenAsiento.Automatico,
            "Descuadrado",
            AsientoContable.UsuarioSistemaId).Valor;
        descuadrado.Debitar(Guid.CreateVersion7(), Dinero.DeDolares(20m));
        descuadrado.Acreditar(Guid.CreateVersion7(), Dinero.DeDolares(10m));

        var errorCuadre = descuadrado.Aprobar(AsientoContable.UsuarioSistemaId);
        Assert.True(errorCuadre.EsFallo);
        Assert.Equal(CodigosError.Con005, errorCuadre.Error.Codigo);

        var elaborador = Guid.CreateVersion7();
        var manual = AsientoContable.CrearBorrador(
            "ASI-202611-000004",
            Guid.CreateVersion7(),
            new DateOnly(2026, 11, 26),
            TipoAsiento.Diario,
            OrigenAsiento.Manual,
            "Asiento manual",
            elaborador).Valor;
        manual.Debitar(Guid.CreateVersion7(), Dinero.DeDolares(20m));
        manual.Acreditar(Guid.CreateVersion7(), Dinero.DeDolares(20m));

        var autoaprobado = manual.Aprobar(elaborador);
        Assert.True(autoaprobado.EsFallo);
        Assert.Equal(CodigosError.Con006, autoaprobado.Error.Codigo);
    }

    [Fact]
    [Trait("Historia", "SCRUM-53")]
    [Trait("Criterio", "SCRUM-53/CA-1")]
    [Trait("Criterio", "SCRUM-53/CA-4")]
    public void AprobarManual_ConExcepcionR05YRechazarYRegularizarArqueo_CumpleInvariantes()
    {
        var elaborador = Guid.CreateVersion7();
        var aprobador = Guid.CreateVersion7();
        var asiento = AsientoContable.CrearBorrador(
            "ASI-202611-000101",
            Guid.CreateVersion7(),
            new DateOnly(2026, 11, 26),
            TipoAsiento.Ajuste,
            OrigenAsiento.Manual,
            "Regularización de faltante en caja",
            elaborador).Valor;
        Assert.True(asiento.Debitar(Guid.CreateVersion7(), Dinero.DeDolares(25m)).EsExito);
        Assert.True(asiento.Acreditar(Guid.CreateVersion7(), Dinero.DeDolares(25m)).EsExito);

        // Rechazo mantiene el asiento en borrador (CA-3).
        Assert.True(asiento.Rechazar(aprobador, "   ").EsFallo);
        Assert.True(asiento.Rechazar(aprobador, "Revisar cuenta auxiliar").EsExito);
        Assert.Equal(EstadoAsiento.Borrador, asiento.Estado);

        // Sin segunda persona exige justificación (CA-4 / R-05).
        var sinJustificacion = asiento.Aprobar(elaborador, exigeSegundaPersona: false, justificacionExcepcion: " ");
        Assert.True(sinJustificacion.EsFallo);
        Assert.Equal("E-CON-EXCEPCION-JUSTIFICACION", sinJustificacion.Error.Codigo);

        var conExcepcion = asiento.Aprobar(elaborador, exigeSegundaPersona: false, "Caja unipersonal autorizada por consejo");
        Assert.True(conExcepcion.EsExito);
        Assert.Equal(EstadoAsiento.Aprobado, asiento.Estado);
        Assert.True(asiento.ExcepcionSinSegundaPersona);
        Assert.Equal("Caja unipersonal autorizada por consejo", asiento.JustificacionExcepcion);

        // Regularización de arqueo con diferencia.
        var arqueo = ArqueoCaja.Reconstruir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            TipoArqueo.CierreDiario,
            new DateTimeOffset(2026, 11, 26, 22, 0, 0, TimeSpan.Zero),
            Dinero.DeDolares(100m),
            Dinero.DeDolares(75m),
            Dinero.DeDolares(-25m),
            ResultadoArqueo.Faltante,
            EstadoArqueo.Cerrado,
            elaborador,
            aprobador,
            archivoId: null,
            asientoId: null,
            justificacion: "Faltante detectado en cierre",
            detalles: []);
        Assert.True(arqueo.Regularizar(asiento).EsExito);
        Assert.Equal(asiento.AsientoId, arqueo.AsientoId);
        Assert.True(arqueo.Regularizar(asiento).EsFallo);

        // Validaciones de periodo y cuenta imputable (clase II).
        Assert.Equal(CodigosError.Con008, AsientoContable.ValidarFechaEnPeriodo(new DateOnly(2026, 11, 26), 2026, 11, false).Error.Codigo);
        Assert.Equal(CodigosError.Con017, AsientoContable.ValidarFechaEnPeriodo(new DateOnly(2026, 10, 26), 2026, 11, true).Error.Codigo);
        Assert.Equal(CodigosError.Con014, AsientoContable.ValidarCuentaImputable(false, new DateOnly(2026, 11, 26), new DateOnly(2026, 1, 1), null).Error.Codigo);
        Assert.Equal(CodigosError.Con013, AsientoContable.ValidarCuentaImputable(true, new DateOnly(2025, 12, 31), new DateOnly(2026, 1, 1), null).Error.Codigo);
    }

    [Fact]
    [Trait("Historia", "SCRUM-54")]
    [Trait("Criterio", "SCRUM-54/CA-1")]
    [Trait("Criterio", "SCRUM-54/CA-2")]
    public void AnularBorradorYRevertirAprobadoEnEspejo_CumpleInvariantesYRechazaEstadosInvalidos()
    {
        var elaborador = Guid.CreateVersion7();
        var aprobador = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var cuentaCaja = Guid.CreateVersion7();
        var cuentaGasto = Guid.CreateVersion7();
        var fecha = new DateOnly(2026, 11, 26);

        // 1. Anulación de borrador.
        var borrador = AsientoContable.CrearBorrador(
            "ASI-202611-000201",
            periodoId,
            fecha,
            TipoAsiento.Diario,
            OrigenAsiento.Manual,
            "Asiento en borrador por error de captura",
            elaborador).Valor;
        Assert.True(borrador.Debitar(cuentaGasto, Dinero.DeDolares(50m)).EsExito);
        Assert.True(borrador.Acreditar(cuentaCaja, Dinero.DeDolares(50m)).EsExito);

        // No se puede revertir un borrador (E-CON-003).
        var reversoDeBorrador = borrador.Revertir("ASI-202611-000202", periodoId, fecha, elaborador, "Error");
        Assert.True(reversoDeBorrador.EsFallo);
        Assert.Equal(CodigosError.Con003, reversoDeBorrador.Error.Codigo);

        // Motivo obligatorio al anular.
        Assert.True(borrador.Anular(elaborador, "   ").EsFallo);
        Assert.True(borrador.Anular(elaborador, "Captura duplicada antes de aprobar").EsExito);
        Assert.Equal(EstadoAsiento.Anulado, borrador.Estado);

        // No se puede volver a anular ni aprobar un anulado (E-CON-002).
        Assert.Equal(CodigosError.Con002, borrador.Anular(elaborador, "Segundo intento").Error.Codigo);
        Assert.Equal(CodigosError.Con002, borrador.Aprobar(aprobador).Error.Codigo);

        // 2. Reverso de asiento aprobado en espejo.
        var aprobado = AsientoContable.CrearBorrador(
            "ASI-202611-000203",
            periodoId,
            fecha,
            TipoAsiento.Ajuste,
            OrigenAsiento.Manual,
            "Ajuste contabilizado con cuenta errónea",
            elaborador).Valor;
        Assert.True(aprobado.Debitar(cuentaGasto, Dinero.DeDolares(75m), referencia: "Gasto").EsExito);
        Assert.True(aprobado.Acreditar(cuentaCaja, Dinero.DeDolares(75m), referencia: "Caja").EsExito);
        Assert.True(aprobado.Aprobar(aprobador).EsExito);

        // Un aprobado no se anula (E-CON-002).
        Assert.Equal(CodigosError.Con002, aprobado.Anular(elaborador, "No permitido").Error.Codigo);

        // Reverso en espejo exacto.
        var creacionReverso = aprobado.Revertir(
            "ASI-202611-000204",
            periodoId,
            fecha,
            elaborador,
            "Cuenta auxiliar incorrecta");
        Assert.True(creacionReverso.EsExito);
        var reverso = creacionReverso.Valor;
        Assert.Equal(TipoAsiento.Reverso, reverso.Tipo);
        Assert.Equal(EstadoAsiento.Borrador, reverso.Estado);
        Assert.Equal(aprobado.AsientoId, reverso.RevierteAsientoId);
        Assert.Equal("Cuenta auxiliar incorrecta", reverso.MotivoReverso);
        Assert.True(reverso.Cuadra);
        Assert.Equal(aprobado.TotalHaber, reverso.TotalDebe);
        Assert.Equal(aprobado.TotalDebe, reverso.TotalHaber);
        Assert.True(reverso.ValidarEspejoDe(aprobado).EsExito);

        // Aprobación del reverso requiere segunda persona cuando está activa.
        Assert.Equal(CodigosError.Con006, reverso.Aprobar(elaborador).Error.Codigo);
        Assert.True(reverso.Aprobar(aprobador).EsExito);
        Assert.Equal(EstadoAsiento.Aprobado, reverso.Estado);

        // Validación espejo rechaza un reverso que no invierte las partidas del original (E-CON-004).
        var reversoAlterado = AsientoContable.CrearBorrador(
            "ASI-202611-000205",
            periodoId,
            fecha,
            TipoAsiento.Reverso,
            OrigenAsiento.Manual,
            "Reverso alterado",
            elaborador,
            revierteAsientoId: aprobado.AsientoId,
            motivoReverso: "Prueba espejo").Valor;
        Assert.True(reversoAlterado.Debitar(cuentaGasto, Dinero.DeDolares(75m)).EsExito);
        Assert.True(reversoAlterado.Acreditar(cuentaCaja, Dinero.DeDolares(75m)).EsExito);
        var espejoInvalido = reversoAlterado.ValidarEspejoDe(aprobado);
        Assert.True(espejoInvalido.EsFallo);
        Assert.Equal(CodigosError.Con004, espejoInvalido.Error.Codigo);
    }
}
