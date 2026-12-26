using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniMarket.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class IndiceUnicoCategoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Categorias_TiendaId_Nombre",
                table: "Categorias",
                columns: new[] { "TiendaId", "Nombre" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Categorias_TiendaId_Nombre",
                table: "Categorias");
        }
    }
}
