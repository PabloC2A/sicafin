using System.ComponentModel;
using SICAFIN.Desktop.Navigation;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class ValidacionViewModelTests
{
    private sealed class ValidacionFake : ObservableViewModel
    {
        public bool CorreRequerido(string? valor) => ValidarRequerido(valor, "Nombres", "nombres");

        public bool CorrePositivo(decimal valor) => ValidarPositivo(valor, "Monto", "monto");

        public bool CorreRango(int valor) => ValidarRango(valor, 1, 12, "Plazo", "plazo");

        public void PonerError(string propiedad, string? mensaje) => AsignarError(propiedad, mensaje);

        public void QuitarTodo() => LimpiarErrores();

        public string? VerError(string propiedad) => ObtenerError(propiedad);
    }

    [Fact]
    public void RecienCreado_SinErrores()
    {
        var vm = new ValidacionFake();

        Assert.False(vm.HasErrors);
        Assert.Empty(vm.GetErrors("Nombres"));
        Assert.Null(vm.VerError("Nombres"));
    }

    [Fact]
    public void AsignarError_MarcaHasErrorsYExponeMensaje()
    {
        var vm = new ValidacionFake();
        string? propiedadNotificada = null;
        vm.ErrorsChanged += (_, e) => propiedadNotificada = e.PropertyName;

        vm.PonerError("Nombres", "El campo nombres es obligatorio.");

        Assert.True(vm.HasErrors);
        Assert.Equal("El campo nombres es obligatorio.", vm.VerError("Nombres"));
        Assert.Equal("El campo nombres es obligatorio.", Assert.Single(vm.GetErrors("Nombres")));
        Assert.Equal("Nombres", propiedadNotificada);
    }

    [Fact]
    public void AsignarError_Nulo_LimpiaSoloEsaPropiedad()
    {
        var vm = new ValidacionFake();
        vm.PonerError("Nombres", "Mal");
        vm.PonerError("Monto", "Mal");

        vm.PonerError("Nombres", null);

        Assert.True(vm.HasErrors);
        Assert.Null(vm.VerError("Nombres"));
        Assert.Equal("Mal", vm.VerError("Monto"));
    }

    [Fact]
    public void LimpiarErrores_DejaTodoValido()
    {
        var vm = new ValidacionFake();
        int notificaciones = 0;
        vm.ErrorsChanged += (_, _) => notificaciones++;
        vm.PonerError("Nombres", "Mal");
        vm.PonerError("Monto", "Mal");

        vm.QuitarTodo();

        Assert.False(vm.HasErrors);
        Assert.Null(vm.VerError("Monto"));
        Assert.Equal(4, notificaciones);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidarRequerido_Vacio_FallaConMensaje(string? valor)
    {
        var vm = new ValidacionFake();

        bool valido = vm.CorreRequerido(valor);

        Assert.False(valido);
        Assert.True(vm.HasErrors);
        Assert.Equal("El campo nombres es obligatorio.", vm.VerError("Nombres"));
    }

    [Fact]
    public void ValidarRequerido_Valido_LimpiaErrorPrevio()
    {
        var vm = new ValidacionFake();
        vm.PonerError("Nombres", "Viejo");

        bool valido = vm.CorreRequerido("Carlos");

        Assert.True(valido);
        Assert.False(vm.HasErrors);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-150.50)]
    public void ValidarPositivo_NoPositivo_Falla(decimal valor)
    {
        var vm = new ValidacionFake();

        bool valido = vm.CorrePositivo(valor);

        Assert.False(valido);
        Assert.Equal("El campo monto debe ser mayor que cero.", vm.VerError("Monto"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void ValidarRango_FueraDeLimites_Falla(int valor)
    {
        var vm = new ValidacionFake();

        bool valido = vm.CorreRango(valor);

        Assert.False(valido);
        Assert.Equal("El campo plazo debe estar entre 1 y 12.", vm.VerError("Plazo"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(12)]
    public void ValidarRango_DentroDeLimites_Pasa(int valor)
    {
        var vm = new ValidacionFake();

        Assert.True(vm.CorreRango(valor));
        Assert.False(vm.HasErrors);
    }
}
