using System.Globalization;
using Grpc.Core;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D8;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D8;
using SICAFIN.Servicio.Modulos.Comun;
using ErrorContrato = SICAFIN.Contratos.Comun.Error;
using TipoErrorContrato = SICAFIN.Contratos.Comun.TipoError;

namespace SICAFIN.Servicio.Modulos.D8;

public sealed partial class ContabilidadYCierreGrpc
{
    private static readonly string[] RolesConsultaContable =
        ["CONTADOR", "ADMINISTRADOR_SISTEMA", "AUDITOR"];

    private static readonly string[] PermisosConsultaPlanCuentas =
    [
        ServicioMantenerPlanDeCuentasYMatrizContable.PermisoMantenerPlanDeCuentas,
        "d10.consultar_reportes_contables_basicos",
        "d10.consultar_otros_reportes_contables",
        "d10.emitir_estados_financieros",
    ];

    private static readonly string[] PermisosConsultaMatrizContable =
    [
        ServicioMantenerPlanDeCuentasYMatrizContable.PermisoMantenerPlanDeCuentas,
    ];

    /// <summary>Consulta las cuentas del plan único contable con filtros opcionales de texto, vigencia y movimiento.</summary>
    public override async Task<ConsultarPlanCuentasRespuesta> ConsultarPlanCuentas(
        ConsultarPlanCuentasSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (ejecutorConsultas is not null)
        {
            var autorizacion = await ejecutorConsultas.AutorizarParaServicioAsync(
                EjecutorConsultaAutorizada.PoliticaAlgunoDe(
                    "No cuenta con autorización vigente para consultar el plan de cuentas.",
                    RolesConsultaContable,
                    PermisosConsultaPlanCuentas),
                context.CancellationToken).ConfigureAwait(false);
            if (autorizacion.EsFallo)
            {
                return new ConsultarPlanCuentasRespuesta
                {
                    Exito = false,
                    Error = new ErrorContrato
                    {
                        Codigo = autorizacion.Error!.Codigo,
                        Mensaje = autorizacion.Error.Mensaje,
                        Tipo = autorizacion.Error.EsTecnico ? TipoErrorContrato.Tecnico : TipoErrorContrato.Funcional,
                    },
                };
            }
        }

        var ejecutor = ConsultasGrpcComun.ResolverConsultas(consultas, context);
        if (ejecutor is null)
        {
            return new ConsultarPlanCuentasRespuesta { Exito = true };
        }

        var filtro = ConsultasGrpcComun.NormalizarFiltroLike(request.FiltroTexto);
        var fechaHoy = DateOnly.FromDateTime(ConsultasGrpcComun.ResolverReloj(context).GetUtcNow().UtcDateTime);
        var filas = await ejecutor.Consultar<FilaPlanCuenta>(
            """
            SELECT pc.cuenta_contable_id AS CuentaContableId,
                   pc.codigo AS Codigo,
                   pc.nombre AS Nombre,
                   pc.nivel AS Nivel,
                   pc.padre_id AS PadreId,
                   COALESCE(padre.codigo, '') AS CodigoPadre,
                   pc.naturaleza AS Naturaleza,
                   pc.movimiento AS Movimiento,
                   pc.reportable_seps AS ReportableSeps,
                   pc.usada_por_caja AS UsadaPorCaja,
                   pc.vigente_desde AS VigenteDesde,
                   COALESCE(pc.vigente_hasta, '') AS VigenteHasta
            FROM con_plan_cuenta pc
            LEFT JOIN con_plan_cuenta padre ON padre.cuenta_contable_id = pc.padre_id
            WHERE (@patron IS NULL OR pc.codigo LIKE @patron ESCAPE '\' OR pc.nombre LIKE @patron ESCAPE '\')
              AND (@soloVigentes = 0 OR (
                    pc.vigente_desde <= COALESCE((SELECT fecha_negocio FROM reg_fecha_operativa WHERE estado IN ('ABIERTA', 'EN_CIERRE') ORDER BY fecha_negocio DESC LIMIT 1), @fechaHoy)
                    AND (pc.vigente_hasta IS NULL OR pc.vigente_hasta >= COALESCE((SELECT fecha_negocio FROM reg_fecha_operativa WHERE estado IN ('ABIERTA', 'EN_CIERRE') ORDER BY fecha_negocio DESC LIMIT 1), @fechaHoy))))
              AND (@soloMovimiento = 0 OR pc.movimiento = 1)
            ORDER BY pc.codigo ASC, pc.vigente_desde DESC
            LIMIT @limite;
            """,
            new
            {
                patron = filtro,
                soloVigentes = request.SoloVigentes ? 1 : 0,
                soloMovimiento = request.SoloMovimiento ? 1 : 0,
                fechaHoy,
                limite = ConsultasGrpcComun.LimiteConsultaFilas,
            },
            context.CancellationToken).ConfigureAwait(false);

        var respuesta = new ConsultarPlanCuentasRespuesta { Exito = true };
        respuesta.Cuentas.AddRange(filas.Select(f => new PlanCuentaResumen
        {
            CuentaContableId = f.CuentaContableId.ToString("D"),
            Codigo = f.Codigo,
            Nombre = f.Nombre,
            Nivel = f.Nivel,
            PadreId = f.PadreId?.ToString("D") ?? string.Empty,
            CodigoPadre = f.CodigoPadre,
            Naturaleza = f.Naturaleza,
            Movimiento = f.Movimiento,
            ReportableSeps = f.ReportableSeps,
            UsadaPorCaja = f.UsadaPorCaja,
            VigenteDesde = f.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            VigenteHasta = f.VigenteHasta,
        }));
        return respuesta;
    }

