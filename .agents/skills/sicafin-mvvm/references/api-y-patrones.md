# API y patrones de `CommunityToolkit.Mvvm` 8.4.2 en C# 14

Catálogo verificado contra `CommunityToolkit.Mvvm 8.4.2` (`lib/net8.0/CommunityToolkit.Mvvm.xml`, 583 miembros, 85 tipos, 0 obsoletos).

## 1. Dónde SÍ y dónde NO usar `CommunityToolkit.Mvvm`

- **SÍ**: ViewModels de Avalonia/WPF/WinUI/MAUI que exponen estado reactivo (`INotifyPropertyChanged`), validación de formularios (`INotifyDataErrorInfo`), comandos asíncronos con bloqueo de doble clic y cancelación (`IAsyncRelayCommand`), y mensajería desacoplada entre pantallas.
- **NO**: modelos de dominio puro, DTOs de transporte o servicios de backend (añade estado mutable y eventos innecesarios).

## 2. Catálogo de atributos y clases base verificados en 8.4.2

- **Clases base**: `ObservableObject`, `ObservableValidator` (implementa `INotifyDataErrorInfo` con `DataAnnotations`), `ObservableRecipient` (`IsActive`, `IMessenger`).
- **Atributos de generador**: `[ObservableProperty]`, `[NotifyPropertyChangedFor]`, `[NotifyCanExecuteChangedFor]`, `[NotifyDataErrorInfo]`, `[NotifyPropertyChangedRecipients]`, `[RelayCommand]`, `[ObservableObject]`, `[INotifyPropertyChanged]`, `[ObservableRecipient]`.
- **Comandos**: `IRelayCommand`, `IRelayCommand<T>`, `IAsyncRelayCommand`, `IAsyncRelayCommand<T>`, `AsyncRelayCommandOptions` (`None`, `AllowConcurrentExecutions`, `FlowExceptionsToTaskScheduler`).
- **Mensajería**: `IMessenger`, `WeakReferenceMessenger`, `StrongReferenceMessenger`, `IRecipient<TMessage>`, `ValueChangedMessage<T>`, `RequestMessage<T>`, `AsyncRequestMessage<T>`, `CollectionRequestMessage<T>`, `AsyncCollectionRequestMessage<T>`, `PropertyChangedMessage<T>`.
- **Colecciones agrupadas**: `ObservableGroupedCollection<TKey, TElement>`, `ReadOnlyObservableGroupedCollection<TKey, TElement>`.

## 3. Patrón de ViewModel idiomático en C# 14

```csharp
using System.ComponentModel.DataAnnotations;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

public sealed partial class RegistroClienteViewModel(IClienteCanal canal) : ObservableValidator
{
    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [NotifyCanExecuteChangedFor(nameof(GuardarCommand))]
    public partial string Nombre { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayError))]
    public partial string? MensajeError { get; set; }

    public bool HayError => !string.IsNullOrWhiteSpace(MensajeError);

    // Hook generado automáticamente por [ObservableProperty] cuando cambia Nombre
    partial void OnNombreChanged(string value) => MensajeError = null;

    private bool PuedeGuardar() => !string.IsNullOrWhiteSpace(Nombre) && !GuardarCommand.IsRunning;

    [RelayCommand(CanExecute = nameof(PuedeGuardar), IncludeCancelCommand = true)]
    private async Task GuardarAsync(CancellationToken ct)
    {
        ValidateAllProperties();
        if (HasErrors) return;

        try
        {
            MensajeError = null;
            await canal.GuardarAsync(Nombre.Trim(), ct);
        }
        catch (OperationCanceledException)
        {
            MensajeError = "Operación cancelada.";
        }
    }
}
```

## 4. Mensajería desacoplada sin fugas (`WeakReferenceMessenger`)

```csharp
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;

public sealed class SesionExpiradaMensaje(string motivo) : ValueChangedMessage<string>(motivo);

// Publicar:
WeakReferenceMessenger.Default.Send(new SesionExpiradaMensaje("Inactividad"));

// Recibir en un ObservableRecipient (al poner IsActive = true se registra automáticamente):
public sealed partial class BarraEstadoViewModel : ObservableRecipient, IRecipient<SesionExpiradaMensaje>
{
    [ObservableProperty]
    public partial string Estado { get; set; } = "Activa";

    public void Receive(SesionExpiradaMensaje message) => Estado = message.Value;
}
```

## 5. Antipatrones a evitar

- **Escribir `async void` en comandos**: traga excepciones o tumba el proceso; usar `[RelayCommand]` sobre `async Task`.
- **Activar `AllowConcurrentExecutions = true` en comandos de escritura**: permite envíos duplicados al hacer doble clic.
- **Usar `StrongReferenceMessenger` sin `UnregisterAll(this)`**: retiene ViewModels y vistas en memoria indefinidamente (memory leak).
- **Llamar `GuardarCommand.NotifyCanExecuteChanged()` a mano por toda la clase**: declarar `[NotifyCanExecuteChangedFor(nameof(GuardarCommand))]` en la propiedad observable.
