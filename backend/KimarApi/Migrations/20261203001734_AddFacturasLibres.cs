using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KimarApi.Migrations
{
    /// <inheritdoc />
    public partial class AddFacturasLibres : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "ClienteId",
                table: "ComprobantesFiscales",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "AccionRevision",
                table: "ComprobantesFiscales",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ConfirmadoEn",
                table: "ComprobantesFiscales",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Moneda",
                table: "ComprobantesFiscales",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "PES");

            migrationBuilder.AddColumn<Guid>(
                name: "OperacionLibreId",
                table: "ComprobantesFiscales",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Origen",
                table: "ComprobantesFiscales",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "venta");

            migrationBuilder.AddColumn<int>(
                name: "ReceptorCondicionIva",
                table: "ComprobantesFiscales",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReceptorCuit",
                table: "ComprobantesFiscales",
                type: "character varying(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReceptorDomicilio",
                table: "ComprobantesFiscales",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReceptorRazonSocial",
                table: "ComprobantesFiscales",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RevisionOrigenId",
                table: "ComprobantesFiscales",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RenglonesFiscalesLibres",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ComprobanteFiscalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Orden = table.Column<int>(type: "integer", nullable: false),
                    ProductoId = table.Column<Guid>(type: "uuid", nullable: true),
                    Descripcion = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Unidad = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Cantidad = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Precio = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Alicuota = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Neto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Iva = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RenglonesFiscalesLibres", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RenglonesFiscalesLibres_ComprobantesFiscales_ComprobanteFis~",
                        column: x => x.ComprobanteFiscalId,
                        principalTable: "ComprobantesFiscales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ComprobantesFiscales_OperacionLibreId",
                table: "ComprobantesFiscales",
                column: "OperacionLibreId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ComprobantesFiscales_Origen_Fecha",
                table: "ComprobantesFiscales",
                columns: new[] { "Origen", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_ComprobantesFiscales_ReceptorCuit",
                table: "ComprobantesFiscales",
                column: "ReceptorCuit");

            migrationBuilder.CreateIndex(
                name: "IX_RenglonesFiscalesLibres_ComprobanteFiscalId_Orden",
                table: "RenglonesFiscalesLibres",
                columns: new[] { "ComprobanteFiscalId", "Orden" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RenglonesFiscalesLibres_ProductoId",
                table: "RenglonesFiscalesLibres",
                column: "ProductoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RenglonesFiscalesLibres");

            migrationBuilder.DropIndex(
                name: "IX_ComprobantesFiscales_OperacionLibreId",
                table: "ComprobantesFiscales");

            migrationBuilder.DropIndex(
                name: "IX_ComprobantesFiscales_Origen_Fecha",
                table: "ComprobantesFiscales");

            migrationBuilder.DropIndex(
                name: "IX_ComprobantesFiscales_ReceptorCuit",
                table: "ComprobantesFiscales");

            migrationBuilder.DropColumn(
                name: "AccionRevision",
                table: "ComprobantesFiscales");

            migrationBuilder.DropColumn(
                name: "ConfirmadoEn",
                table: "ComprobantesFiscales");

            migrationBuilder.DropColumn(
                name: "Moneda",
                table: "ComprobantesFiscales");

            migrationBuilder.DropColumn(
                name: "OperacionLibreId",
                table: "ComprobantesFiscales");

            migrationBuilder.DropColumn(
                name: "Origen",
                table: "ComprobantesFiscales");

            migrationBuilder.DropColumn(
                name: "ReceptorCondicionIva",
                table: "ComprobantesFiscales");

            migrationBuilder.DropColumn(
                name: "ReceptorCuit",
                table: "ComprobantesFiscales");

            migrationBuilder.DropColumn(
                name: "ReceptorDomicilio",
                table: "ComprobantesFiscales");

            migrationBuilder.DropColumn(
                name: "ReceptorRazonSocial",
                table: "ComprobantesFiscales");

            migrationBuilder.DropColumn(
                name: "RevisionOrigenId",
                table: "ComprobantesFiscales");

            migrationBuilder.AlterColumn<Guid>(
                name: "ClienteId",
                table: "ComprobantesFiscales",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
