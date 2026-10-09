using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Clientes.Comandos;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Tab Identificadores: alta y baja de documentos adicionales del socio.
/// </summary>
public sealed partial class SocioFichaViewModel
{
    private Guid? _identificadorEditado;
    private static string TipoDocumentoComando(string tipo) => tipo == "Cédula" ? "Cedula" : tipo;

    [RelayCommand]
    private void EditarIdentificador(SICAFIN.Application.Clientes.Dtos.IdentificadorDto identificador)
    {
        if (!PuedeEditarDatos || IsBusy) return;
        _identificadorEditado = identificador.Id;
        DlgIdTipo = identificador.TipoDocumento switch { "Cedula" => "Cédula", "Ruc" => "RUC", _ => identificador.TipoDocumento };
        DlgIdNumero = identificador.Numero; DlgIdDescripcion = identificador.Descripcion;
        DlgIdEmision = identificador.FechaEmision; DlgIdVencimiento = identificador.FechaVencimiento;
        _dialogos.MostrarDialogoSocio(this, "Editar identificador", "Corrige el documento del socio. Se verificará que no esté duplicado.",
            ModoDialogoSocio.Identificador, ConfirmarIdentificadorCommand, CancelarDialogoCommand);
    }

    public string[] TiposIdentificador { get; } = ["Cédula", "RUC", "Pasaporte"];

    [ObservableProperty] private string _dlgIdTipo = "Cédula";
    [ObservableProperty] private string _dlgIdNumero = string.Empty;
    [ObservableProperty] private string? _dlgIdDescripcion;
    [ObservableProperty] private DateOnly? _dlgIdEmision;
    [ObservableProperty] private DateOnly? _dlgIdVencimiento;

    public DateTime? DlgIdEmisionFecha
    {
        get => DlgIdEmision?.ToDateTime(TimeOnly.MinValue);
        set => DlgIdEmision = value.HasValue ? DateOnly.FromDateTime(value.Value) : null;
    }

    public DateTime? DlgIdVencimientoFecha
    {
        get => DlgIdVencimiento?.ToDateTime(TimeOnly.MinValue);
        set => DlgIdVencimiento = value.HasValue ? DateOnly.FromDateTime(value.Value) : null;
    }

    partial void OnDlgIdEmisionChanged(DateOnly? value) => OnPropertyChanged(nameof(DlgIdEmisionFecha));
    partial void OnDlgIdVencimientoChanged(DateOnly? value) => OnPropertyChanged(nameof(DlgIdVencimientoFecha));

    [RelayCommand]
    private void AbrirIdentificador()
    {
        if (Detalle is null)
        {
            return;
        }

        _identificadorEditado = null;
        DlgIdTipo = "Cédula";
        DlgIdNumero = string.Empty;
        DlgIdDescripcion = null;
        DlgIdEmision = null;
        DlgIdVencimiento = null;
        _dialogos.MostrarDialogoSocio(
            this, "Agregar identificador", "Documento adicional del socio.",
            ModoDialogoSocio.Identificador, ConfirmarIdentificadorCommand, CancelarDialogoCommand);
    }

    [RelayCommand]
    private async Task ConfirmarIdentificadorAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(DlgIdNumero))
        {
            _navigationStore.MostrarError("Escriba el número del documento.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            SICAFIN.Application.Common.IComando<Guid> comando = _identificadorEditado is { } identificadorId
                ? new ActualizarIdentificador(Detalle.Id, identificadorId, TipoDocumentoComando(DlgIdTipo), DlgIdNumero.Trim(), UsuarioActual(),
                    DlgIdDescripcion, DlgIdEmision, DlgIdVencimiento)
                : new AgregarIdentificador(
                Detalle.Id, TipoDocumentoComando(DlgIdTipo), DlgIdNumero.Trim(), UsuarioActual(),
                Descripcion: string.IsNullOrWhiteSpace(DlgIdDescripcion) ? null : DlgIdDescripcion.Trim(),
                FechaEmision: DlgIdEmision,
                FechaVencimiento: DlgIdVencimiento);
            var r = await _mediador.Send(comando, ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito(_identificadorEditado.HasValue ? "Identificador actualizado correctamente." : "Identificador agregado correctamente.");
            await RecargarFichaAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void DesactivarIdentificador(Guid identificadorId)
    {
        if (Detalle is null)
        {
            return;
        }

        var id = Detalle.Id;
        _navigationStore.ConfirmarDesactivar("Desactivar identificador", "El identificador quedará inactivo en la ficha del socio.", new AsyncRelayCommand(async ct => await EjecutarCambioEstadoAsync(
                new DesactivarIdentificador(id, identificadorId, UsuarioActual()),
                "Identificador desactivado.", ct)));
    }
}
