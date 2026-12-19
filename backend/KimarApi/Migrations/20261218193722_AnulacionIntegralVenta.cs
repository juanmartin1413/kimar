using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KimarApi.Migrations
{
    /// <inheritdoc />
    public partial class AnulacionIntegralVenta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AnuladaEn",
                table: "Ventas",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RevertidaEn",
                table: "ImputacionesPago",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AnulacionesVenta",
                columns: table => new
                {
                    VentaId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperacionId = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    Responsable = table.Column<string>(type: "text", nullable: false),
                    Motivo = table.Column<string>(type: "text", nullable: false),
                    Observaciones = table.Column<string>(type: "text", nullable: false),
                    NcExterna = table.Column<string>(type: "text", nullable: true),
                    FechaHecho = table.Column<DateOnly>(type: "date", nullable: false),
                    Liberado = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DeudaCancelada = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    HistorialJson = table.Column<string>(type: "text", nullable: false),
                    Huella = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnulacionesVenta", x => x.VentaId);
                    table.ForeignKey(
                        name: "FK_AnulacionesVenta_Ventas_VentaId",
                        column: x => x.VentaId,
                        principalTable: "Ventas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AnulacionesVenta_OperacionId",
                table: "AnulacionesVenta",
                column: "OperacionId",
                unique: true);

            // Reconocer NC comerciales autorizadas sin tocar saldos, stock ni documentos históricos.
            migrationBuilder.Sql("""
                INSERT INTO "AnulacionesVenta" ("VentaId","OperacionId","UsuarioId","Responsable","Motivo","Observaciones",
                    "FechaHecho","Liberado","DeudaCancelada","HistorialJson","Huella")
                SELECT DISTINCT ON (v."Id") v."Id",c."Id",c."UsuarioId",COALESCE(u."Nombre",'Histórico'),
                    COALESCE(c."Motivo",'NC histórica'),'Anulación previa. Conciliar pagos y stock antes de registrar devoluciones.',
                    c."Fecha",0,GREATEST(0,v."Total"-COALESCE((SELECT SUM(i."Monto") FROM "ImputacionesPago" i
                        JOIN "Cobranzas" b ON b."Id"=i."CobranzaId" WHERE b."VentaId"=v."Id"),0)),'[]','historica'
                FROM "Ventas" v JOIN "ComprobantesFiscales" c ON c."VentaId"=v."Id"
                LEFT JOIN "Usuarios" u ON u."Id"=c."UsuarioId"
                WHERE c."Tipo"=3 AND c."Estado"='autorizado' AND c."EfectoComercial"='anular_venta'
                ORDER BY v."Id",c."FechaCreacion" DESC;
                UPDATE "Ventas" v SET "AnuladaEn"=COALESCE(c."AutorizadoEn",c."FechaCreacion")
                FROM "AnulacionesVenta" a JOIN "ComprobantesFiscales" c ON c."Id"=a."OperacionId" WHERE a."VentaId"=v."Id";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnulacionesVenta");

            migrationBuilder.DropColumn(
                name: "AnuladaEn",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "RevertidaEn",
                table: "ImputacionesPago");
        }
    }
}
