using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AsientosContables",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Numero = table.Column<int>(type: "INTEGER", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Fecha = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Detalle = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Beneficiario = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    FechaPublicacion = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Origen = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    OrigenId = table.Column<Guid>(type: "TEXT", nullable: true),
                    EsReverso = table.Column<bool>(type: "INTEGER", nullable: false),
                    AsientoOrigenId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AsientosContables", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AuditoriaComandos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UsuarioId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Accion = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Entidad = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    EntidadId = table.Column<string>(type: "TEXT", maxLength: 60, nullable: true),
                    Trama = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    AgenciaCodigo = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    FechaOperativa = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Exitoso = table.Column<bool>(type: "INTEGER", nullable: false),
                    Error = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditoriaComandos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Calendario",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Lunes = table.Column<bool>(type: "INTEGER", nullable: false),
                    Martes = table.Column<bool>(type: "INTEGER", nullable: false),
                    Miercoles = table.Column<bool>(type: "INTEGER", nullable: false),
                    Jueves = table.Column<bool>(type: "INTEGER", nullable: false),
                    Viernes = table.Column<bool>(type: "INTEGER", nullable: false),
                    Sabado = table.Column<bool>(type: "INTEGER", nullable: false),
                    Domingo = table.Column<bool>(type: "INTEGER", nullable: false),
                    TrasladaVencimiento = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Calendario", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CanastasMora",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Codigo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Orden = table.Column<int>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CanastasMora", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Cargos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Monto = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    AplicaA = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Momento = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    EsMulta = table.Column<bool>(type: "INTEGER", nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cargos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CargosCliente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClienteId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CargoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Monto = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    EsMulta = table.Column<bool>(type: "INTEGER", nullable: false),
                    FechaVencimiento = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    MontoPagado = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    MontoExonerado = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CargosCliente", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CierresContables",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SucursalId = table.Column<Guid>(type: "TEXT", nullable: false),
                    FechaCierre = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Comentario = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CerradoPor = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CierresContables", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Configuraciones",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Clave = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Valor = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Habilitada = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Configuraciones", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Creditos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    NumeroCredito = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    ClienteId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductoCreditoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SucursalId = table.Column<Guid>(type: "TEXT", nullable: false),
                    OficialId = table.Column<Guid>(type: "TEXT", nullable: true),
                    MontoSolicitado = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    MontoAprobado = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    TasaAnual = table.Column<decimal>(type: "TEXT", precision: 7, scale: 2, nullable: false),
                    TasaMoraAnual = table.Column<decimal>(type: "TEXT", precision: 7, scale: 2, nullable: false),
                    PlazoMeses = table.Column<int>(type: "INTEGER", nullable: false),
                    RequiereGarante = table.Column<bool>(type: "INTEGER", nullable: false),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    FechaSolicitud = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    FechaAprobacion = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    AprobadoPor = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    FechaDesembolso = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    MotivoRechazo = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    SaldoAFavor = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    Reestructuras = table.Column<int>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Creditos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CuentasAhorro",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    NumeroCuenta = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    ClienteId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductoAhorroId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SucursalId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TasaPactada = table.Column<decimal>(type: "TEXT", precision: 7, scale: 2, nullable: false),
                    Saldo = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    FechaApertura = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    FechaUltimoInteres = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CuentasAhorro", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CuentasAporte",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    NumeroCuenta = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    ClienteId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductoAporteId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SucursalId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ValorNominal = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    Certificados = table.Column<int>(type: "INTEGER", nullable: false),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    FechaApertura = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    ExcedentePorPagar = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CuentasAporte", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CuentasContables",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Codigo = table.Column<string>(type: "TEXT", maxLength: 15, nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Nivel = table.Column<int>(type: "INTEGER", nullable: false),
                    Posteable = table.Column<bool>(type: "INTEGER", nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    Activa = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CuentasContables", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EtiquetasMora",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreditoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RangoCodigo = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    DiasMora = table.Column<int>(type: "INTEGER", nullable: false),
                    Fecha = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EtiquetasMora", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Feriados",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Desde = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Hasta = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    TrasladaVencimientoA = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Feriados", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Fondos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fondos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GruposImpuestos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GruposImpuestos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "HistorialOficiales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreditoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    OficialAnteriorId = table.Column<Guid>(type: "TEXT", nullable: true),
                    OficialNuevoId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Fecha = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Motivo = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HistorialOficiales", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MapeosContables",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Operacion = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CuentaDebeCodigo = table.Column<string>(type: "TEXT", maxLength: 15, nullable: false),
                    CuentaHaberCodigo = table.Column<string>(type: "TEXT", maxLength: 15, nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MapeosContables", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MapeosMedioPagoCuenta",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    MedioPagoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CuentaCodigo = table.Column<string>(type: "TEXT", maxLength: 15, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MapeosMedioPagoCuenta", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MapeosProductoCanasta",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductoCreditoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CanastaId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MapeosProductoCanasta", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MediosPago",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    EsEfectivo = table.Column<bool>(type: "INTEGER", nullable: false),
                    Orden = table.Column<int>(type: "INTEGER", nullable: false),
                    Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediosPago", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Monedas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Codigo = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Decimales = table.Column<int>(type: "INTEGER", nullable: false),
                    Multiplo = table.Column<decimal>(type: "TEXT", precision: 7, scale: 4, nullable: false),
                    Activa = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Monedas", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Notificaciones",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UsuarioDestinoId = table.Column<Guid>(type: "TEXT", nullable: true),
                    SucursalId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    ReferenciaId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Mensaje = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Leida = table.Column<bool>(type: "INTEGER", nullable: false),
                    LeidaEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Fecha = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notificaciones", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PausasMora",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreditoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Desde = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Hasta = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Motivo = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PausasMora", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PeriodosContables",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Anio = table.Column<int>(type: "INTEGER", nullable: false),
                    Mes = table.Column<int>(type: "INTEGER", nullable: false),
                    Abierto = table.Column<bool>(type: "INTEGER", nullable: false),
                    FechaCierre = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CerradoPor = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PeriodosContables", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProcesosProgramados",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    ExpresionCron = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                    UltimaEjecucion = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ProximaEjecucion = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProcesosProgramados", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProductosAhorro",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    TasaInteresAnual = table.Column<decimal>(type: "TEXT", precision: 7, scale: 2, nullable: false),
                    SaldoMinimoApertura = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    PlazoMeses = table.Column<int>(type: "INTEGER", nullable: true),
                    Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductosAhorro", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProductosAporte",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    ValorNominal = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    MinimoCertificados = table.Column<int>(type: "INTEGER", nullable: false),
                    Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductosAporte", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProductosCredito",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    TasaInteresAnual = table.Column<decimal>(type: "TEXT", precision: 7, scale: 2, nullable: false),
                    TasaMoraAnual = table.Column<decimal>(type: "TEXT", precision: 7, scale: 2, nullable: false),
                    MontoMinimo = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    MontoMaximo = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    PlazoMaximoMeses = table.Column<int>(type: "INTEGER", nullable: false),
                    RequiereGarante = table.Column<bool>(type: "INTEGER", nullable: false),
                    CoberturaMinimaPorcentaje = table.Column<decimal>(type: "TEXT", precision: 5, scale: 2, nullable: false),
                    Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductosCredito", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProvisionesCartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Anio = table.Column<int>(type: "INTEGER", nullable: false),
                    Mes = table.Column<int>(type: "INTEGER", nullable: false),
                    CreditoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RangoCodigo = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Base = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    Porcentaje = table.Column<decimal>(type: "TEXT", nullable: false),
                    Monto = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    AsientoNumero = table.Column<int>(type: "INTEGER", nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProvisionesCartera", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ResumenesAnuales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Anio = table.Column<int>(type: "INTEGER", nullable: false),
                    CuentaCodigo = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    OficinaCodigo = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    MonedaCodigo = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    Debe = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    Haber = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    SaldoCierre = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResumenesAnuales", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Roles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Permisos = table.Column<string>(type: "TEXT", nullable: false),
                    Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SecuenciasAsiento",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UltimoNumero = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecuenciasAsiento", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SecuenciasCliente",
                columns: table => new
                {
                    SucursalId = table.Column<Guid>(type: "TEXT", nullable: false),
                    UltimoNumero = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecuenciasCliente", x => x.SucursalId);
                });

            migrationBuilder.CreateTable(
                name: "SecuenciasCuenta",
                columns: table => new
                {
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    SucursalId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Ultimo = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecuenciasCuenta", x => new { x.Tipo, x.SucursalId });
                });

            migrationBuilder.CreateTable(
                name: "ServiciosExternos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Endpoint = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Parametros = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    Habilitado = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiciosExternos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SolicitudesReestructura",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreditoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    MesesExtra = table.Column<int>(type: "INTEGER", nullable: false),
                    MesesGracia = table.Column<int>(type: "INTEGER", nullable: false),
                    NuevaTasaAnual = table.Column<decimal>(type: "TEXT", nullable: true),
                    Motivo = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    SolicitadoPor = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    FechaSolicitud = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    AprobadoPor = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    FechaAprobacion = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    MotivoRechazo = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SolicitudesReestructura", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Sucursales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Codigo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Direccion_Calle = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Direccion_Numero = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    Direccion_Ciudad = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Direccion_Provincia = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Activa = table.Column<bool>(type: "INTEGER", nullable: false),
                    PadreId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sucursales", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Sucursales_Sucursales_PadreId",
                        column: x => x.PadreId,
                        principalTable: "Sucursales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VerificacionesBuro",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreditoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Fuente = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Score = table.Column<int>(type: "INTEGER", nullable: true),
                    Fecha = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    RespuestaJson = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    ExigeGaranteAdicional = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VerificacionesBuro", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Partida",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CuentaCodigo = table.Column<string>(type: "TEXT", maxLength: 15, nullable: false),
                    Debe = table.Column<decimal>(type: "TEXT", nullable: false),
                    Haber = table.Column<decimal>(type: "TEXT", nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    AsientoId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Partida", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Partida_AsientosContables_AsientoId",
                        column: x => x.AsientoId,
                        principalTable: "AsientosContables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RangosMora",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Codigo = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    DiasDesde = table.Column<int>(type: "INTEGER", nullable: true),
                    DiasHasta = table.Column<int>(type: "INTEGER", nullable: true),
                    ProvisionPorcentaje = table.Column<decimal>(type: "TEXT", precision: 5, scale: 2, nullable: false),
                    CanastaId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RangosMora", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RangosMora_CanastasMora_CanastaId",
                        column: x => x.CanastaId,
                        principalTable: "CanastasMora",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AbonoCargo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Monto = table.Column<decimal>(type: "TEXT", nullable: false),
                    Fecha = table.Column<DateTime>(type: "TEXT", nullable: false),
                    MedioPagoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TurnoId = table.Column<Guid>(type: "TEXT", nullable: true),
                    UsuarioId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Motivo = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    Referencia = table.Column<string>(type: "TEXT", maxLength: 60, nullable: true),
                    Banco = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    CargoClienteId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AbonoCargo", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AbonoCargo_CargosCliente_CargoClienteId",
                        column: x => x.CargoClienteId,
                        principalTable: "CargosCliente",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CargoCredito",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CargoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Momento = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Monto = table.Column<decimal>(type: "TEXT", nullable: false),
                    MontoPagado = table.Column<decimal>(type: "TEXT", nullable: false),
                    CuotaNumero = table.Column<int>(type: "INTEGER", nullable: true),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CreditoId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CargoCredito", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CargoCredito_Creditos_CreditoId",
                        column: x => x.CreditoId,
                        principalTable: "Creditos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CuotaCredito",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Numero = table.Column<int>(type: "INTEGER", nullable: false),
                    Vencimiento = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Capital = table.Column<decimal>(type: "TEXT", nullable: false),
                    Interes = table.Column<decimal>(type: "TEXT", nullable: false),
                    CapitalPagado = table.Column<decimal>(type: "TEXT", nullable: false),
                    InteresPagado = table.Column<decimal>(type: "TEXT", nullable: false),
                    MoraPagada = table.Column<decimal>(type: "TEXT", nullable: false),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CreditoId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CuotaCredito", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CuotaCredito_Creditos_CreditoId",
                        column: x => x.CreditoId,
                        principalTable: "Creditos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GaranteCredito",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClienteId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombres = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Cedula = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    MontoGarantia = table.Column<decimal>(type: "TEXT", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    MontoEjecutado = table.Column<decimal>(type: "TEXT", nullable: false),
                    CreditoId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GaranteCredito", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GaranteCredito_Creditos_CreditoId",
                        column: x => x.CreditoId,
                        principalTable: "Creditos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GarantiaCredito",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    ValorDeclarado = table.Column<decimal>(type: "TEXT", nullable: false),
                    Avaluo = table.Column<decimal>(type: "TEXT", nullable: false),
                    FechaAvaluo = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    CoberturaPorcentaje = table.Column<decimal>(type: "TEXT", nullable: false),
                    CreditoId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GarantiaCredito", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GarantiaCredito_Creditos_CreditoId",
                        column: x => x.CreditoId,
                        principalTable: "Creditos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TransaccionCredito",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Monto = table.Column<decimal>(type: "TEXT", nullable: false),
                    Fecha = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    UsuarioId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    TurnoId = table.Column<Guid>(type: "TEXT", nullable: true),
                    MedioPagoId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Referencia = table.Column<string>(type: "TEXT", maxLength: 60, nullable: true),
                    Banco = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    ACapital = table.Column<decimal>(type: "TEXT", nullable: false),
                    AInteres = table.Column<decimal>(type: "TEXT", nullable: false),
                    AMora = table.Column<decimal>(type: "TEXT", nullable: false),
                    ACargo = table.Column<decimal>(type: "TEXT", nullable: false),
                    CreditoId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransaccionCredito", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TransaccionCredito_Creditos_CreditoId",
                        column: x => x.CreditoId,
                        principalTable: "Creditos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MovimientoAhorro",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Monto = table.Column<decimal>(type: "TEXT", nullable: false),
                    Fecha = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UsuarioId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    TurnoId = table.Column<Guid>(type: "TEXT", nullable: true),
                    MedioPagoId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Referencia = table.Column<string>(type: "TEXT", maxLength: 60, nullable: true),
                    Banco = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CuentaId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovimientoAhorro", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MovimientoAhorro_CuentasAhorro_CuentaId",
                        column: x => x.CuentaId,
                        principalTable: "CuentasAhorro",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MovimientoAporte",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Certificados = table.Column<int>(type: "INTEGER", nullable: false),
                    ValorNominal = table.Column<decimal>(type: "TEXT", nullable: false),
                    Fecha = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UsuarioId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    TurnoId = table.Column<Guid>(type: "TEXT", nullable: true),
                    MedioPagoId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Referencia = table.Column<string>(type: "TEXT", maxLength: 60, nullable: true),
                    Banco = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    CuentaId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovimientoAporte", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MovimientoAporte_CuentasAporte_CuentaId",
                        column: x => x.CuentaId,
                        principalTable: "CuentasAporte",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TramoImpuesto",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Porcentaje = table.Column<decimal>(type: "TEXT", precision: 5, scale: 2, nullable: false),
                    VigenteDesde = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    VigenteHasta = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    CuentaDebeCodigo = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    CuentaHaberCodigo = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    GrupoImpuestoId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TramoImpuesto", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TramoImpuesto_GruposImpuestos_GrupoImpuestoId",
                        column: x => x.GrupoImpuestoId,
                        principalTable: "GruposImpuestos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EjecucionesProceso",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProcesoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Inicio = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Fin = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Error = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    Parametros = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EjecucionesProceso", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EjecucionesProceso_ProcesosProgramados_ProcesoId",
                        column: x => x.ProcesoId,
                        principalTable: "ProcesosProgramados",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ParametroProceso",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Valor = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    ProcesoProgramadoId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ParametroProceso", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ParametroProceso_ProcesosProgramados_ProcesoProgramadoId",
                        column: x => x.ProcesoProgramadoId,
                        principalTable: "ProcesosProgramados",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Usuarios",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Codigo = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Nombres = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    HashClave = table.Column<string>(type: "TEXT", nullable: false),
                    Salt = table.Column<string>(type: "TEXT", nullable: false),
                    RolId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                    Bloqueado = table.Column<bool>(type: "INTEGER", nullable: false),
                    IntentosFallidos = table.Column<int>(type: "INTEGER", nullable: false),
                    UltimoAcceso = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Usuarios", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Usuarios_Roles_RolId",
                        column: x => x.RolId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PropiedadServicioExterno",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Clave = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Valor = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    EsSecreto = table.Column<bool>(type: "INTEGER", nullable: false),
                    ServicioExternoId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropiedadServicioExterno", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PropiedadServicioExterno_ServiciosExternos_ServicioExternoId",
                        column: x => x.ServicioExternoId,
                        principalTable: "ServiciosExternos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Cajas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    SucursalId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Activa = table.Column<bool>(type: "INTEGER", nullable: false),
                    VigenteDesde = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    VigenteHasta = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cajas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cajas_Sucursales_SucursalId",
                        column: x => x.SucursalId,
                        principalTable: "Sucursales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Clientes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    NumeroCliente = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    NumeroDocumento = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    TipoDocumento = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Nombres = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Apellidos = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    FechaNacimiento = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Genero = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    FechaAprobacion = table.Column<DateTime>(type: "TEXT", nullable: true),
                    AprobadoPorUsuarioId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    FechaRechazo = table.Column<DateTime>(type: "TEXT", nullable: true),
                    RechazadoPorUsuarioId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    MotivoRechazo = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    FechaCierre = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CerradoPorUsuarioId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    MotivoCierre = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    Direccion_Calle = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Direccion_Numero = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    Direccion_Ciudad = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Direccion_Provincia = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Telefono = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    Email = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Celular = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    SucursalId = table.Column<Guid>(type: "TEXT", nullable: false),
                    OficialId = table.Column<Guid>(type: "TEXT", nullable: true),
                    FechaIngreso = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Observaciones = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Clientes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Clientes_Sucursales_SucursalId",
                        column: x => x.SucursalId,
                        principalTable: "Sucursales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Personal",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombres = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Apellidos = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Cedula = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Celular = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Email = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    SucursalId = table.Column<Guid>(type: "TEXT", nullable: false),
                    EsOficialCredito = table.Column<bool>(type: "INTEGER", nullable: false),
                    Puesto = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    FechaIngreso = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    UsuarioId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Personal", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Personal_Sucursales_SucursalId",
                        column: x => x.SucursalId,
                        principalTable: "Sucursales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TurnosCaja",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CajaId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PersonalId = table.Column<Guid>(type: "TEXT", nullable: false),
                    AperturaEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    AbiertoPor = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    SaldoInicial = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    SaldoSistema = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: false),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CierreEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CerradoPor = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    SaldoConteo = table.Column<decimal>(type: "TEXT", precision: 19, scale: 2, nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TurnosCaja", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TurnosCaja_Cajas_CajaId",
                        column: x => x.CajaId,
                        principalTable: "Cajas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CambioEstadoCliente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    EstadoAnterior = table.Column<int>(type: "INTEGER", nullable: false),
                    EstadoNuevo = table.Column<int>(type: "INTEGER", nullable: false),
                    FechaCambio = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UsuarioId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Motivo = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    ClienteId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CambioEstadoCliente", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CambioEstadoCliente_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DireccionesCliente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClienteId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Calle = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Linea1 = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Linea2 = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Recinto = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Ciudad = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Provincia = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Pais = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    CodigoPostal = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    Latitud = table.Column<decimal>(type: "TEXT", nullable: true),
                    Longitud = table.Column<decimal>(type: "TEXT", nullable: true),
                    EsActiva = table.Column<bool>(type: "INTEGER", nullable: false),
                    Observacion = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DireccionesCliente", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DireccionesCliente_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FamiliaresCliente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClienteId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nombres = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Apellidos = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Parentesco = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Telefono = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    FechaNacimiento = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Genero = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    EsDependiente = table.Column<bool>(type: "INTEGER", nullable: false),
                    Ocupacion = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Observacion = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FamiliaresCliente", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FamiliaresCliente_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "IdentificadoresCliente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClienteId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TipoDocumento = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Numero = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    FechaEmision = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    FechaVencimiento = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreadoPor = table.Column<string>(type: "TEXT", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ModificadoPor = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdentificadoresCliente", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IdentificadoresCliente_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MovimientoCaja",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Monto = table.Column<decimal>(type: "TEXT", nullable: false),
                    Fecha = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    UsuarioId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    TurnoId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovimientoCaja", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MovimientoCaja_TurnosCaja_TurnoId",
                        column: x => x.TurnoId,
                        principalTable: "TurnosCaja",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AbonoCargo_CargoClienteId",
                table: "AbonoCargo",
                column: "CargoClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_AsientosContables_Numero",
                table: "AsientosContables",
                column: "Numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuditoriaComandos_FechaOperativa_Entidad",
                table: "AuditoriaComandos",
                columns: new[] { "FechaOperativa", "Entidad" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditoriaComandos_UsuarioId",
                table: "AuditoriaComandos",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_Cajas_Nombre",
                table: "Cajas",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Cajas_SucursalId",
                table: "Cajas",
                column: "SucursalId");

            migrationBuilder.CreateIndex(
                name: "IX_CambioEstadoCliente_ClienteId",
                table: "CambioEstadoCliente",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_CanastasMora_Codigo",
                table: "CanastasMora",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CargoCredito_CreditoId",
                table: "CargoCredito",
                column: "CreditoId");

            migrationBuilder.CreateIndex(
                name: "IX_Cargos_Nombre",
                table: "Cargos",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CargosCliente_ClienteId",
                table: "CargosCliente",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_CierresContables_SucursalId_FechaCierre",
                table: "CierresContables",
                columns: new[] { "SucursalId", "FechaCierre" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Clientes_NumeroCliente",
                table: "Clientes",
                column: "NumeroCliente",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Clientes_NumeroDocumento",
                table: "Clientes",
                column: "NumeroDocumento",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Clientes_SucursalId",
                table: "Clientes",
                column: "SucursalId");

            migrationBuilder.CreateIndex(
                name: "IX_Configuraciones_Clave",
                table: "Configuraciones",
                column: "Clave",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Creditos_ClienteId",
                table: "Creditos",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_Creditos_NumeroCredito",
                table: "Creditos",
                column: "NumeroCredito",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CuentasAhorro_ClienteId",
                table: "CuentasAhorro",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_CuentasAhorro_NumeroCuenta",
                table: "CuentasAhorro",
                column: "NumeroCuenta",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CuentasAporte_ClienteId",
                table: "CuentasAporte",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_CuentasAporte_NumeroCuenta",
                table: "CuentasAporte",
                column: "NumeroCuenta",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CuentasContables_Codigo",
                table: "CuentasContables",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CuotaCredito_CreditoId",
                table: "CuotaCredito",
                column: "CreditoId");

            migrationBuilder.CreateIndex(
                name: "IX_DireccionesCliente_ClienteId",
                table: "DireccionesCliente",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_EjecucionesProceso_ProcesoId",
                table: "EjecucionesProceso",
                column: "ProcesoId");

            migrationBuilder.CreateIndex(
                name: "IX_EtiquetasMora_CreditoId",
                table: "EtiquetasMora",
                column: "CreditoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FamiliaresCliente_ClienteId",
                table: "FamiliaresCliente",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_Feriados_Nombre",
                table: "Feriados",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Fondos_Nombre",
                table: "Fondos",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GaranteCredito_CreditoId",
                table: "GaranteCredito",
                column: "CreditoId");

            migrationBuilder.CreateIndex(
                name: "IX_GarantiaCredito_CreditoId",
                table: "GarantiaCredito",
                column: "CreditoId");

            migrationBuilder.CreateIndex(
                name: "IX_GruposImpuestos_Nombre",
                table: "GruposImpuestos",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HistorialOficiales_CreditoId",
                table: "HistorialOficiales",
                column: "CreditoId");

            migrationBuilder.CreateIndex(
                name: "IX_IdentificadoresCliente_ClienteId",
                table: "IdentificadoresCliente",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_IdentificadoresCliente_TipoDocumento_Numero",
                table: "IdentificadoresCliente",
                columns: new[] { "TipoDocumento", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MapeosContables_ProductoId_Operacion",
                table: "MapeosContables",
                columns: new[] { "ProductoId", "Operacion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MapeosMedioPagoCuenta_MedioPagoId",
                table: "MapeosMedioPagoCuenta",
                column: "MedioPagoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MapeosProductoCanasta_ProductoCreditoId",
                table: "MapeosProductoCanasta",
                column: "ProductoCreditoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MediosPago_Nombre",
                table: "MediosPago",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Monedas_Codigo",
                table: "Monedas",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MovimientoAhorro_CuentaId",
                table: "MovimientoAhorro",
                column: "CuentaId");

            migrationBuilder.CreateIndex(
                name: "IX_MovimientoAporte_CuentaId",
                table: "MovimientoAporte",
                column: "CuentaId");

            migrationBuilder.CreateIndex(
                name: "IX_MovimientoCaja_TurnoId",
                table: "MovimientoCaja",
                column: "TurnoId");

            migrationBuilder.CreateIndex(
                name: "IX_Notificaciones_Fecha",
                table: "Notificaciones",
                column: "Fecha");

            migrationBuilder.CreateIndex(
                name: "IX_Notificaciones_SucursalId_Leida",
                table: "Notificaciones",
                columns: new[] { "SucursalId", "Leida" });

            migrationBuilder.CreateIndex(
                name: "IX_ParametroProceso_ProcesoProgramadoId",
                table: "ParametroProceso",
                column: "ProcesoProgramadoId");

            migrationBuilder.CreateIndex(
                name: "IX_Partida_AsientoId",
                table: "Partida",
                column: "AsientoId");

            migrationBuilder.CreateIndex(
                name: "IX_PausasMora_CreditoId",
                table: "PausasMora",
                column: "CreditoId");

            migrationBuilder.CreateIndex(
                name: "IX_PeriodosContables_Anio_Mes",
                table: "PeriodosContables",
                columns: new[] { "Anio", "Mes" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Personal_Cedula",
                table: "Personal",
                column: "Cedula",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Personal_Celular",
                table: "Personal",
                column: "Celular",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Personal_SucursalId",
                table: "Personal",
                column: "SucursalId");

            migrationBuilder.CreateIndex(
                name: "IX_ProcesosProgramados_Nombre",
                table: "ProcesosProgramados",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductosAhorro_Nombre",
                table: "ProductosAhorro",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductosAporte_Nombre",
                table: "ProductosAporte",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductosCredito_Nombre",
                table: "ProductosCredito",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PropiedadServicioExterno_ServicioExternoId",
                table: "PropiedadServicioExterno",
                column: "ServicioExternoId");

            migrationBuilder.CreateIndex(
                name: "IX_ProvisionesCartera_Anio_Mes_CreditoId",
                table: "ProvisionesCartera",
                columns: new[] { "Anio", "Mes", "CreditoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RangosMora_CanastaId",
                table: "RangosMora",
                column: "CanastaId");

            migrationBuilder.CreateIndex(
                name: "IX_RangosMora_Codigo",
                table: "RangosMora",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ResumenesAnuales_Anio_CuentaCodigo_OficinaCodigo",
                table: "ResumenesAnuales",
                columns: new[] { "Anio", "CuentaCodigo", "OficinaCodigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Roles_Nombre",
                table: "Roles",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiciosExternos_Nombre",
                table: "ServiciosExternos",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SolicitudesReestructura_CreditoId",
                table: "SolicitudesReestructura",
                column: "CreditoId");

            migrationBuilder.CreateIndex(
                name: "IX_Sucursales_Codigo",
                table: "Sucursales",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sucursales_PadreId",
                table: "Sucursales",
                column: "PadreId");

            migrationBuilder.CreateIndex(
                name: "IX_TramoImpuesto_GrupoImpuestoId",
                table: "TramoImpuesto",
                column: "GrupoImpuestoId");

            migrationBuilder.CreateIndex(
                name: "IX_TransaccionCredito_CreditoId",
                table: "TransaccionCredito",
                column: "CreditoId");

            migrationBuilder.CreateIndex(
                name: "IX_TurnosCaja_CajaId",
                table: "TurnosCaja",
                column: "CajaId");

            migrationBuilder.CreateIndex(
                name: "IX_Usuarios_Codigo",
                table: "Usuarios",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Usuarios_RolId",
                table: "Usuarios",
                column: "RolId");

            migrationBuilder.CreateIndex(
                name: "IX_VerificacionesBuro_CreditoId",
                table: "VerificacionesBuro",
                column: "CreditoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AbonoCargo");

            migrationBuilder.DropTable(
                name: "AuditoriaComandos");

            migrationBuilder.DropTable(
                name: "Calendario");

            migrationBuilder.DropTable(
                name: "CambioEstadoCliente");

            migrationBuilder.DropTable(
                name: "CargoCredito");

            migrationBuilder.DropTable(
                name: "Cargos");

            migrationBuilder.DropTable(
                name: "CierresContables");

            migrationBuilder.DropTable(
                name: "Configuraciones");

            migrationBuilder.DropTable(
                name: "CuentasContables");

            migrationBuilder.DropTable(
                name: "CuotaCredito");

            migrationBuilder.DropTable(
                name: "DireccionesCliente");

            migrationBuilder.DropTable(
                name: "EjecucionesProceso");

            migrationBuilder.DropTable(
                name: "EtiquetasMora");

            migrationBuilder.DropTable(
                name: "FamiliaresCliente");

            migrationBuilder.DropTable(
                name: "Feriados");

            migrationBuilder.DropTable(
                name: "Fondos");

            migrationBuilder.DropTable(
                name: "GaranteCredito");

            migrationBuilder.DropTable(
                name: "GarantiaCredito");

            migrationBuilder.DropTable(
                name: "HistorialOficiales");

            migrationBuilder.DropTable(
                name: "IdentificadoresCliente");

            migrationBuilder.DropTable(
                name: "MapeosContables");

            migrationBuilder.DropTable(
                name: "MapeosMedioPagoCuenta");

            migrationBuilder.DropTable(
                name: "MapeosProductoCanasta");

            migrationBuilder.DropTable(
                name: "MediosPago");

            migrationBuilder.DropTable(
                name: "Monedas");

            migrationBuilder.DropTable(
                name: "MovimientoAhorro");

            migrationBuilder.DropTable(
                name: "MovimientoAporte");

            migrationBuilder.DropTable(
                name: "MovimientoCaja");

            migrationBuilder.DropTable(
                name: "Notificaciones");

            migrationBuilder.DropTable(
                name: "ParametroProceso");

            migrationBuilder.DropTable(
                name: "Partida");

            migrationBuilder.DropTable(
                name: "PausasMora");

            migrationBuilder.DropTable(
                name: "PeriodosContables");

            migrationBuilder.DropTable(
                name: "Personal");

            migrationBuilder.DropTable(
                name: "ProductosAhorro");

            migrationBuilder.DropTable(
                name: "ProductosAporte");

            migrationBuilder.DropTable(
                name: "ProductosCredito");

            migrationBuilder.DropTable(
                name: "PropiedadServicioExterno");

            migrationBuilder.DropTable(
                name: "ProvisionesCartera");

            migrationBuilder.DropTable(
                name: "RangosMora");

            migrationBuilder.DropTable(
                name: "ResumenesAnuales");

            migrationBuilder.DropTable(
                name: "SecuenciasAsiento");

            migrationBuilder.DropTable(
                name: "SecuenciasCliente");

            migrationBuilder.DropTable(
                name: "SecuenciasCuenta");

            migrationBuilder.DropTable(
                name: "SolicitudesReestructura");

            migrationBuilder.DropTable(
                name: "TramoImpuesto");

            migrationBuilder.DropTable(
                name: "TransaccionCredito");

            migrationBuilder.DropTable(
                name: "Usuarios");

            migrationBuilder.DropTable(
                name: "VerificacionesBuro");

            migrationBuilder.DropTable(
                name: "CargosCliente");

            migrationBuilder.DropTable(
                name: "Clientes");

            migrationBuilder.DropTable(
                name: "CuentasAhorro");

            migrationBuilder.DropTable(
                name: "CuentasAporte");

            migrationBuilder.DropTable(
                name: "TurnosCaja");

            migrationBuilder.DropTable(
                name: "ProcesosProgramados");

            migrationBuilder.DropTable(
                name: "AsientosContables");

            migrationBuilder.DropTable(
                name: "ServiciosExternos");

            migrationBuilder.DropTable(
                name: "CanastasMora");

            migrationBuilder.DropTable(
                name: "GruposImpuestos");

            migrationBuilder.DropTable(
                name: "Creditos");

            migrationBuilder.DropTable(
                name: "Roles");

            migrationBuilder.DropTable(
                name: "Cajas");

            migrationBuilder.DropTable(
                name: "Sucursales");
        }
    }
}
