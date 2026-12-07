using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Pruebas.Dominio.PersonasSociosYOrganos;

[Trait("Categoria", "Unitaria")]
[Trait("Historia", "SCRUM-109")]
public sealed class EmpleadoPruebas
{
    private static readonly DateTimeOffset AhoraUtc = new(2026, 11, 26, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Criterio", "SCRUM-109/CA-1")]
    public void Registrar_PersonaNaturalValida_CreaEmpleadoActivoConSueldoEnCentavos()
    {
        var persona = CrearPersonaNatural();
        var res = Empleado.Registrar(
            Guid.CreateVersion7(),
            persona,
            "  Contador General  ",
            Dinero.DeCentavos(95000),
            afiliadoIess: true,
            new DateOnly(2026, 11, 26));

        Assert.True(res.EsExito, res.EsFallo ? res.Error.Mensaje : string.Empty);
        var empleado = res.Valor;
        Assert.Equal(persona.PersonaId, empleado.PersonaId);
        Assert.Equal("Contador General", empleado.Cargo);
        Assert.Equal(95000L, empleado.SueldoMensual.Centavos);
        Assert.True(empleado.AfiliadoIess);
        Assert.Equal(new DateOnly(2026, 11, 26), empleado.FechaIngreso);
        Assert.Null(empleado.FechaSalida);
        Assert.True(empleado.EstaActivo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-109/CA-1")]
    public void Registrar_PersonaJuridicaOCamposInvalidos_RechazaConErrorFuncional()
    {
        var juridica = CrearPersonaJuridica();
        var resJuridica = Empleado.Registrar(
            Guid.CreateVersion7(),
            juridica,
            "Asistente",
            Dinero.DeCentavos(60000),
            afiliadoIess: true,
            new DateOnly(2026, 11, 26));
        Assert.True(resJuridica.EsFallo);
        Assert.Equal("E-PER-EMPLEADO-PERSONA-NATURAL", resJuridica.Error.Codigo);

        var natural = CrearPersonaNatural();
        var resCargoVacio = Empleado.Registrar(
            Guid.CreateVersion7(),
            natural,
            "   ",
            Dinero.DeCentavos(60000),
            afiliadoIess: true,
            new DateOnly(2026, 11, 26));
        Assert.True(resCargoVacio.EsFallo);
        Assert.Equal("E-PER-EMPLEADO-CARGO", resCargoVacio.Error.Codigo);

        var resSueldoNegativo = Empleado.Registrar(
            Guid.CreateVersion7(),
            natural,
            "Cajero",
            Dinero.DeCentavos(-1),
            afiliadoIess: true,
            new DateOnly(2026, 11, 26));
        Assert.True(resSueldoNegativo.EsFallo);
        Assert.Equal("E-PER-EMPLEADO-SUELDO", resSueldoNegativo.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-109/CA-2")]
    public void Desvincular_FechaValidaYReintento_ActualizaFechaSalidaYRechazaSegundaDesvinculacion()
    {
        var empleado = Empleado.Registrar(
            Guid.CreateVersion7(),
            CrearPersonaNatural(),
            "Analista",
            Dinero.DeCentavos(80000),
            afiliadoIess: true,
            new DateOnly(2026, 11, 10)).Valor;

        var fechaAnterior = empleado.Desvincular(new DateOnly(2026, 11, 9));
        Assert.True(fechaAnterior.EsFallo);
        Assert.Equal("E-PER-EMPLEADO-FECHA-SALIDA", fechaAnterior.Error.Codigo);
        Assert.True(empleado.EstaActivo);

        var ok = empleado.Desvincular(new DateOnly(2026, 11, 26));
        Assert.True(ok.EsExito);
        Assert.False(empleado.EstaActivo);
        Assert.Equal(new DateOnly(2026, 11, 26), empleado.FechaSalida);

        var repetida = empleado.Desvincular(new DateOnly(2026, 11, 27));
        Assert.True(repetida.EsFallo);
        Assert.Equal("E-PER-EMPLEADO-YA-DESVINCULADO", repetida.Error.Codigo);
    }

    private static Persona CrearPersonaNatural() =>
        Persona.Crear(
            Guid.CreateVersion7(),
            "N",
            "C",
            "0901020305",
            "María",
            "Pérez",
            razonSocial: null,
            new DateOnly(1990, 5, 14),
            "F",
            "SOLTERO",
            "ECU",
            "ECU",
            "SUPERIOR",
            "EMPLEADO",
            "SERVICIOS",
            Dinero.DeCentavos(120000),
            origenFondos: null,
            rucPersonaNatural: null,
            enRegistroEmprendimiento: false,
            esPep: false,
            AhoraUtc).Valor;

    private static Persona CrearPersonaJuridica() =>
        Persona.Crear(
            Guid.CreateVersion7(),
            "J",
            "R",
            "1790016919001",
            "Servicios Andinos",
            apellidos: null,
            razonSocial: "Servicios Andinos S.A.",
            new DateOnly(2015, 3, 1),
            "NO_APLICA",
            "NO_APLICA",
            "ECU",
            "ECU",
            "NO_APLICA",
            "EMPRESA",
            "SERVICIOS",
            Dinero.DeCentavos(500000),
            origenFondos: null,
            rucPersonaNatural: null,
            enRegistroEmprendimiento: false,
            esPep: false,
            AhoraUtc).Valor;
}
