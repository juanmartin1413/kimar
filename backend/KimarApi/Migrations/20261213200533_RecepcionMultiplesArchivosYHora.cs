using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KimarApi.Migrations
{
    /// <inheritdoc />
    public partial class RecepcionMultiplesArchivosYHora : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<TimeOnly>(
                name: "Hora",
                table: "RecepcionesPago",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RecepcionPagoArchivos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RecepcionPagoId = table.Column<Guid>(type: "uuid", nullable: false),
                    Orden = table.Column<int>(type: "integer", nullable: false),
                    ContentType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Contenido = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecepcionPagoArchivos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecepcionPagoArchivos_RecepcionesPago_RecepcionPagoId",
                        column: x => x.RecepcionPagoId,
                        principalTable: "RecepcionesPago",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RecepcionPagoArchivos_RecepcionPagoId_Orden",
                table: "RecepcionPagoArchivos",
                columns: new[] { "RecepcionPagoId", "Orden" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RecepcionPagoArchivos");

            migrationBuilder.DropColumn(
                name: "Hora",
                table: "RecepcionesPago");
        }
    }
}
