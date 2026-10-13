using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Ninguna operación asienta ya por código de operación: ahorro, crédito y aportes usan los roles de su producto y las
    /// actividades financieras de la organización. La tabla de mapeos globales deja de ser parte del modelo, pero no se
    /// borra: se renombra para que el contador pueda consultar lo que tenía configurado al definir los roles de sus
    /// productos. Ninguna parte de la aplicación la lee ni la escribe.
    /// </summary>
    /// <inheritdoc />
    public partial class RetiroDeMapeosContablesGlobales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "MapeosContables",
                newName: "MapeosContablesRetirados");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "MapeosContablesRetirados",
                newName: "MapeosContables");
        }
    }
}
