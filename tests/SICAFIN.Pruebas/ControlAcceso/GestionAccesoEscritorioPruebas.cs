using System.Buffers.Binary;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using Google.Protobuf;
using Grpc.Core;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ControlAcceso;

[Trait("Categoria", "Escritorio")]
[Trait("Historia", "SCRUM-142")]
public sealed class GestionAccesoEscritorioPruebas
{
    [Theory]
    [InlineData(false, "ACTIVO", "Activo")]
    [InlineData(true, "BAJA", "Baja")]
    [Trait("Criterio", "SCRUM-142/CA-1")]
    public Task GestionAcceso_EnviaLaAccionYLaCuentaConfirmadas(bool baja, string estadoRespuesta, string estadoVisible) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var usuario = Guid.CreateVersion7().ToString("D");
            using var transporte = new TransporteGestionAcceso(estadoRespuesta);
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var pantalla = new PantallaUsuariosViewModel(canal);
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            pantalla.UsuarioAccesoId = usuario;
            pantalla.FechaBajaAcceso = "2026-12-03";

            var preparar = baja ? pantalla.PrepararBajaCommand : pantalla.PrepararDesbloqueoCommand;
            preparar.Execute(null);
            await pantalla.ConfirmarGestionAccesoCommand.ExecuteAsync(null);
            Assert.Empty(transporte.Solicitudes);
            Assert.False(pantalla.HayConfirmacionAcceso);

            pantalla.EstablecerAutorizacionAcceso(true);
            preparar.Execute(null);
            Assert.Contains(usuario, pantalla.ConfirmacionAcceso);
            Assert.Empty(transporte.Solicitudes);
            pantalla.CancelarGestionAccesoCommand.Execute(null);
            await pantalla.ConfirmarGestionAccesoCommand.ExecuteAsync(null);
            Assert.Empty(transporte.Solicitudes);

            preparar.Execute(null);
            pantalla.UsuarioAccesoId = Guid.CreateVersion7().ToString("D");
            await pantalla.ConfirmarGestionAccesoCommand.ExecuteAsync(null);
            await pantalla.ConfirmarGestionAccesoCommand.ExecuteAsync(null);

            var solicitud = Assert.Single(transporte.Solicitudes);
            Assert.Equal(usuario, solicitud.UsuarioId);
            Assert.True(Guid.TryParse(solicitud.ComandoId, out _));
            Assert.Equal(baja ? 2 : 1, solicitud.Accion);
            Assert.Equal(baja ? "2026-12-03" : string.Empty, solicitud.FechaBaja);
            Assert.Contains($"Estado: {estadoVisible}", pantalla.Mensaje);
            Assert.False(pantalla.HayConfirmacionAcceso);

            pantalla.UsuarioAccesoId = usuario;
            pantalla.FechaBajaAcceso = "2026-12-03";
            preparar.Execute(null);
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            pantalla.EstablecerAutorizacionAcceso(true);
            await pantalla.ConfirmarGestionAccesoCommand.ExecuteAsync(null);
            Assert.Single(transporte.Solicitudes);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Criterio", "SCRUM-142/CA-1")]
    public Task GestionAcceso_ConservaFechaConfirmadaYDescartaLaAccionAlRetirarPermiso(bool retirarPermiso) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteGestionAcceso("BAJA");
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var pantalla = new PantallaUsuariosViewModel(canal);
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            pantalla.EstablecerAutorizacionAcceso(true);
            var usuario = Guid.CreateVersion7().ToString("D");
            pantalla.UsuarioAccesoId = usuario;
            pantalla.FechaBajaAcceso = "2026-12-03";
            pantalla.PrepararBajaCommand.Execute(null);
            Assert.Contains(usuario, pantalla.ConfirmacionAcceso);
            Assert.Contains("2026-12-03", pantalla.ConfirmacionAcceso);

            pantalla.UsuarioAccesoId = Guid.CreateVersion7().ToString("D");
            pantalla.FechaBajaAcceso = "2026-12-04";
            pantalla.PrepararDesbloqueoCommand.Execute(null);
            Assert.Empty(transporte.Solicitudes);
            if (retirarPermiso)
            {
                pantalla.EstablecerAutorizacionAcceso(false);
            }

