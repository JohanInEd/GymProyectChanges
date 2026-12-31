using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymSaaS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGymCodeAndClientAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "MemberId",
                table: "Users",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Gyms",
                type: "character varying(4)",
                maxLength: 4,
                nullable: true);

            // Los gimnasios que ya existian se quedarian sin codigo, y sin codigo sus socios no
            // pueden entrar a la app: hay que darles uno aqui. Se toma una permutacion al azar de
            // los 10.000 codigos posibles y se reparten los primeros, de modo que salen unicos por
            // construccion y sin formar una serie adivinable (0001, 0002, ...) que ademas diria
            // cuantos gimnasios hay.
            //
            // Va antes de crear el indice unico a proposito: despues seria una carrera contra las
            // filas que aun tienen NULL.
            migrationBuilder.Sql("""
                WITH candidates AS (
                    SELECT gs AS value, row_number() OVER (ORDER BY random()) AS position
                    FROM generate_series(0, 9999) AS gs
                ),
                targets AS (
                    SELECT "Id", row_number() OVER (ORDER BY "CreatedAt", "Id") AS position
                    FROM "Gyms"
                    WHERE "Code" IS NULL
                )
                UPDATE "Gyms" g
                SET "Code" = lpad(c.value::text, 4, '0')
                FROM targets t
                JOIN candidates c ON c.position = t.position
                WHERE g."Id" = t."Id";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Users_MemberId",
                table: "Users",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_Gyms_Code",
                table: "Gyms",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Members_MemberId",
                table: "Users",
                column: "MemberId",
                principalTable: "Members",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Users_Members_MemberId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_MemberId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Gyms_Code",
                table: "Gyms");

            migrationBuilder.DropColumn(
                name: "MemberId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Gyms");
        }
    }
}
