using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LlamitasStore.Data.Migraciones
{
    /// <inheritdoc />
    public partial class PagosEnLinea : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "datos_cifrados",
                table: "pago",
                type: "character varying(8000)",
                maxLength: 8000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "fecha_expiracion",
                table: "pago",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "id_externo",
                table: "pago",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "moneda_externa",
                table: "pago",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "monto_externo",
                table: "pago",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "motivo_rechazo",
                table: "pago",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "proveedor",
                table: "pago",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "archivo_tienda",
                columns: table => new
                {
                    clave = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    tipo_contenido = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    contenido = table.Column<byte[]>(type: "bytea", nullable: false),
                    fecha = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_archivo_tienda", x => x.clave);
                });

            migrationBuilder.CreateTable(
                name: "comprobante_pago",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    pago_id = table.Column<int>(type: "integer", nullable: false),
                    tipo_contenido = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    tamano = table.Column<int>(type: "integer", nullable: false),
                    contenido_cifrado = table.Column<byte[]>(type: "bytea", nullable: false),
                    fecha = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_comprobante_pago", x => x.id);
                    table.ForeignKey(
                        name: "FK_comprobante_pago_pago_pago_id",
                        column: x => x.pago_id,
                        principalTable: "pago",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "evento_pago",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    proveedor = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    id_evento = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    pago_id = table.Column<int>(type: "integer", nullable: true),
                    cuerpo_cifrado = table.Column<string>(type: "text", nullable: false),
                    fecha = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_evento_pago", x => x.id);
                    table.ForeignKey(
                        name: "FK_evento_pago_pago_pago_id",
                        column: x => x.pago_id,
                        principalTable: "pago",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_pago_estado_fecha",
                table: "pago",
                columns: new[] { "estado", "fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_pago_fecha_confirmacion",
                table: "pago",
                column: "fecha_confirmacion");

            migrationBuilder.CreateIndex(
                name: "IX_pago_proveedor_id_externo",
                table: "pago",
                columns: new[] { "proveedor", "id_externo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_comprobante_pago_pago_id",
                table: "comprobante_pago",
                column: "pago_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_evento_pago_pago_id",
                table: "evento_pago",
                column: "pago_id");

            migrationBuilder.CreateIndex(
                name: "IX_evento_pago_proveedor_id_evento",
                table: "evento_pago",
                columns: new[] { "proveedor", "id_evento" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "archivo_tienda");

            migrationBuilder.DropTable(
                name: "comprobante_pago");

            migrationBuilder.DropTable(
                name: "evento_pago");

            migrationBuilder.DropIndex(
                name: "IX_pago_estado_fecha",
                table: "pago");

            migrationBuilder.DropIndex(
                name: "IX_pago_fecha_confirmacion",
                table: "pago");

            migrationBuilder.DropIndex(
                name: "IX_pago_proveedor_id_externo",
                table: "pago");

            migrationBuilder.DropColumn(
                name: "datos_cifrados",
                table: "pago");

            migrationBuilder.DropColumn(
                name: "fecha_expiracion",
                table: "pago");

            migrationBuilder.DropColumn(
                name: "id_externo",
                table: "pago");

            migrationBuilder.DropColumn(
                name: "moneda_externa",
                table: "pago");

            migrationBuilder.DropColumn(
                name: "monto_externo",
                table: "pago");

            migrationBuilder.DropColumn(
                name: "motivo_rechazo",
                table: "pago");

            migrationBuilder.DropColumn(
                name: "proveedor",
                table: "pago");
        }
    }
}