    /// <summary>Consulta las reglas de la matriz contable y el catálogo de tipos de transacción vigentes.</summary>
    public override async Task<ConsultarMatrizContableRespuesta> ConsultarMatrizContable(
        ConsultarMatrizContableSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (ejecutorConsultas is not null)
        {
            var autorizacion = await ejecutorConsultas.AutorizarParaServicioAsync(
                EjecutorConsultaAutorizada.PoliticaAlgunoDe(
                    "No cuenta con autorización vigente para consultar la matriz contable.",
                    RolesConsultaContable,
                    PermisosConsultaMatrizContable),
                context.CancellationToken).ConfigureAwait(false);
            if (autorizacion.EsFallo)
            {
                return new ConsultarMatrizContableRespuesta
                {
                    Exito = false,
                    Error = new ErrorContrato
                    {
                        Codigo = autorizacion.Error!.Codigo,
                        Mensaje = autorizacion.Error.Mensaje,
                        Tipo = autorizacion.Error.EsTecnico ? TipoErrorContrato.Tecnico : TipoErrorContrato.Funcional,
                    },
                };
            }
        }

        DateOnly? vigenteDesdeMinima = null;
        if (!string.IsNullOrWhiteSpace(request.VigenteDesdeMinima))
        {
            if (!Fecha(request.VigenteDesdeMinima.Trim(), out var fechaMinima))
            {
                return new ConsultarMatrizContableRespuesta
                {
                    Exito = false,
                    Error = new ErrorContrato
                    {
                        Codigo = "E-CON-SOLICITUD",
                        Mensaje = "La fecha mínima de vigencia debe usar el formato yyyy-MM-dd.",
                        Tipo = TipoErrorContrato.Funcional,
                    },
                };
            }

            vigenteDesdeMinima = fechaMinima;
        }

        var modulo = string.IsNullOrWhiteSpace(request.Modulo) ? null : request.Modulo.Trim().ToUpperInvariant();
        if (modulo is not null && modulo is not ("AHO" or "CRE" or "PER" or "TES" or "CON"))
        {
            return new ConsultarMatrizContableRespuesta
            {
                Exito = false,
                Error = new ErrorContrato
                {
                    Codigo = "E-CON-SOLICITUD",
                    Mensaje = "El módulo filtrado debe corresponder a AHO, CRE, PER, TES o CON.",
                    Tipo = TipoErrorContrato.Funcional,
                },
            };
        }

        var ejecutor = ConsultasGrpcComun.ResolverConsultas(consultas, context);
        if (ejecutor is null)
        {
            return new ConsultarMatrizContableRespuesta { Exito = true };
        }

        var patron = ConsultasGrpcComun.NormalizarFiltroLike(request.FiltroTexto);

        var reglas = await ejecutor.Consultar<FilaMatrizContable>(
            """
            SELECT m.matriz_id AS MatrizId,
                   m.tipo_id AS TipoId,
                   t.codigo AS TipoCodigo,
                   t.modulo AS TipoModulo,
                   t.naturaleza AS TipoNaturaleza,
                   COALESCE(m.componente, '') AS Componente,
                   m.producto_id AS ProductoId,
                   COALESCE(p.codigo, '') AS ProductoCodigo,
                   COALESCE(p.nombre, '') AS ProductoNombre,
                   m.segmento_id AS SegmentoId,
                   COALESCE(s.codigo, '') AS SegmentoCodigo,
                   COALESCE(s.nombre, '') AS SegmentoNombre,
                   COALESCE(m.estado_cartera, '') AS EstadoCartera,
                   m.cuenta_debe_id AS CuentaDebeId,
                   cd.codigo AS CuentaDebeCodigo,
                   cd.nombre AS CuentaDebeNombre,
                   m.cuenta_haber_id AS CuentaHaberId,
                   ch.codigo AS CuentaHaberCodigo,
                   ch.nombre AS CuentaHaberNombre,
                   m.vigente_desde AS VigenteDesde,
                   m.registrado_en AS RegistradoEnUtc
            FROM con_matriz_contable m
            JOIN tes_tipo_transaccion t ON t.tipo_id = m.tipo_id
            JOIN con_plan_cuenta cd ON cd.cuenta_contable_id = m.cuenta_debe_id
            JOIN con_plan_cuenta ch ON ch.cuenta_contable_id = m.cuenta_haber_id
            LEFT JOIN cmp_producto_financiero p ON p.producto_id = m.producto_id
            LEFT JOIN cre_segmento_credito s ON s.segmento_id = m.segmento_id
            WHERE (@modulo IS NULL OR t.modulo = @modulo)
              AND (@vigenteDesdeMinima IS NULL OR m.vigente_desde >= @vigenteDesdeMinima)
              AND (@patron IS NULL
                   OR t.codigo LIKE @patron ESCAPE '\'
                   OR COALESCE(m.componente, '') LIKE @patron ESCAPE '\'
                   OR COALESCE(p.codigo, '') LIKE @patron ESCAPE '\'
                   OR COALESCE(p.nombre, '') LIKE @patron ESCAPE '\'
                   OR COALESCE(s.codigo, '') LIKE @patron ESCAPE '\'
                   OR COALESCE(s.nombre, '') LIKE @patron ESCAPE '\'
                   OR COALESCE(m.estado_cartera, '') LIKE @patron ESCAPE '\'
                   OR cd.codigo LIKE @patron ESCAPE '\'
                   OR cd.nombre LIKE @patron ESCAPE '\'
                   OR ch.codigo LIKE @patron ESCAPE '\'
                   OR ch.nombre LIKE @patron ESCAPE '\')
            ORDER BY t.modulo ASC, t.codigo ASC, m.vigente_desde DESC
            LIMIT @limite;
            """,
            new
            {
                modulo,
                vigenteDesdeMinima,
                patron,
                limite = ConsultasGrpcComun.LimiteConsultaFilas,
            },
            context.CancellationToken).ConfigureAwait(false);

        var tipos = await ejecutor.Consultar<FilaTipoTransaccion>(
            """
            SELECT tipo_id AS TipoId,
                   codigo AS Codigo,
                   modulo AS Modulo,
                   naturaleza AS Naturaleza,
                   afecta_efectivo AS AfectaEfectivo,
                   permitida_norma AS PermitidaNorma,
                   requiere_doble_firma AS RequiereDobleFirma,
                   monto_doble_firma AS MontoDobleFirmaCentavos
            FROM tes_tipo_transaccion
            WHERE (@modulo IS NULL OR modulo = @modulo)
              AND (@patron IS NULL OR codigo LIKE @patron ESCAPE '\' OR modulo LIKE @patron ESCAPE '\')
            ORDER BY modulo ASC, codigo ASC
            LIMIT @limite;
            """,
            new
            {
                modulo,
                patron,
                limite = ConsultasGrpcComun.LimiteConsultaFilas,
            },
            context.CancellationToken).ConfigureAwait(false);

        var respuesta = new ConsultarMatrizContableRespuesta { Exito = true };
        respuesta.Reglas.AddRange(reglas.Select(r => new MatrizContableResumen
        {
            MatrizId = r.MatrizId.ToString("D"),
            TipoId = r.TipoId.ToString("D"),
            TipoCodigo = r.TipoCodigo,
            TipoModulo = r.TipoModulo,
            TipoNaturaleza = r.TipoNaturaleza,
            Componente = r.Componente,
            ProductoId = r.ProductoId?.ToString("D") ?? string.Empty,
            ProductoCodigo = r.ProductoCodigo,
            ProductoNombre = r.ProductoNombre,
            SegmentoId = r.SegmentoId?.ToString("D") ?? string.Empty,
            SegmentoCodigo = r.SegmentoCodigo,
            SegmentoNombre = r.SegmentoNombre,
            EstadoCartera = r.EstadoCartera,
            CuentaDebeId = r.CuentaDebeId.ToString("D"),
            CuentaDebeCodigo = r.CuentaDebeCodigo,
            CuentaDebeNombre = r.CuentaDebeNombre,
            CuentaHaberId = r.CuentaHaberId.ToString("D"),
            CuentaHaberCodigo = r.CuentaHaberCodigo,
            CuentaHaberNombre = r.CuentaHaberNombre,
            VigenteDesde = r.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            RegistradoEnUtc = r.RegistradoEnUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
        }));
        respuesta.TiposTransaccion.AddRange(tipos.Select(t => new TipoTransaccionContableResumen
        {
            TipoId = t.TipoId.ToString("D"),
            Codigo = t.Codigo,
            Modulo = t.Modulo,
            Naturaleza = t.Naturaleza,
            AfectaEfectivo = t.AfectaEfectivo,
            PermitidaNorma = t.PermitidaNorma,
            RequiereDobleFirma = t.RequiereDobleFirma,
            MontoDobleFirma = new Dinero { Centavos = t.MontoDobleFirmaCentavos },
        }));
        return respuesta;
    }

