using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Pruebas.Dominio.PersonasSociosYOrganos;

[Trait("Categoria", "Unitaria")]
[Trait("Historia", "SCRUM-109")]
public sealed class ProveedorPruebas
{
    private static readonly DateTimeOffset AhoraUtc = new(2026, 11, 26, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Criterio", "SCRUM-109/CA-1")]
    public void Registrar_PersonaNaturalOJuridicaValida_CreaProveedorActivo()
    {
        var natural = CrearPersonaNatural();
        var resNat = Proveedor.Registrar(
            Guid.CreateVersion7(),
            natural,
            "  Soporte técnico informático  ",
            esFondeador: false);

        Assert.True(resNat.EsExito, resNat.EsFallo ? resNat.Error.Mensaje : string.Empty);
        Assert.Equal("Soporte técnico informático", resNat.Valor.BienOServicio);
        Assert.False(resNat.Valor.EsFondeador);
        Assert.Equal(EstadoProveedor.Activo, resNat.Valor.Estado);
        Assert.Equal("ACTIVO", resNat.Valor.EstadoComoTexto());

        var juridica = CrearPersonaJuridica();
        var resJur = Proveedor.Registrar(
            Guid.CreateVersion7(),
            juridica,
            "Línea de crédito institucional",
            esFondeador: true);

        Assert.True(resJur.EsExito, resJur.EsFallo ? resJur.Error.Mensaje : string.Empty);
        Assert.True(resJur.Valor.EsFondeador);
        Assert.Equal(EstadoProveedor.Activo, resJur.Valor.Estado);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-109/CA-1")]
    public void Registrar_BienOServicioVacioOExcedido_RechazaConErrorFuncional()
    {
        var persona = CrearPersonaJuridica();

        var vacio = Proveedor.Registrar(Guid.CreateVersion7(), persona, "   ", esFondeador: false);
        Assert.True(vacio.EsFallo);
        Assert.Equal("E-PER-PROVEEDOR-BIEN-SERVICIO", vacio.Error.Codigo);

        var largo = Proveedor.Registrar(
            Guid.CreateVersion7(),
            persona,
            new string('A', Proveedor.LongitudMaximaBienOServicio + 1),
            esFondeador: false);
        Assert.True(largo.EsFallo);
        Assert.Equal("E-PER-PROVEEDOR-BIEN-SERVICIO", largo.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-109/CA-2")]
    public void CambiarEstado_TransicionesEs22_InactivaReactivaYRechazaSinCambio()
    {
        var proveedor = Proveedor.Registrar(
            Guid.CreateVersion7(),
            CrearPersonaJuridica(),
            "Papelería y suministros",
            esFondeador: false).Valor;

        var sinCambio = proveedor.CambiarEstado(EstadoProveedor.Activo);
        Assert.True(sinCambio.EsFallo);
        Assert.Equal("E-PER-PROVEEDOR-ESTADO-SIN-CAMBIO", sinCambio.Error.Codigo);

        var inactivar = proveedor.CambiarEstado(EstadoProveedor.Inactivo);
        Assert.True(inactivar.EsExito);
        Assert.Equal(EstadoProveedor.Inactivo, proveedor.Estado);
        Assert.Equal("INACTIVO", proveedor.EstadoComoTexto());

        var reactivar = proveedor.CambiarEstado(EstadoProveedor.Activo);
        Assert.True(reactivar.EsExito);
        Assert.Equal(EstadoProveedor.Activo, proveedor.Estado);

        var invalido = Proveedor.ParsearEstado("SUSPENDIDO");
        Assert.True(invalido.EsFallo);
        Assert.Equal("E-PER-PROVEEDOR-ESTADO", invalido.Error.Codigo);
    }

    private static Persona CrearPersonaNatural() =>
        Persona.Crear(
            Guid.CreateVersion7(),
            "N",
            "C",
            "0901020305",
            "Carlos",
            "Mendoza",
            razonSocial: null,
            new DateOnly(1987, 8, 20),
            "M",
            "CASADO",
            "ECU",
            "ECU",
            "SUPERIOR",
            "INDEPENDIENTE",
            "SERVICIOS",
            Dinero.DeCentavos(150000),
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
            "Suministros Quito",
            apellidos: null,
            razonSocial: "Suministros Quito Cía. Ltda.",
            new DateOnly(2016, 4, 15),
            "NO_APLICA",
            "NO_APLICA",
            "ECU",
            "ECU",
            "NO_APLICA",
            "EMPRESA",
            "COMERCIO",
            Dinero.DeCentavos(800000),
            origenFondos: null,
            rucPersonaNatural: null,
            enRegistroEmprendimiento: false,
            esPep: false,
            AhoraUtc).Valor;
}
