using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymSaaS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMemberAssessmentsAndMealLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "HealthDataConsentAt",
                table: "Members",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MealLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Meal = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MealLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MealLogs_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MemberAssessments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberId = table.Column<Guid>(type: "uuid", nullable: false),
                    Source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RecordedBy = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Occupation = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ActivityLevel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    SleepHours = table.Column<decimal>(type: "numeric(4,1)", precision: 4, scale: 1, nullable: true),
                    DaysPerWeek = table.Column<int>(type: "integer", nullable: true),
                    PreferredSchedule = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    SessionMinutes = table.Column<int>(type: "integer", nullable: true),
                    OtherActivities = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    TrainingExperience = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Injuries = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    MedicalConditions = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Medications = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    MedicalClearance = table.Column<bool>(type: "boolean", nullable: true),
                    Goal = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    GoalNotes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    MealsPerDay = table.Column<int>(type: "integer", nullable: true),
                    Allergies = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DietaryRestrictions = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    WaterLiters = table.Column<decimal>(type: "numeric(4,1)", precision: 4, scale: 1, nullable: true),
                    Supplements = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    EatingNotes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MemberAssessments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MemberAssessments_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MealLogs_MemberId",
                table: "MealLogs",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_MealLogs_TenantId_MemberId_Date_Meal",
                table: "MealLogs",
                columns: new[] { "TenantId", "MemberId", "Date", "Meal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MemberAssessments_MemberId",
                table: "MemberAssessments",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_MemberAssessments_TenantId_MemberId_CreatedAt",
                table: "MemberAssessments",
                columns: new[] { "TenantId", "MemberId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MealLogs");

            migrationBuilder.DropTable(
                name: "MemberAssessments");

            migrationBuilder.DropColumn(
                name: "HealthDataConsentAt",
                table: "Members");
        }
    }
}