            await pantalla.ConfirmarGestionAccesoCommand.ExecuteAsync(null);
            if (retirarPermiso)
            {
                Assert.Empty(transporte.Solicitudes);
            }
            else
            {
                var solicitud = Assert.Single(transporte.Solicitudes);
                Assert.Equal(usuario, solicitud.UsuarioId);
                Assert.Equal("2026-12-03", solicitud.FechaBaja);
                Assert.Equal(2, solicitud.Accion);
            }
        });

    [Theory]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [Trait("Criterio", "SCRUM-142/CA-3")]
    public Task GestionAcceso_ReintentaConUnSoloIdYPropagaRechazoDeSesion(int fallos, bool sinSesion) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteGestionAcceso("ACTIVO", fallos, sinSesion);
            using var canal = new CanalServicio(transporte);
            if (!sinSesion)
            {
                canal.EstablecerSesion("sesion-de-prueba");
            }

            using var pantalla = new PantallaUsuariosViewModel(canal);
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            pantalla.EstablecerAutorizacionAcceso(true);
            pantalla.UsuarioAccesoId = Guid.CreateVersion7().ToString("D");
            pantalla.PrepararDesbloqueoCommand.Execute(null);

            string? codigoSesion = null;
            pantalla.ErrorSesion += codigo => codigoSesion = codigo;
            await pantalla.ConfirmarGestionAccesoCommand.ExecuteAsync(null);
            await pantalla.ConfirmarGestionAccesoCommand.ExecuteAsync(null);

            Assert.Equal(fallos + 1, transporte.Solicitudes.Count);
            Assert.Single(transporte.Solicitudes.Select(s => s.ComandoId).Distinct());
            if (sinSesion)
            {
                Assert.Equal("E-SEG-SESION", codigoSesion);
                Assert.Equal("El servicio rechazó la sesión de prueba.", pantalla.Mensaje);
                Assert.False(canal.VerificacionPendiente);
            }
            else
            {
                Assert.Contains("Estado: Activo", pantalla.Mensaje);
            }
        });

    private sealed record SolicitudCapturada(string ComandoId, string UsuarioId, int Accion, string FechaBaja);

    private sealed class TransporteGestionAcceso(string estado, int fallos = 0, bool sinSesion = false) : HttpMessageHandler
    {
        public List<SolicitudCapturada> Solicitudes { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.EndsWith("/GestionarAccesoUsuario", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            if (sinSesion)
            {
                Assert.False(request.Headers.Contains("sicafin-sesion"));
            }
            else
            {
                Assert.Equal("sesion-de-prueba", Assert.Single(request.Headers.GetValues("sicafin-sesion")));
            }

            var cuerpo = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            var solicitud = LeerSolicitud(cuerpo.AsSpan(5).ToArray());
            Solicitudes.Add(solicitud);
            if (Solicitudes.Count <= fallos)
            {
                throw new RpcException(new Status(StatusCode.Unavailable, "Fallo transitorio de prueba"));
            }

            var payload = EscribirRespuesta(solicitud, estado, sinSesion);
            var bytes = new byte[5 + payload.Length];
            BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(1, 4), payload.Length);
            payload.CopyTo(bytes, 5);
            var respuesta = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Version = HttpVersion.Version20,
                Content = new ByteArrayContent(bytes),
            };
            respuesta.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
            respuesta.TrailingHeaders.Add("grpc-status", "0");
            return respuesta;
        }

        private static SolicitudCapturada LeerSolicitud(byte[] payload)
        {
            var comandoId = string.Empty;
            var usuarioId = string.Empty;
            var accion = 0;
            var fechaBaja = string.Empty;
            var input = new CodedInputStream(payload);
            while (!input.IsAtEnd)
            {
                var tag = input.ReadTag();
                switch (WireFormat.GetTagFieldNumber(tag))
                {
                    case 1:
                        var subBytes = input.ReadBytes().ToByteArray();
                        var subInput = new CodedInputStream(subBytes);
                        while (!subInput.IsAtEnd)
                        {
                            var subTag = subInput.ReadTag();
                            if (WireFormat.GetTagFieldNumber(subTag) == 1)
                            {
                                comandoId = subInput.ReadString();
                            }
                            else
                            {
                                subInput.SkipLastField();
                            }
                        }

                        break;
                    case 2:
                        usuarioId = input.ReadString();
                        break;
                    case 3:
                        accion = input.ReadEnum();
                        break;
                    case 4:
                        fechaBaja = input.ReadString();
                        break;
                    default:
                        input.SkipLastField();
                        break;
                }
            }

            return new SolicitudCapturada(comandoId, usuarioId, accion, fechaBaja);
        }

        private static byte[] EscribirRespuesta(SolicitudCapturada solicitud, string estado, bool sinSesion)
        {
            using var flujo = new MemoryStream();
            using var salida = new CodedOutputStream(flujo, leaveOpen: true);

            if (!sinSesion)
            {
                salida.WriteTag(1, WireFormat.WireType.Varint);
                salida.WriteBool(true);
            }

            if (!string.IsNullOrEmpty(solicitud.UsuarioId))
            {
                salida.WriteTag(2, WireFormat.WireType.LengthDelimited);
                salida.WriteString(solicitud.UsuarioId);
            }

            salida.WriteTag(3, WireFormat.WireType.LengthDelimited);
            salida.WriteString("cuenta.prueba");

            if (!string.IsNullOrEmpty(estado))
            {
                salida.WriteTag(4, WireFormat.WireType.LengthDelimited);
                salida.WriteString(estado);
            }

            if (!string.IsNullOrEmpty(solicitud.FechaBaja))
            {
                salida.WriteTag(5, WireFormat.WireType.LengthDelimited);
                salida.WriteString(solicitud.FechaBaja);
            }

            salida.WriteTag(9, WireFormat.WireType.Varint);
            salida.WriteInt32(1);

            if (sinSesion)
            {
                using var errorFlujo = new MemoryStream();
                using (var errorSalida = new CodedOutputStream(errorFlujo, leaveOpen: true))
                {
                    errorSalida.WriteTag(1, WireFormat.WireType.LengthDelimited);
                    errorSalida.WriteString("E-SEG-SESION");
                    errorSalida.WriteTag(2, WireFormat.WireType.LengthDelimited);
                    errorSalida.WriteString("El servicio rechazó la sesión de prueba.");
                }

                salida.WriteTag(10, WireFormat.WireType.LengthDelimited);
                salida.WriteBytes(ByteString.CopyFrom(errorFlujo.ToArray()));
            }

            salida.Flush();
            return flujo.ToArray();
        }
    }
}
