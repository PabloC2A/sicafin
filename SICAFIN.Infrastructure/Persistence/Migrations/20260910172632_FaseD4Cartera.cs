using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SICAFIN.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FaseD4Cartera : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CuotaRetirada",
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
                    FechaRetiro = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    CreditoId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CuotaRetirada", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CuotaRetirada_Creditos_CreditoId",
                        column: x => x.CreditoId,
                        principalTable: "Creditos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CuotaRetirada_CreditoId",
                table: "CuotaRetirada",
                column: "CreditoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CuotaRetirada");
        }
    }
}