    private sealed class FilaPlanCuenta
    {
        public Guid CuentaContableId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Nombre { get; init; } = string.Empty;
        public int Nivel { get; init; }
        public Guid? PadreId { get; init; }
        public string CodigoPadre { get; init; } = string.Empty;
        public string Naturaleza { get; init; } = string.Empty;
        public bool Movimiento { get; init; }
        public bool ReportableSeps { get; init; }
        public bool UsadaPorCaja { get; init; }
        public DateOnly VigenteDesde { get; init; }
        public string VigenteHasta { get; init; } = string.Empty;
    }

    private sealed class FilaMatrizContable
    {
        public Guid MatrizId { get; init; }
        public Guid TipoId { get; init; }
        public string TipoCodigo { get; init; } = string.Empty;
        public string TipoModulo { get; init; } = string.Empty;
        public string TipoNaturaleza { get; init; } = string.Empty;
        public string Componente { get; init; } = string.Empty;
        public Guid? ProductoId { get; init; }
        public string ProductoCodigo { get; init; } = string.Empty;
        public string ProductoNombre { get; init; } = string.Empty;
        public Guid? SegmentoId { get; init; }
        public string SegmentoCodigo { get; init; } = string.Empty;
        public string SegmentoNombre { get; init; } = string.Empty;
        public string EstadoCartera { get; init; } = string.Empty;
        public Guid CuentaDebeId { get; init; }
        public string CuentaDebeCodigo { get; init; } = string.Empty;
        public string CuentaDebeNombre { get; init; } = string.Empty;
        public Guid CuentaHaberId { get; init; }
        public string CuentaHaberCodigo { get; init; } = string.Empty;
        public string CuentaHaberNombre { get; init; } = string.Empty;
        public DateOnly VigenteDesde { get; init; }
        public DateTimeOffset RegistradoEnUtc { get; init; }
    }

    private sealed class FilaTipoTransaccion
    {
        public Guid TipoId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Modulo { get; init; } = string.Empty;
        public string Naturaleza { get; init; } = string.Empty;
        public bool AfectaEfectivo { get; init; }
        public bool PermitidaNorma { get; init; }
        public bool RequiereDobleFirma { get; init; }
        public long MontoDobleFirmaCentavos { get; init; }
    }
}
