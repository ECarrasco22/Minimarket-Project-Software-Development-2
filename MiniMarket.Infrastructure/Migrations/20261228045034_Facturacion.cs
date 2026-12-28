using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniMarket.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Facturacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Ncf",
                table: "Ventas",
                type: "nvarchar(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NombreFiscal",
                table: "Ventas",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RncCliente",
                table: "Ventas",
                type: "nvarchar(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TipoComprobante",
                table: "Ventas",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "VenceNcf",
                table: "Ventas",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Rnc",
                table: "Tiendas",
                type: "nvarchar(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TasaItbis",
                table: "Productos",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "General");

            migrationBuilder.AddColumn<decimal>(
                name: "Itbis",
                table: "DetallesVenta",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PorcentajeItbis",
                table: "DetallesVenta",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SecuenciasComprobantes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Tipo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Desde = table.Column<int>(type: "int", nullable: false),
                    Hasta = table.Column<int>(type: "int", nullable: false),
                    Siguiente = table.Column<int>(type: "int", nullable: false),
                    Vence = table.Column<DateOnly>(type: "date", nullable: true),
                    TiendaId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecuenciasComprobantes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Ventas_TiendaId_Ncf",
                table: "Ventas",
                columns: new[] { "TiendaId", "Ncf" },
                unique: true,
                filter: "[Ncf] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SecuenciasComprobantes_TiendaId_Tipo",
                table: "SecuenciasComprobantes",
                columns: new[] { "TiendaId", "Tipo" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SecuenciasComprobantes");

            migrationBuilder.DropIndex(
                name: "IX_Ventas_TiendaId_Ncf",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "Ncf",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "NombreFiscal",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "RncCliente",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "TipoComprobante",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "VenceNcf",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "Rnc",
                table: "Tiendas");

            migrationBuilder.DropColumn(
                name: "TasaItbis",
                table: "Productos");

            migrationBuilder.DropColumn(
                name: "Itbis",
                table: "DetallesVenta");

            migrationBuilder.DropColumn(
                name: "PorcentajeItbis",
                table: "DetallesVenta");
        }
    }
}
