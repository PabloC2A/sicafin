using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Application.Productos.Validadores;

namespace SICAFIN.Tests.Application;

/// <summary>Forma de los datos del producto de ahorro y de sus términos, antes de llegar al dominio.</summary>
public sealed class ProductoAhorroValidadoresTests
{
    private static CrearProductoAhorro Alta(
        string nombre = "Vista", string? corto = "VIST", string? descripcion = null,
        TerminosAhorroDto? terminos = null, InactividadAhorroDto? inactividad = null, decimal tasa = 2m) =>
        new(nombre, "Vista", tasa, "gerente", Descripcion: descripcion, NombreCorto: corto, Terminos: terminos,
            Inactividad: inactividad);

    private static void Pasa<T>(FluentValidation.IValidator<T> validador, T comando)
    {
        var r = validador.Validate(comando);
        Assert.True(r.IsValid, string.Join(" | ", r.Errors.Select(e => e.ErrorMessage)));
    }

    private static void Falla<T>(FluentValidation.IValidator<T> validador, T comando, string fragmento)
    {
        var r = validador.Validate(comando);
        Assert.False(r.IsValid, $"debía fallar por '{fragmento}'");
        Assert.Contains(r.Errors, e => e.ErrorMessage.Contains(fragmento, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Alta_NombreCortoEsObligatorioYDeHastaCuatro()
    {
        var v = new CrearProductoAhorroValidator();

        Pasa(v, Alta(corto: "VIST"));
        Falla(v, Alta(corto: null), "nombre corto");
        Falla(v, Alta(corto: ""), "nombre corto");
        Falla(v, Alta(corto: "VISTA"), "4 caracteres");
    }

    [Fact]
    public void Alta_NombreYDescripcionRespetanSuLongitud()
    {
        var v = new CrearProductoAhorroValidator();

        Pasa(v, Alta(nombre: new string('N', 100), descripcion: new string('D', 500)));
        Falla(v, Alta(nombre: new string('N', 101)), "100 caracteres");
        Falla(v, Alta(descripcion: new string('D', 501)), "500 caracteres");
    }

    [Fact]
    public void Alta_Terminos_ValidaLosNombresDeEnumeracionYLosDiasDelAnio()
    {
        var v = new CrearProductoAhorroValidator();

        Pasa(v, Alta(terminos: new TerminosAhorroDto("diaria", "AniversarioAnual", "SaldoPromedioDiario", 364,
            BloqueoUnidad: "Anios")));
        Falla(v, Alta(terminos: new TerminosAhorroDto(Capitalizacion: "Quincenal")), "capitalización");
        Falla(v, Alta(terminos: new TerminosAhorroDto(Capitalizacion: "4")), "capitalización");
        Falla(v, Alta(terminos: new TerminosAhorroDto(Abono: "Semanal")), "abono");
        Falla(v, Alta(terminos: new TerminosAhorroDto(MetodoSaldo: "Minimo")), "método");
        Falla(v, Alta(terminos: new TerminosAhorroDto(BloqueoUnidad: "Siglos")), "unidad del bloqueo");
        Falla(v, Alta(terminos: new TerminosAhorroDto(DiasDelAnio: 366)), "360, 364 o 365");
    }

    [Fact]
    public void Alta_Terminos_ValidaImportesYTasa()
    {
        var v = new CrearProductoAhorroValidator();

        Falla(v, Alta(terminos: new TerminosAhorroDto(BloqueoFrecuencia: -1)), "no puede ser negativa");
        Falla(v, Alta(terminos: new TerminosAhorroDto(LimiteSobregiro: -1m)), "límite de sobregiro");
        Falla(v, Alta(terminos: new TerminosAhorroDto(SaldoMinimoRequerido: 1.005m)), "2 decimales");
        Falla(v, Alta(terminos: new TerminosAhorroDto(LimiteGravamen: -5m)), "límite de gravamen");
        Falla(v, Alta(terminos: new TerminosAhorroDto(SaldoMinimoParaInteres: -5m)), "interés");
        Falla(v, Alta(terminos: new TerminosAhorroDto(SaldoMinimoInteresSobregiro: -5m)), "sobregiro");
        Falla(v, Alta(terminos: new TerminosAhorroDto(TasaSobregiroAnual: 100.5m)), "tasa de sobregiro");
        Falla(v, Alta(terminos: new TerminosAhorroDto(TasaSobregiroAnual: 5.1234m)), "3 decimales");
        Pasa(v, Alta(terminos: new TerminosAhorroDto(TasaSobregiroAnual: 18.125m, LimiteSobregiro: 0m)));
    }

    [Fact]
    public void Alta_Inactividad_LosPlazosDebenSerMayoresACero()
    {
        var v = new CrearProductoAhorroValidator();

        Pasa(v, Alta(inactividad: new InactividadAhorroDto(true, 90, 180, 365)));
        Falla(v, Alta(inactividad: new InactividadAhorroDto(true, 0, 180, 365)), "inactiva");
        Falla(v, Alta(inactividad: new InactividadAhorroDto(true, 90, -1, 365)), "dormida");
        Falla(v, Alta(inactividad: new InactividadAhorroDto(true, 90, 180, 0)), "abandonada");
    }

    [Fact]
    public void Actualizacion_UnComandoSinCambiosEsValido_PeroLoQueLlegaNoPuedeQuedarVacio()
    {
        var v = new ActualizarProductoAhorroValidator();
        var id = Guid.CreateVersion7();

        Pasa(v, new ActualizarProductoAhorro(id, "gerente"));
        Falla(v, new ActualizarProductoAhorro(Guid.Empty, "gerente"), "producto");
        Falla(v, new ActualizarProductoAhorro(id, ""), "usuario");
        Falla(v, new ActualizarProductoAhorro(id, "gerente", Nombre: ""), "nombre");
        Falla(v, new ActualizarProductoAhorro(id, "gerente", NombreCorto: " "), "nombre corto");
        Falla(v, new ActualizarProductoAhorro(id, "gerente", NombreCorto: "VISTA"), "4 caracteres");
        Falla(v, new ActualizarProductoAhorro(id, "gerente", Descripcion: ""), "descripción");
        Falla(v, new ActualizarProductoAhorro(id, "gerente", Descripcion: new string('D', 501)), "500 caracteres");
    }

    [Fact]
    public void Actualizacion_ValidaTasaSaldoYTerminosCuandoLlegan()
    {
        var v = new ActualizarProductoAhorroValidator();
        var id = Guid.CreateVersion7();

        Pasa(v, new ActualizarProductoAhorro(id, "gerente", TasaInteresAnual: 0m, SaldoMinimoApertura: 0m));
        Falla(v, new ActualizarProductoAhorro(id, "gerente", TasaInteresAnual: 101m), "entre 0 y 100");
        Falla(v, new ActualizarProductoAhorro(id, "gerente", SaldoMinimoApertura: -1m), "negativo");
        Falla(v, new ActualizarProductoAhorro(id, "gerente", Terminos: new TerminosAhorroDto(Abono: "X")), "abono");
        Falla(v, new ActualizarProductoAhorro(id, "gerente", Inactividad: new InactividadAhorroDto(DiasADormida: 0)), "dormida");
    }
}
