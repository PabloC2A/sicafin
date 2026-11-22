using System.Globalization;
using System.Net;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Caja.Remota;

namespace SICAFIN.Desktop.RemoteCaja;

internal sealed class VentanaCajaRemota : Window, IDisposable
{
    private static readonly string[] PasosVentanilla =
    [
        "Antes de ingresar, confirme con Administración que este puesto se conecta al servidor y a la agencia previstos.",
        "Ingrese con su código de usuario y contraseña. Si la sesión caduca durante una operación pendiente, vuelva a ingresar con el mismo usuario.",
        "Para abrir un turno, seleccione el punto de caja, escriba el saldo inicial en Monto y pulse Abrir turno. Revise el estado y el comprobante mostrado.",
        "Con un turno abierto, escriba el monto, elija Entrada o Salida, indique la descripción y pulse Registrar movimiento. Compruebe el saldo en el comprobante.",
        "Si se interrumpe la conexión y el resultado queda pendiente, pulse Reintentar operación pendiente antes de registrar otra operación o cerrar la ventana.",
        "Para cerrar, cuente el efectivo, escriba el total en Monto y pulse Revisar arqueo. Revise el conteo y la diferencia. Después pulse Confirmar cierre y consulte el comprobante. Si cambia el saldo o el conteo, revise el arqueo nuevamente."
    ];

    private readonly ClienteCajaRemota _cliente;
    private readonly StackPanel _contenido = new() { Spacing = 10, MaxWidth = 700, Margin = new Thickness(24) };
    private readonly TextBlock _estado = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly TextBlock _comprobante = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly TextBox _codigo = new() { PlaceholderText = "Código de usuario" };
    private readonly TextBox _clave = new() { PlaceholderText = "Contraseña", PasswordChar = '●' };
    private readonly ComboBox _cajas = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBox _monto = new() { PlaceholderText = "Monto" };
    private readonly TextBox _descripcion = new() { PlaceholderText = "Descripción" };
    private readonly ComboBox _tipo = new() { ItemsSource = new[] { "Entrada", "Salida" }, SelectedIndex = 0 };
    private readonly StackPanel _acciones = new() { Spacing = 10 };
    private readonly Button _reintentar = new() { Content = "Reintentar operación pendiente", IsVisible = false };
    private TurnoCajaDto? _turno;
    private Func<CancellationToken, Task<TurnoCajaDto>>? _pendiente;
    private string? _usuario;
    private bool _enLogin;
    private bool _ocupado;
    private bool _disposed;
    private SolicitudCerrarPuesto? _cierreRevisado;
    private readonly CancellationTokenSource _cierre = new();

