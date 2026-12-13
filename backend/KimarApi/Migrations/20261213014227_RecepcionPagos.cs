using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KimarApi.Migrations
{
    /// <inheritdoc />
    public partial class RecepcionPagos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaIngreso",
                table: "PagosCliente",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaAplicacion",
                table: "ImputacionesPago",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "UsuarioId",
                table: "ImputacionesPago",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RecepcionesPago",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Numero = table.Column<long>(type: "bigint", nullable: false),
                    OperacionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Huella = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ClienteId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClienteNombre = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    ReceptorId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReceptorNombre = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    Creado = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    FormaPago = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Observaciones = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ConfirmadorId = table.Column<Guid>(type: "uuid", nullable: true),
                    ConfirmadorNombre = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Confirmado = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AnuladorId = table.Column<Guid>(type: "uuid", nullable: true),
                    AnuladorNombre = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Anulado = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    MotivoAnulacion = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    PagoId = table.Column<Guid>(type: "uuid", nullable: true),
                    Foto = table.Column<byte[]>(type: "bytea", nullable: true),
                    FotoContentType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecepcionesPago", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecepcionesPago_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecepcionesPago_PagosCliente_PagoId",
                        column: x => x.PagoId,
                        principalTable: "PagosCliente",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecepcionesPago_Usuarios_ReceptorId",
                        column: x => x.ReceptorId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RecepcionesPago_ClienteId",
                table: "RecepcionesPago",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_RecepcionesPago_Numero",
                table: "RecepcionesPago",
                column: "Numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecepcionesPago_OperacionId",
                table: "RecepcionesPago",
                column: "OperacionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecepcionesPago_PagoId",
                table: "RecepcionesPago",
                column: "PagoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecepcionesPago_ReceptorId_Estado_Fecha",
                table: "RecepcionesPago",
                columns: new[] { "ReceptorId", "Estado", "Fecha" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RecepcionesPago");

            migrationBuilder.DropColumn(
                name: "FechaIngreso",
                table: "PagosCliente");

            migrationBuilder.DropColumn(
                name: "FechaAplicacion",
                table: "ImputacionesPago");

            migrationBuilder.DropColumn(
                name: "UsuarioId",
                table: "ImputacionesPago");
        }
    }
}
