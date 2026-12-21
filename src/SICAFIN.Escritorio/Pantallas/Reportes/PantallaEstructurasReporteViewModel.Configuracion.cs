using System.Globalization;
using System.Security.Cryptography;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaEstructurasReporteViewModel
{
    [RelayCommand]
    private void AgregarCampoEstructura()
    {
        if (!FormatosOperativos.TryParseEntero(OrdenCampoTexto, 1, 500, out var orden)
            || string.IsNullOrWhiteSpace(NombreCampo)
            || string.IsNullOrWhiteSpace(DominioCampo)
            || !FormatosOperativos.TryParseEntero(LongitudCampoTexto, 1, 10_000, out var longitud)
            || string.IsNullOrWhiteSpace(OrigenCampo)
            || !FormatosOperativos.TryParseUuidOpcional(CatalogoCampoId, out var catalogoId))
        {
            PublicarAviso(TipoNotificacion.Error, "Complete orden, nombre, dominio, longitud, origen y identificador opcional de catálogo.");
            return;
        }

        CamposEntrada.Add(new FilaCampoEstructuraEntrada(
            orden,
            NombreCampo.Trim(),
            DominioCampo.Trim(),
            longitud,
            CampoObligatorio,
            OrigenCampo.Trim(),
            catalogoId));
        OrdenCampoTexto = (orden + 1).ToString(CultureInfo.InvariantCulture);
        NombreCampo = DominioCampo = OrigenCampo = CatalogoCampoId = string.Empty;
        CatalogoCampoSeleccionado = CatalogosDisponibles.FirstOrDefault();
    }

    [RelayCommand]
    private void QuitarCampoEstructura()
    {
        if (CampoSeleccionado is { } campo)
        {
            CamposEntrada.Remove(campo);
            CampoSeleccionado = null;
        }
    }

    [RelayCommand]
    private void AgregarReglaCuadre()
    {
        if (string.IsNullOrWhiteSpace(DescripcionRegla)
            || !FormatosOperativos.TryParseUuid(CuentaReglaId, out var cuentaId)
            || string.IsNullOrWhiteSpace(FiltroRegla)
            || !FormatosOperativos.TryParseCentavos(ToleranciaReglaTexto, out var toleranciaCentavos, permitirCero: true))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese descripción, cuenta contable, filtro obligatorio y tolerancia válida en USD.");
            return;
        }

        ReglasEntrada.Add(new FilaReglaCuadreEntrada(
            DescripcionRegla.Trim(),
            cuentaId.ToString("D"),
            FiltroRegla.Trim(),
            toleranciaCentavos,
            FormatosOperativos.FormatearDolares(toleranciaCentavos))
        {
            CuentaVisible = CuentaReglaSeleccionada?.CuentaContableId == cuentaId.ToString("D")
                ? CuentaReglaSeleccionada.Etiqueta : FilaValorReglaEntrada.ReferenciaCorta(cuentaId.ToString("D"))
        });
        DescripcionRegla = CuentaReglaId = FiltroRegla = string.Empty;
        CuentaReglaSeleccionada = CuentasContablesDisponibles.FirstOrDefault();
        ToleranciaReglaTexto = "0.00";
    }

    [RelayCommand]
    private void QuitarReglaCuadre()
    {
        if (ReglaSeleccionada is { } regla)
        {
            ReglasEntrada.Remove(regla);
            ReglaSeleccionada = null;
        }
    }

    [RelayCommand]
    private async Task ConfigurarEstructuraAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeConfigurar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(EnteId, out var enteId)
            || string.IsNullOrWhiteSpace(CodigoEstructuraConfig)
            || string.IsNullOrWhiteSpace(VersionManual)
            || string.IsNullOrWhiteSpace(PatronNombre)
            || string.IsNullOrWhiteSpace(Aplicabilidad)
            || !FormatosEstructura.Contains(FormatoEstructura)
            || !FormatosOperativos.TryParseFechaIso(VigenteDesde, out var desde)
            || !FormatosOperativos.TryParseFechaIsoOpcional(VigenteHasta, out var hasta)
            || !FormatosOperativos.TryParseUuidOpcional(RequiereEstructuraId, out var reqId)
            || !FormatosOperativos.TryParseUuidOpcional(CerrarEstructuraAnteriorId, out var cerrarId)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaCierreAnterior, out var fechaCierre))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique ente, código, versión, patrón, aplicabilidad, fechas y identificadores opcionales.");
            return;
        }

        var solicitud = new ConfigurarEstructuraReporteSolicitud
        {
            EnteId = enteId.ToString("D"),
            Codigo = CodigoEstructuraConfig.Trim(),
            VersionManual = VersionManual.Trim(),
            Formato = FormatoEstructura,
            PatronNombre = PatronNombre.Trim(),
            Aplicabilidad = Aplicabilidad.Trim(),
            VigenteDesde = desde,
            VigenteHasta = hasta,
            RequiereEstructuraId = reqId,
            CerrarEstructuraAnteriorId = cerrarId,
            FechaCierreAnterior = fechaCierre,
        };
        solicitud.Campos.AddRange(CamposEntrada.Select(static c => new CampoEstructuraSolicitud
        {
            Orden = c.Orden,
            Nombre = c.Nombre,
            Dominio = c.Dominio,
            Longitud = c.Longitud,
            Obligatorio = c.Obligatorio,
            Origen = c.Origen,
            CatalogoId = c.CatalogoId,
        }));
        solicitud.ReglasCuadre.AddRange(ReglasEntrada.Select(static r => new ReglaCuadreSolicitud
        {
            Descripcion = r.Descripcion,
            CuentaContableId = r.CuentaContableId,
            Filtro = r.Filtro,
            ToleranciaCentavos = r.ToleranciaCentavos,
        }));

        await EjecutarEscrituraAsync(
            "D10.ConfigurarEstructuraReporte",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioReportesEIndicadores.ServicioReportesEIndicadoresClient>()
                    .ConfigurarEstructuraReporteAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Estructura is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo configurar la estructura." },
            r =>
            {
                var e = r.Estructura!;
                CodigoEstructuraPreparar = e.Codigo;
                ResumenConfiguracion = $"Estructura {e.Codigo} v{e.VersionManual} · Campos: {e.CantidadCampos} · Reglas: {e.CantidadReglasCuadre}";
                PublicarAviso(TipoNotificacion.Exito, $"Estructura {e.Codigo} configurada.");
            },
            ct);
    }

}
