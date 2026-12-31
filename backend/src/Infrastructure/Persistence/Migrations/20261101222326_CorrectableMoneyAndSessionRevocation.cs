using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymSaaS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CorrectableMoneyAndSessionRevocation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Reservations_GymClassId",
                table: "Reservations");

            migrationBuilder.AddColumn<int>(
                name: "SessionVersion",
                table: "Users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PreviousEndDate",
                table: "Payments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PreviousStartDate",
                table: "Payments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PreviousSubscriptionStatus",
                table: "Payments",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "RenewedEndDate",
                table: "Payments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "VoidedAt",
                table: "Payments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VoidedBy",
                table: "Payments",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "VoidedAt",
                table: "Expenses",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VoidedBy",
                table: "Expenses",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            // Escrito a mano: si ya hay reservas confirmadas repetidas (la carrera que este indice viene a
            // cerrar), crear el indice fallaria y con el todo el despliegue. Se deja confirmada la mas
            // antigua de cada par y las demas pasan a canceladas, que es lo que recepcion habria hecho.
            migrationBuilder.Sql("""
                UPDATE "Reservations" r
                SET "Status" = 'cancelled'
                WHERE r."Status" = 'confirmed'
                  AND EXISTS (
                      SELECT 1 FROM "Reservations" older
                      WHERE older."GymClassId" = r."GymClassId"
                        AND older."MemberId" = r."MemberId"
                        AND older."Status" = 'confirmed'
                        AND (older."CreatedAt", older."Id") < (r."CreatedAt", r."Id"));
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_GymClassId_MemberId_Confirmed",
                table: "Reservations",
                columns: new[] { "GymClassId", "MemberId" },
                unique: true,
                filter: "\"Status\" = 'confirmed'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Reservations_GymClassId_MemberId_Confirmed",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "SessionVersion",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PreviousEndDate",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "PreviousStartDate",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "PreviousSubscriptionStatus",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "RenewedEndDate",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "VoidedAt",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "VoidedBy",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "VoidedAt",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "VoidedBy",
                table: "Expenses");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_GymClassId",
                table: "Reservations",
                column: "GymClassId");
        }
    }
}
