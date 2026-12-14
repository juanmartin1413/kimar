using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KimarApi.Migrations
{
    /// <inheritdoc />
    public partial class AddEnviosComprobantes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EnviosComprobantes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ComprobanteFiscalId = table.Column<Guid>(type: "uuid", nullable: false),
                    IntentoAutomatico = table.Column<int>(type: "integer", nullable: true),
                    Email = table.Column<string>(type: "text", nullable: true),
                    Estado = table.Column<string>(type: "text", nullable: false),
                    Programado = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Procesado = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: true),
                    CopiaDe = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EnviosComprobantes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EnviosComprobantes_ComprobantesFiscales_ComprobanteFiscalId",
                        column: x => x.ComprobanteFiscalId,
                        principalTable: "ComprobantesFiscales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EnviosComprobantes_ComprobanteFiscalId_IntentoAutomatico",
                table: "EnviosComprobantes",
                columns: new[] { "ComprobanteFiscalId", "IntentoAutomatico" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EnviosComprobantes_Estado_Programado",
                table: "EnviosComprobantes",
                columns: new[] { "Estado", "Programado" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EnviosComprobantes");
        }
    }
}
