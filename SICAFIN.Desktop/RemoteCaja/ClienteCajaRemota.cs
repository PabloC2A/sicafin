using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Security.Cryptography.X509Certificates;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Caja.Remota;

namespace SICAFIN.Desktop.RemoteCaja;

public sealed class ErrorCajaRemotaException(string message, string? codigo, HttpStatusCode estado) : Exception(message)
{
    public string? Codigo { get; } = codigo;
    public HttpStatusCode Estado { get; } = estado;
    public bool ResultadoIncierto => (int)Estado >= 500 || Estado is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests;
}

public sealed class ClienteCajaRemota : IDisposable
{
    private readonly HttpClient _http;
    private readonly bool _propio;
    private string? _token;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public ClienteCajaRemota(Uri baseUri, HttpClient? httpClient = null, string? certificadoCa = null)
    {
        if (!baseUri.IsAbsoluteUri || baseUri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(baseUri.UserInfo) || !string.IsNullOrEmpty(baseUri.Query) || !string.IsNullOrEmpty(baseUri.Fragment))
            throw new ArgumentException("La dirección de caja debe ser una URL HTTPS absoluta sin credenciales, consulta ni fragmento.", nameof(baseUri));
        _propio = httpClient is null;
        _http = httpClient ?? CrearHttp(certificadoCa);
        _http.BaseAddress = new Uri(baseUri, "/api/v1/caja/");
    }

    private static HttpClient CrearHttp(string? ca)
    {
        var handler = new SocketsHttpHandler { AllowAutoRedirect = false };
        if (string.IsNullOrWhiteSpace(ca)) return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) };
        if (!Path.IsPathFullyQualified(ca)) throw new ArgumentException("SICAFIN_CAJA_CA debe ser una ruta absoluta.");
        var root = X509Certificate2.CreateFromPem(File.ReadAllText(ca));
        var policy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust };
        policy.CustomTrustStore.Add(root);
        handler.SslOptions.CertificateChainPolicy = policy;
        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) };
    }

    public async Task<SesionPuesto> IniciarSesionAsync(SolicitudSesionPuesto solicitud, CancellationToken ct = default)
    {
        var sesion = await EnviarAsync<SesionPuesto>(HttpMethod.Post, "sesion", solicitud, null, ct);
        _token = sesion.Token;
        return sesion;
    }
    public async Task CerrarSesionAsync(CancellationToken ct = default)
    {
        using var req = Crear(HttpMethod.Delete, "sesion", null, null);
        using var resp = await _http.SendAsync(req, ct);
        if (resp.StatusCode != HttpStatusCode.Unauthorized) resp.EnsureSuccessStatusCode();
        _token = null;
    }
    public Task<CatalogoPuesto> CatalogoAsync(CancellationToken ct = default) => EnviarAsync<CatalogoPuesto>(HttpMethod.Get, "catalogo", null, null, ct);
    public Task<TurnoCajaDto?> TurnoAsync(CancellationToken ct = default) => EnviarNullableAsync<TurnoCajaDto>(HttpMethod.Get, "turno", null, null, ct);
    public Task<TurnoCajaDto> AbrirAsync(SolicitudAbrirPuesto solicitud, Guid id, CancellationToken ct = default) => EnviarAsync<TurnoCajaDto>(HttpMethod.Post, "abrir", solicitud, id, ct);
    public Task<TurnoCajaDto> MovimientoAsync(SolicitudMovimientoPuesto solicitud, Guid id, CancellationToken ct = default) => EnviarAsync<TurnoCajaDto>(HttpMethod.Post, "movimiento", solicitud, id, ct);
    public Task<TurnoCajaDto> CerrarAsync(SolicitudCerrarPuesto solicitud, Guid id, CancellationToken ct = default) => EnviarAsync<TurnoCajaDto>(HttpMethod.Post, "cerrar", solicitud, id, ct);
    private HttpRequestMessage Crear(HttpMethod method, string ruta, object? body, Guid? id)
    {
        var req = new HttpRequestMessage(method, ruta);
        if (_token is not null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        if (id.HasValue) req.Headers.Add("Idempotency-Key", id.Value.ToString());
        if (body is not null) req.Content = JsonContent.Create(body, body.GetType(), options: Json);
        return req;
    }
    private async Task<T> EnviarAsync<T>(HttpMethod method, string ruta, object? body, Guid? id, CancellationToken ct) where T : class
        => await EnviarNullableAsync<T>(method, ruta, body, id, ct) ?? throw new InvalidDataException("La respuesta del servidor no contiene el resultado esperado.");
    private async Task<T?> EnviarNullableAsync<T>(HttpMethod method, string ruta, object? body, Guid? id, CancellationToken ct) where T : class
    {
        using var req = Crear(method, ruta, body, id);
        using var resp = await _http.SendAsync(req, ct);
        RespuestaPuesto<T>? envelope;
        try { envelope = await resp.Content.ReadFromJsonAsync<RespuestaPuesto<T>>(Json, ct); }
        catch (JsonException) { throw new InvalidDataException("Respuesta inválida del servidor de caja."); }
        if (!resp.IsSuccessStatusCode || envelope?.CodigoError is not null)
            throw new ErrorCajaRemotaException(envelope?.Mensaje ?? "El servidor rechazó la solicitud.", envelope?.CodigoError, resp.StatusCode);
        return envelope is null ? throw new InvalidDataException("Respuesta vacía del servidor de caja.") : envelope.Valor;
    }
    public void Dispose() { _token = null; if (_propio) _http.Dispose(); }
}
