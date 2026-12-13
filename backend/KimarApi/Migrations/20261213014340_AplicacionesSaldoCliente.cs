using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KimarApi.Migrations
{
    /// <inheritdoc />
    public partial class AplicacionesSaldoCliente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ImputacionesPago_PagoId_CobranzaId",
                table: "ImputacionesPago");

            migrationBuilder.AddColumn<Guid>(
                name: "AplicacionSaldoId",
                table: "ImputacionesPago",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AplicacionesSaldo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PagoId = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    Creado = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Huella = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AplicacionesSaldo", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AplicacionesSaldo_PagosCliente_PagoId",
                        column: x => x.PagoId,
                        principalTable: "PagosCliente",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ImputacionesPago_AplicacionSaldoId",
                table: "ImputacionesPago",
                column: "AplicacionSaldoId");

            migrationBuilder.CreateIndex(
                name: "IX_ImputacionesPago_PagoId_CobranzaId",
                table: "ImputacionesPago",
                columns: new[] { "PagoId", "CobranzaId" });

            migrationBuilder.CreateIndex(
                name: "IX_AplicacionesSaldo_PagoId",
                table: "AplicacionesSaldo",
                column: "PagoId");

            migrationBuilder.AddForeignKey(
                name: "FK_ImputacionesPago_AplicacionesSaldo_AplicacionSaldoId",
                table: "ImputacionesPago",
                column: "AplicacionSaldoId",
                principalTable: "AplicacionesSaldo",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ImputacionesPago_AplicacionesSaldo_AplicacionSaldoId",
                table: "ImputacionesPago");

            migrationBuilder.DropTable(
                name: "AplicacionesSaldo");

            migrationBuilder.DropIndex(
                name: "IX_ImputacionesPago_AplicacionSaldoId",
                table: "ImputacionesPago");

            migrationBuilder.DropIndex(
                name: "IX_ImputacionesPago_PagoId_CobranzaId",
                table: "ImputacionesPago");

            migrationBuilder.DropColumn(
                name: "AplicacionSaldoId",
                table: "ImputacionesPago");

            migrationBuilder.CreateIndex(
                name: "IX_ImputacionesPago_PagoId_CobranzaId",
                table: "ImputacionesPago",
                columns: new[] { "PagoId", "CobranzaId" },
                unique: true);
        }
    }
}
