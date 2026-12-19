using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KimarApi.Migrations
{
    /// <inheritdoc />
    public partial class DeudasYGrupos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "ClienteId",
                table: "RecepcionesPago",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "GrupoId",
                table: "RecepcionesPago",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "ClienteId",
                table: "PagosCliente",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "GrupoId",
                table: "PagosCliente",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DetalleExterno",
                table: "Cobranzas",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FacturaExterna",
                table: "Cobranzas",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FacturaLibreId",
                table: "Cobranzas",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaOperacion",
                table: "Cobranzas",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PagadoHistorico",
                table: "Cobranzas",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "RemitoExterno",
                table: "Cobranzas",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RevisionId",
                table: "Cobranzas",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GruposCobranza",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Nombre = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GruposCobranza", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RevisionesDeuda",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CobranzaId = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    Registro = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Datos = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RevisionesDeuda", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RevisionesDeuda_Cobranzas_CobranzaId",
                        column: x => x.CobranzaId,
                        principalTable: "Cobranzas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MiembrosCobranza",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GrupoCobranzaId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClienteId = table.Column<Guid>(type: "uuid", nullable: false),
                    Desde = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Hasta = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MiembrosCobranza", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MiembrosCobranza_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MiembrosCobranza_GruposCobranza_GrupoCobranzaId",
                        column: x => x.GrupoCobranzaId,
                        principalTable: "GruposCobranza",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RecepcionesPago_GrupoId",
                table: "RecepcionesPago",
                column: "GrupoId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_RecepcionTitular",
                table: "RecepcionesPago",
                sql: "num_nonnulls(\"ClienteId\", \"GrupoId\") = 1");

            migrationBuilder.CreateIndex(
                name: "IX_PagosCliente_GrupoId",
                table: "PagosCliente",
                column: "GrupoId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PagoTitular",
                table: "PagosCliente",
                sql: "num_nonnulls(\"ClienteId\", \"GrupoId\") = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Cobranzas_FacturaLibreId",
                table: "Cobranzas",
                column: "FacturaLibreId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GruposCobranza_Nombre",
                table: "GruposCobranza",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MiembrosCobranza_ClienteId",
                table: "MiembrosCobranza",
                column: "ClienteId",
                unique: true,
                filter: "\"Hasta\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MiembrosCobranza_GrupoCobranzaId",
                table: "MiembrosCobranza",
                column: "GrupoCobranzaId");

            migrationBuilder.CreateIndex(
                name: "IX_RevisionesDeuda_CobranzaId",
                table: "RevisionesDeuda",
                column: "CobranzaId");

            migrationBuilder.AddForeignKey(
                name: "FK_Cobranzas_ComprobantesFiscales_FacturaLibreId",
                table: "Cobranzas",
                column: "FacturaLibreId",
                principalTable: "ComprobantesFiscales",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PagosCliente_GruposCobranza_GrupoId",
                table: "PagosCliente",
                column: "GrupoId",
                principalTable: "GruposCobranza",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_RecepcionesPago_GruposCobranza_GrupoId",
                table: "RecepcionesPago",
                column: "GrupoId",
                principalTable: "GruposCobranza",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Cobranzas_ComprobantesFiscales_FacturaLibreId",
                table: "Cobranzas");

            migrationBuilder.DropForeignKey(
                name: "FK_PagosCliente_GruposCobranza_GrupoId",
                table: "PagosCliente");

            migrationBuilder.DropForeignKey(
                name: "FK_RecepcionesPago_GruposCobranza_GrupoId",
                table: "RecepcionesPago");

            migrationBuilder.DropTable(
                name: "MiembrosCobranza");

            migrationBuilder.DropTable(
                name: "RevisionesDeuda");

            migrationBuilder.DropTable(
                name: "GruposCobranza");

            migrationBuilder.DropIndex(
                name: "IX_RecepcionesPago_GrupoId",
                table: "RecepcionesPago");

            migrationBuilder.DropCheckConstraint(
                name: "CK_RecepcionTitular",
                table: "RecepcionesPago");

            migrationBuilder.DropIndex(
                name: "IX_PagosCliente_GrupoId",
                table: "PagosCliente");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PagoTitular",
                table: "PagosCliente");

            migrationBuilder.DropIndex(
                name: "IX_Cobranzas_FacturaLibreId",
                table: "Cobranzas");

            migrationBuilder.DropColumn(
                name: "GrupoId",
                table: "RecepcionesPago");

            migrationBuilder.DropColumn(
                name: "GrupoId",
                table: "PagosCliente");

            migrationBuilder.DropColumn(
                name: "DetalleExterno",
                table: "Cobranzas");

            migrationBuilder.DropColumn(
                name: "FacturaExterna",
                table: "Cobranzas");

            migrationBuilder.DropColumn(
                name: "FacturaLibreId",
                table: "Cobranzas");

            migrationBuilder.DropColumn(
                name: "FechaOperacion",
                table: "Cobranzas");

            migrationBuilder.DropColumn(
                name: "PagadoHistorico",
                table: "Cobranzas");

            migrationBuilder.DropColumn(
                name: "RemitoExterno",
                table: "Cobranzas");

            migrationBuilder.DropColumn(
                name: "RevisionId",
                table: "Cobranzas");

            migrationBuilder.AlterColumn<Guid>(
                name: "ClienteId",
                table: "RecepcionesPago",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "ClienteId",
                table: "PagosCliente",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
