using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KimarApi.Migrations
{
    /// <inheritdoc />
    public partial class AddConfiguracionFiscal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CambiosConfiguracionFiscal",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    Fecha = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EmisorAnterior = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    AmbienteAnterior = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EmisorNuevo = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    AmbienteNuevo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CambiosConfiguracionFiscal", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ConfiguracionFiscal",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    EmisorId = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Ambiente = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActualizadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConfiguracionFiscal", x => x.Id);
                    table.CheckConstraint("CK_ConfiguracionFiscal_Unica", "\"Id\" = 1");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CambiosConfiguracionFiscal");

            migrationBuilder.DropTable(
                name: "ConfiguracionFiscal");
        }
    }
}