    public VentanaCajaRemota(ConfiguracionPuesto puesto)
    {
        _cliente = new ClienteCajaRemota(puesto.Direccion, certificadoCa: puesto.CertificadoCa);
        Title = "SICAFIN · Ventanilla remota"; Width = 820; Height = 760; MinWidth = 600; MinHeight = 500;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = new ScrollViewer { Content = _contenido };
        AutomationProperties.SetName(_codigo, "Código de usuario");
        AutomationProperties.SetName(_clave, "Contraseña");
        AutomationProperties.SetName(_cajas, "Caja");
        AutomationProperties.SetName(_monto, "Monto en dólares");
        AutomationProperties.SetName(_tipo, "Tipo de movimiento");
        AutomationProperties.SetName(_descripcion, "Descripción del movimiento");
        Closing += (_, e) =>
        {
            if (_pendiente is null || e.CloseReason != WindowCloseReason.WindowClosing) return;
            e.Cancel = true;
            _estado.Text = "Hay una operación sin confirmar. Recupere su resultado antes de cerrar la ventana.";
        };
        Closed += (_, _) => Dispose();
        _reintentar.Click += async (_, _) => await Ejecutar(Reintentar);
        MostrarLogin();
    }
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cierre.Cancel();
        _cliente.Dispose();
        _cierre.Dispose();
        GC.SuppressFinalize(this);
    }
    private static TextBlock Titulo(string texto) => new() { Text = texto, FontSize = 22, FontWeight = Avalonia.Media.FontWeight.SemiBold };
    private static TextBlock Etiqueta(string texto) => new() { Text = texto };
    private static Expander GuiaVentanilla()
    {
        var instrucciones = new StackPanel { Spacing = 8, Margin = new Thickness(0, 8, 0, 8) };
        foreach (var texto in PasosVentanilla)
            instrucciones.Children.Add(new TextBlock { Text = texto, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        var guia = new Expander { Header = "Guía de ventanilla", Content = instrucciones };
        AutomationProperties.SetName(guia, "Guía de ventanilla");
        return guia;
    }
    private Button Boton(string texto, Func<Task> accion)
    {
        var b = new Button { Content = texto, HorizontalAlignment = HorizontalAlignment.Stretch };
        b.Click += async (_, _) => await Ejecutar(accion);
        return b;
    }
    private async Task Ejecutar(Func<Task> accion)
    {
        if (_ocupado) return;
        _ocupado = true;
        _acciones.IsEnabled = false;
        _reintentar.IsEnabled = false;
        try { await accion(); }
        catch (ErrorCajaRemotaException ex) when (ex.Estado == HttpStatusCode.Unauthorized && !_enLogin)
        {
            _estado.Text = _pendiente is null ? "La sesión caducó. Ingrese nuevamente."
                : "La sesión caducó. Ingrese con el mismo usuario para recuperar la operación pendiente.";
            _codigo.Text = _usuario;
            MostrarLogin();
        }
        catch (OperationCanceledException) { _estado.Text = "Operación cancelada o sin respuesta. Si hay una operación pendiente, reinténtela."; }
        catch (Exception ex) { _estado.Text = _pendiente is null ? $"No se pudo completar: {ex.Message}" : "Resultado desconocido. Reintente la misma operación antes de realizar otra."; }
        finally { _ocupado = false; _acciones.IsEnabled = _enLogin || _pendiente is null; _reintentar.IsEnabled = true; }
    }
    private void MostrarLogin()
    {
        _enLogin = true;
        _codigo.IsReadOnly = _pendiente is not null;
        _contenido.Children.Clear(); _acciones.Children.Clear();
        _contenido.Children.Add(Titulo("Ingreso a ventanilla remota"));
        _acciones.Children.Add(Etiqueta("Código")); _acciones.Children.Add(_codigo);
        _acciones.Children.Add(Etiqueta("Contraseña")); _acciones.Children.Add(_clave);
        _acciones.Children.Add(Boton("Ingresar", async () => {
            if (string.IsNullOrWhiteSpace(_codigo.Text) || string.IsNullOrEmpty(_clave.Text)) throw new InvalidOperationException("Ingrese código y contraseña.");
            SesionPuesto sesion;
            try { sesion = await _cliente.IniciarSesionAsync(new(_codigo.Text.Trim(), _clave.Text), _cierre.Token); }
            finally { _clave.Clear(); }
            if (_pendiente is not null && !string.Equals(_usuario, sesion.Codigo, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Ingrese con el usuario que registró la operación.");
            _usuario = sesion.Codigo;
            var catalogo = await _cliente.CatalogoAsync(_cierre.Token);
            _cajas.ItemsSource = catalogo.Cajas.Where(x => x.Activa).ToArray();
            _cajas.DisplayMemberBinding = new Avalonia.Data.Binding("Nombre");
            _turno = await _cliente.TurnoAsync(_cierre.Token);
            _estado.Text = _pendiente is null ? string.Empty : "Recupere la operación pendiente antes de registrar otra.";
            MostrarCaja(sesion.Nombre);
        }));
        _contenido.Children.Add(_acciones); _contenido.Children.Add(_estado);
        _contenido.Children.Add(GuiaVentanilla());
    }
    private void MostrarCaja(string nombre)
    {
        _enLogin = false;
        _contenido.Children.Clear(); _acciones.Children.Clear();
        _contenido.Children.Add(Titulo($"Ventanilla · {nombre}"));
        _contenido.Children.Add(_estado);
        _contenido.Children.Add(_comprobante);

        _contenido.Children.Add(_reintentar);
        _acciones.Children.Add(Etiqueta("Caja")); _acciones.Children.Add(_cajas);
        _acciones.Children.Add(Etiqueta("Monto (saldo inicial, movimiento o conteo)")); _acciones.Children.Add(_monto);
        _acciones.Children.Add(Etiqueta("Tipo de movimiento")); _acciones.Children.Add(_tipo);
        _acciones.Children.Add(Etiqueta("Descripción del movimiento")); _acciones.Children.Add(_descripcion);
        _acciones.Children.Add(Boton("Abrir turno", async () => {
            if (_cajas.SelectedItem is not CajaDto caja) throw new InvalidOperationException("Seleccione una caja.");
            var solicitud = new SolicitudAbrirPuesto(caja.Id, Monto(true)); var id = Guid.NewGuid();
            await Iniciar(ct => _cliente.AbrirAsync(solicitud, id, ct));
        }));
        _acciones.Children.Add(Boton("Registrar movimiento", async () => {
            var turno = TurnoAbierto(); var solicitud = new SolicitudMovimientoPuesto(turno.Id, (string)_tipo.SelectedItem!, Monto(false), _descripcion.Text); var id = Guid.NewGuid();
            await Iniciar(ct => _cliente.MovimientoAsync(solicitud, id, ct));
        }));
        _acciones.Children.Add(Boton("Revisar arqueo", () =>
        {
            var turno = TurnoAbierto();
            _cierreRevisado = new SolicitudCerrarPuesto(turno.Id, Monto(true), turno.SaldoSistema);
            _estado.Text = $"Arqueo por confirmar. Conteo: {_cierreRevisado.SaldoConteo:N2} USD. "
                + $"Diferencia: {_cierreRevisado.SaldoConteo - turno.SaldoSistema:N2} USD.";
            return Task.CompletedTask;
        }));
        _acciones.Children.Add(Boton("Confirmar cierre", async () =>
        {
            var turno = TurnoAbierto();
            if (_cierreRevisado is not { } solicitud || solicitud.TurnoId != turno.Id
                || solicitud.SaldoSistemaRevisado != turno.SaldoSistema || solicitud.SaldoConteo != Monto(true))
                throw new InvalidOperationException("Revise el arqueo con el conteo y el saldo actuales.");
            var id = Guid.NewGuid();
            await Iniciar(ct => _cliente.CerrarAsync(solicitud, id, ct));
        }));
        _acciones.Children.Add(Boton("Actualizar turno", async () => { _turno = await _cliente.TurnoAsync(_cierre.Token); MostrarResumen(); }));
        _acciones.Children.Add(Boton("Cerrar sesión", async () =>
        {
            await _cliente.CerrarSesionAsync(_cierre.Token);
            _turno = null;
            _cierreRevisado = null;
            _usuario = null;
            _codigo.Clear();
            _monto.Clear();
            _descripcion.Clear();
            _comprobante.Text = string.Empty;
            _estado.Text = "Sesión cerrada.";
            MostrarLogin();
        }));
        _contenido.Children.Add(_acciones);
        _contenido.Children.Add(GuiaVentanilla());
        MostrarResumen();
    }
    private decimal Monto(bool permiteCero)
    {
        if (!decimal.TryParse(_monto.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var valor) || valor < 0 || (!permiteCero && valor == 0))
            throw new InvalidOperationException("Ingrese un monto válido " + (permiteCero ? "mayor o igual a cero." : "mayor que cero."));
        return valor;
    }
    private TurnoCajaDto TurnoAbierto() => _turno is { EstaAbierto: true } t ? t : throw new InvalidOperationException("No hay un turno abierto. Actualice el turno.");
    private async Task Iniciar(Func<CancellationToken, Task<TurnoCajaDto>> operacion) { _pendiente = operacion; await Reintentar(); }
    private async Task Reintentar()
    {
        if (_pendiente is null) return;
        try
        {
            _turno = await _pendiente(_cierre.Token);
            _pendiente = null;
            _cierreRevisado = null;
            _reintentar.IsVisible = false;
            _monto.Clear();
            _descripcion.Clear();
            _estado.Text = "Operación confirmada.";
            MostrarResumen();
        }
        catch (ErrorCajaRemotaException ex) when (!ex.ResultadoIncierto && ex.Estado != HttpStatusCode.Unauthorized)
        {
            _pendiente = null;
            _reintentar.IsVisible = false;
            throw;
        }
        catch { _reintentar.IsVisible = true; _estado.Text = "Resultado desconocido. Reintente la misma operación antes de realizar otra."; throw; }
    }
    private void MostrarResumen()
    {
        _comprobante.Text = _turno is null ? "No hay turno activo." : $"Comprobante · Turno {_turno.Id}\nEstado: {_turno.Estado} · Apertura: {_turno.AperturaEn:g}\nSaldo inicial: {_turno.SaldoInicial:N2} · Saldo del sistema: {_turno.SaldoSistema:N2}\nConteo: {_turno.SaldoConteo:N2} · Diferencia: {_turno.Diferencia:N2}";
    }
}
