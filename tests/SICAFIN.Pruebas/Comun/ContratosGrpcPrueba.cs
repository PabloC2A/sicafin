using System.Buffers.Binary;
using System.Collections;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using SICAFIN.Aplicacion.ControlAcceso;

namespace SICAFIN.Pruebas.Comun;

/// <summary>
/// Helpers de reflexión para construir y leer contratos gRPC en pruebas sin referenciar
/// directamente el ensamblado <c>SICAFIN.Contratos</c>.
/// </summary>
internal static class ContratosGrpcPrueba
{
    private static readonly Assembly EnsambladoContratos = Assembly.Load("SICAFIN.Contratos");

    public static IMessage OfertaAhorro()
    {
        var respuesta = Crear("Socios.ListarOfertasAhorroRespuesta");
        Agregar(respuesta, "ofertas", Crear("Socios.OfertaAhorroDatos",
            ("producto_id", Guid.CreateVersion7().ToString("D")),
            ("version_producto_id", Guid.CreateVersion7().ToString("D")),
            ("codigo", "VISTA"), ("nombre", "Ahorro a la vista"), ("retirable", true)));
        return respuesta;
    }

    public static IMessage Crear(string tipoRelativo, params (string Campo, object Valor)[] campos)
    {
        var tipo = EnsambladoContratos.GetType($"SICAFIN.Contratos.{tipoRelativo}", throwOnError: true)!;
        var mensaje = (IMessage)Activator.CreateInstance(tipo)!;
        foreach (var (campo, valor) in campos)
        {
            var descriptor = BuscarCampo(mensaje, campo);
            var valorNormalizado = NormalizarValor(descriptor, valor);
            descriptor.Accessor.SetValue(mensaje, valorNormalizado);
        }

        return mensaje;
    }

    public static void Agregar(IMessage mensaje, string campoLista, params IMessage[] elementos)
    {
        var lista = (IList)BuscarCampo(mensaje, campoLista).Accessor.GetValue(mensaje)!;
        foreach (var elemento in elementos)
        {
            lista.Add(elemento);
        }
    }

    public static void AgregarTextos(IMessage mensaje, string campoLista, params string[] valores)
    {
        var lista = (IList)BuscarCampo(mensaje, campoLista).Accessor.GetValue(mensaje)!;
        foreach (var valor in valores)
        {
            lista.Add(valor);
        }
    }

    public static void AplicarCapacidades(IMessage respuestaInicioSesion)
    {
        ArgumentNullException.ThrowIfNull(respuestaInicioSesion);
        var roles = LeerTextos(respuestaInicioSesion, "roles");
        var permisos = LeerTextos(respuestaInicioSesion, "permisos");
        var capacidades = EvaluadorCapacidadesSesion.Calcular(roles, permisos);
        AgregarTextos(respuestaInicioSesion, "capacidades", [.. capacidades]);
    }

    private static string[] LeerTextos(IMessage mensaje, string campoLista) =>
        [.. ((IList)BuscarCampo(mensaje, campoLista).Accessor.GetValue(mensaje)!).Cast<string>()];

    public static void Insertar(IMessage mensaje, string campoLista, int indice, IMessage elemento)
    {
        var lista = (IList)BuscarCampo(mensaje, campoLista).Accessor.GetValue(mensaje)!;
        lista.Insert(indice, elemento);
    }

    public static IMessage LeerSolicitud(string tipoRelativo, byte[] cuerpoGrpc)
    {
        var mensaje = Crear(tipoRelativo);
        mensaje.MergeFrom(cuerpoGrpc.AsSpan(5).ToArray());
        return mensaje;
    }

    public static T Campo<T>(IMessage mensaje, string campo) =>
        (T)BuscarCampo(mensaje, campo).Accessor.GetValue(mensaje)!;

    public static string EnumNombre(IMessage mensaje, string campo) =>
        Campo<object>(mensaje, campo).ToString()!;

    public static HttpResponseMessage Enmarcar(IMessage mensaje, string estadoGrpc = "0")
    {
        var payload = mensaje.ToByteArray();
        var bytes = new byte[5 + payload.Length];
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(1, 4), payload.Length);
        payload.CopyTo(bytes, 5);
        var respuesta = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Version = HttpVersion.Version20,
            Content = new ByteArrayContent(estadoGrpc == "0" ? bytes : []),
        };
        respuesta.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
        respuesta.TrailingHeaders.Add("grpc-status", estadoGrpc);
        return respuesta;
    }

    private static FieldDescriptor BuscarCampo(IMessage mensaje, string campo) =>
        mensaje.Descriptor.FindFieldByName(campo)
        ?? throw new InvalidOperationException($"El campo '{campo}' no existe en {mensaje.Descriptor.FullName}.");

    private static object NormalizarValor(FieldDescriptor descriptor, object valor)
    {
        if (descriptor.FieldType != FieldType.Enum)
        {
            return valor;
        }

        var tipoEnum = descriptor.EnumType.ClrType;
        return valor switch
        {
            int numero => Enum.ToObject(tipoEnum, numero),
            string nombre when descriptor.EnumType.FindValueByName(nombre) is { } encontrado =>
                Enum.ToObject(tipoEnum, encontrado.Number),
            string nombre => Enum.Parse(tipoEnum, nombre),
            _ => valor,
        };
    }
}
