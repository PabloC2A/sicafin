using SICAFIN.Aplicacion.ControlAcceso;

namespace SICAFIN.Pruebas.ControlAcceso;

[Trait("Categoria", "Aplicacion")]
[Trait("Historia", "U-00")]
public sealed class EvaluadorCapacidadesSesionPruebas
{
    [Fact]
    public void Calcular_RolPersonalizadoDeCaja_RecibeSusPermisosSinCambiosEnEscritorio()
    {
        var capacidades = EvaluadorCapacidadesSesion.Calcular(
            ["OPERADOR_PERSONALIZADO_CAJA"],
            [
                "d1.abrir_turno",
                "d5.recibir_solicitud_de_credito",
                "d12.definir_producto_de_ahorro",
                "d14.seguir_plan_de_accion",
            ]);

        Assert.Contains("d1.abrir_turno", capacidades);
        Assert.Contains("d5.recibir_solicitud_de_credito", capacidades);
        Assert.Contains("d12.definir_producto_de_ahorro", capacidades);
        Assert.DoesNotContain("d14.seguir_plan_de_accion", capacidades);
        Assert.DoesNotContain(EvaluadorCapacidadesSesion.AuditoriaInterna, capacidades);
    }

    [Fact]
    public void Calcular_AuditorExclusivo_SoloRecibeAuditoriaYLecturaNuncaEscritura()
    {
        var capacidades = EvaluadorCapacidadesSesion.Calcular(
            ["AUDITOR"],
            [
                "d1.depositar_ahorro",
                "d11.analizar_alerta",
                "d12.configurar_canales_de_pago",
                "d10.consultar_reportes_contables_basicos",
                "d10.emitir_estados_financieros",
                "d14.seguir_plan_de_accion",
            ]);

        Assert.Contains(EvaluadorCapacidadesSesion.AuditoriaInterna, capacidades);
        Assert.Contains("d14.seguir_plan_de_accion", capacidades);
        Assert.Contains(EvaluadorCapacidadesSesion.CobranzaLectura, capacidades);
        Assert.Contains(EvaluadorCapacidadesSesion.EstructurasReporteLectura, capacidades);
        Assert.Contains("d10.consultar_reportes_contables_basicos", capacidades);
        Assert.Contains(EvaluadorCapacidadesSesion.ParaLectura("d11.analizar_alerta"), capacidades);
        Assert.Contains(EvaluadorCapacidadesSesion.ParaLectura("d12.configurar_canales_de_pago"), capacidades);

        Assert.DoesNotContain("d1.depositar_ahorro", capacidades);
        Assert.DoesNotContain("d11.analizar_alerta", capacidades);
        Assert.DoesNotContain("d12.configurar_canales_de_pago", capacidades);
        Assert.DoesNotContain("d10.emitir_estados_financieros", capacidades);
    }

    [Fact]
    public void Calcular_AuditorCombinadoConRolOperativo_BloqueaEscrituraYAuditoriaExclusiva()
    {
        var capacidades = EvaluadorCapacidadesSesion.Calcular(
            ["ADMINISTRADOR_SISTEMA", "AUDITOR"],
            [
                "d13.configurar_cajas_y_tipos_de_transaccion",
                "d14.seguir_plan_de_accion",
                "d15.sellar_bitacora",
            ]);

        Assert.DoesNotContain(EvaluadorCapacidadesSesion.AuditoriaInterna, capacidades);
        Assert.DoesNotContain(EvaluadorCapacidadesSesion.InstitucionVer, capacidades);
        Assert.DoesNotContain("d13.configurar_cajas_y_tipos_de_transaccion", capacidades);
        Assert.DoesNotContain("d14.seguir_plan_de_accion", capacidades);
        Assert.DoesNotContain("d15.sellar_bitacora", capacidades);
    }

    [Fact]
    public void Calcular_RolesInstitucionalesBase_RespetanLimitesDeSegregacionYCapacidadesDerivadas()
    {
        var admin = EvaluadorCapacidadesSesion.Calcular(
            ["ADMINISTRADOR_SISTEMA"],
            ["d11.mantener_listas_factores_y_senales_de_alerta", "d13.configurar_cajas_y_tipos_de_transaccion"]);
        Assert.Contains(EvaluadorCapacidadesSesion.InstitucionVer, admin);
        Assert.Contains(EvaluadorCapacidadesSesion.UsuariosVer, admin);
        Assert.Contains(EvaluadorCapacidadesSesion.RolesVer, admin);
        Assert.Contains(EvaluadorCapacidadesSesion.SuplenciaCerrar, admin);
        Assert.Contains("d13.configurar_cajas_y_tipos_de_transaccion", admin);
        Assert.DoesNotContain("d11.mantener_listas_factores_y_senales_de_alerta", admin);
        Assert.DoesNotContain(EvaluadorCapacidadesSesion.SuplenciaRegistrar, admin);

        var representante = EvaluadorCapacidadesSesion.Calcular(["REPRESENTANTE_LEGAL"], []);
        Assert.Contains(EvaluadorCapacidadesSesion.SuplenciaRegistrar, representante);
        Assert.Contains(EvaluadorCapacidadesSesion.SuplenciaCerrar, representante);

        var cajero = EvaluadorCapacidadesSesion.Calcular(["CAJERO"], ["d3.liquidar_haberes"]);
        Assert.Contains(EvaluadorCapacidadesSesion.LiquidarHaberesPagar, cajero);
        Assert.DoesNotContain(EvaluadorCapacidadesSesion.LiquidarHaberesCalcular, cajero);

        var secretario = EvaluadorCapacidadesSesion.Calcular(["SECRETARIO"], ["d3.liquidar_haberes"]);
        Assert.Contains(EvaluadorCapacidadesSesion.LiquidarHaberesPagar, secretario);
        Assert.Contains(EvaluadorCapacidadesSesion.LiquidarHaberesCalcular, secretario);
    }
}
