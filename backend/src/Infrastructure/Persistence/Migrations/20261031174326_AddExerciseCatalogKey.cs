using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymSaaS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddExerciseCatalogKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Las dos columnas nacen nulas y la migracion no las rellena: la huella es un SHA-256 del
            // contenido calculado en C# (ExerciseCatalogSync), que SQL no puede reproducir. El sembrador las
            // completa en el primer arranque, ligando cada copia vieja a su ficha por nombre.
            migrationBuilder.AddColumn<string>(
                name: "CatalogHash",
                table: "Exercises",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CatalogKey",
                table: "Exercises",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Exercises_TenantId_CatalogKey",
                table: "Exercises",
                columns: new[] { "TenantId", "CatalogKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Exercises_TenantId_CatalogKey",
                table: "Exercises");

            migrationBuilder.DropColumn(
                name: "CatalogHash",
                table: "Exercises");

            migrationBuilder.DropColumn(
                name: "CatalogKey",
                table: "Exercises");
        }
    }
}
