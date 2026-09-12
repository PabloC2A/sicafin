using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FaseD7Integridad : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Cajas_Sucursales_SucursalId",
                table: "Cajas");

            migrationBuilder.DropForeignKey(
                name: "FK_Clientes_Sucursales_SucursalId",
                table: "Clientes");

            migrationBuilder.DropForeignKey(
                name: "FK_EjecucionesProceso_ProcesosProgramados_ProcesoId",
                table: "EjecucionesProceso");

            migrationBuilder.DropForeignKey(
                name: "FK_Personal_Sucursales_SucursalId",
                table: "Personal");

            migrationBuilder.DropForeignKey(
                name: "FK_RangosMora_CanastasMora_CanastaId",
                table: "RangosMora");

            migrationBuilder.DropForeignKey(
                name: "FK_TurnosCaja_Cajas_CajaId",
                table: "TurnosCaja");

            migrationBuilder.DropForeignKey(
                name: "FK_Usuarios_Roles_RolId",
                table: "Usuarios");

            migrationBuilder.DropIndex(
                name: "IX_ResumenesAnuales_Anio_CuentaCodigo_OficinaCodigo",
                table: "ResumenesAnuales");

            migrationBuilder.AlterColumn<string>(
                name: "EstadoNuevo",
                table: "CambioEstadoCliente",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(int),
                oldType: "INTEGER");

            migrationBuilder.AlterColumn<string>(
                name: "EstadoAnterior",
                table: "CambioEstadoCliente",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(int),
                oldType: "INTEGER");

            migrationBuilder.CreateIndex(
                name: "IX_ResumenesAnuales_Anio_CuentaCodigo_OficinaCodigo_MonedaCodigo",
                table: "ResumenesAnuales",
                columns: new[] { "Anio", "CuentaCodigo", "OficinaCodigo", "MonedaCodigo" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Cajas_Sucursales_SucursalId",
                table: "Cajas",
                column: "SucursalId",
                principalTable: "Sucursales",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Clientes_Sucursales_SucursalId",
                table: "Clientes",
                column: "SucursalId",
                principalTable: "Sucursales",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EjecucionesProceso_ProcesosProgramados_ProcesoId",
                table: "EjecucionesProceso",
                column: "ProcesoId",
                principalTable: "ProcesosProgramados",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Personal_Sucursales_SucursalId",
                table: "Personal",
                column: "SucursalId",
                principalTable: "Sucursales",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RangosMora_CanastasMora_CanastaId",
                table: "RangosMora",
                column: "CanastaId",
                principalTable: "CanastasMora",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TurnosCaja_Cajas_CajaId",
                table: "TurnosCaja",
                column: "CajaId",
                principalTable: "Cajas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Usuarios_Roles_RolId",
                table: "Usuarios",
                column: "RolId",
                principalTable: "Roles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Cajas_Sucursales_SucursalId",
                table: "Cajas");

            migrationBuilder.DropForeignKey(
                name: "FK_Clientes_Sucursales_SucursalId",
                table: "Clientes");

            migrationBuilder.DropForeignKey(
                name: "FK_EjecucionesProceso_ProcesosProgramados_ProcesoId",
                table: "EjecucionesProceso");

            migrationBuilder.DropForeignKey(
                name: "FK_Personal_Sucursales_SucursalId",
                table: "Personal");

            migrationBuilder.DropForeignKey(
                name: "FK_RangosMora_CanastasMora_CanastaId",
                table: "RangosMora");

            migrationBuilder.DropForeignKey(
                name: "FK_TurnosCaja_Cajas_CajaId",
                table: "TurnosCaja");

            migrationBuilder.DropForeignKey(
                name: "FK_Usuarios_Roles_RolId",
                table: "Usuarios");

            migrationBuilder.DropIndex(
                name: "IX_ResumenesAnuales_Anio_CuentaCodigo_OficinaCodigo_MonedaCodigo",
                table: "ResumenesAnuales");

            migrationBuilder.AlterColumn<int>(
                name: "EstadoNuevo",
                table: "CambioEstadoCliente",
                type: "INTEGER",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldMaxLength: 20);

            migrationBuilder.AlterColumn<int>(
                name: "EstadoAnterior",
                table: "CambioEstadoCliente",
                type: "INTEGER",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldMaxLength: 20);

            migrationBuilder.CreateIndex(
                name: "IX_ResumenesAnuales_Anio_CuentaCodigo_OficinaCodigo",
                table: "ResumenesAnuales",
                columns: new[] { "Anio", "CuentaCodigo", "OficinaCodigo" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Cajas_Sucursales_SucursalId",
                table: "Cajas",
                column: "SucursalId",
                principalTable: "Sucursales",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Clientes_Sucursales_SucursalId",
                table: "Clientes",
                column: "SucursalId",
                principalTable: "Sucursales",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EjecucionesProceso_ProcesosProgramados_ProcesoId",
                table: "EjecucionesProceso",
                column: "ProcesoId",
                principalTable: "ProcesosProgramados",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Personal_Sucursales_SucursalId",
                table: "Personal",
                column: "SucursalId",
                principalTable: "Sucursales",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RangosMora_CanastasMora_CanastaId",
                table: "RangosMora",
                column: "CanastaId",
                principalTable: "CanastasMora",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TurnosCaja_Cajas_CajaId",
                table: "TurnosCaja",
                column: "CajaId",
                principalTable: "Cajas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Usuarios_Roles_RolId",
                table: "Usuarios",
                column: "RolId",
                principalTable: "Roles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
