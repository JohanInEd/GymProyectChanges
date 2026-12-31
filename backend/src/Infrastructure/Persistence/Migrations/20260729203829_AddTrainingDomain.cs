using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymSaaS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTrainingDomain : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // La columna GymId era una FK en la sombra: Equipment.Gym no tenia HasForeignKey, asi
            // que EF creo una columna aparte de TenantId y nadie la escribio nunca (verificado: 0
            // filas no nulas). Ahora la navegacion apunta a TenantId, que es el tenant de verdad.
            migrationBuilder.DropForeignKey(
                name: "FK_Equipment_Gyms_GymId",
                table: "Equipment");

            migrationBuilder.DropIndex(
                name: "IX_Equipment_GymId",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "GymId",
                table: "Equipment");

            migrationBuilder.AddColumn<string>(
                name: "InternalCode",
                table: "Equipment",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            // defaultValue corregido a mano: EF lo genero en false, y eso habria dado de baja en
            // silencio todos los equipos que ya existian, borrandolos de la pantalla de Operaciones
            // sin que nadie lo pidiera. Es el "may result in the loss of data" que avisa el
            // scaffolding.
            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Equipment",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            // Igual: EF lo genero en 0, que no es un valor valido (el minimo es 1). Un equipo que ya
            // existe es una unidad.
            migrationBuilder.AddColumn<int>(
                name: "Units",
                table: "Equipment",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "Zone",
                table: "Equipment",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Exercises",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    PrimaryMuscleGroup = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SecondaryMuscleGroups = table.Column<List<string>>(type: "text[]", nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    MovementPattern = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    MinimumLevel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    IsCompound = table.Column<bool>(type: "boolean", nullable: false),
                    Instructions = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    CommonMistakes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Contraindications = table.Column<List<string>>(type: "text[]", nullable: false),
                    AlternativeExerciseId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Exercises", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Exercises_Exercises_AlternativeExerciseId",
                        column: x => x.AlternativeExerciseId,
                        principalTable: "Exercises",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Exercises_Gyms_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Gyms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExerciseMachines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExerciseId = table.Column<Guid>(type: "uuid", nullable: false),
                    MachineId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsPrimary = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExerciseMachines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExerciseMachines_Equipment_MachineId",
                        column: x => x.MachineId,
                        principalTable: "Equipment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExerciseMachines_Exercises_ExerciseId",
                        column: x => x.ExerciseId,
                        principalTable: "Exercises",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExerciseMedia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExerciseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    FileName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    ByteSize = table.Column<int>(type: "integer", nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Bytes = table.Column<byte[]>(type: "bytea", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExerciseMedia", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExerciseMedia_Exercises_ExerciseId",
                        column: x => x.ExerciseId,
                        principalTable: "Exercises",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Equipment_TenantId_InternalCode",
                table: "Equipment",
                columns: new[] { "TenantId", "InternalCode" },
                unique: true,
                filter: "\"InternalCode\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ExerciseMachines_ExerciseId_MachineId",
                table: "ExerciseMachines",
                columns: new[] { "ExerciseId", "MachineId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExerciseMachines_MachineId",
                table: "ExerciseMachines",
                column: "MachineId");

            migrationBuilder.CreateIndex(
                name: "IX_ExerciseMachines_TenantId_MachineId",
                table: "ExerciseMachines",
                columns: new[] { "TenantId", "MachineId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExerciseMedia_ExerciseId_Kind",
                table: "ExerciseMedia",
                columns: new[] { "ExerciseId", "Kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Exercises_AlternativeExerciseId",
                table: "Exercises",
                column: "AlternativeExerciseId");

            migrationBuilder.CreateIndex(
                name: "IX_Exercises_TenantId_Name",
                table: "Exercises",
                columns: new[] { "TenantId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Exercises_TenantId_PrimaryMuscleGroup",
                table: "Exercises",
                columns: new[] { "TenantId", "PrimaryMuscleGroup" });

            migrationBuilder.AddForeignKey(
                name: "FK_Equipment_Gyms_TenantId",
                table: "Equipment",
                column: "TenantId",
                principalTable: "Gyms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Equipment_Gyms_TenantId",
                table: "Equipment");

            migrationBuilder.DropTable(
                name: "ExerciseMachines");

            migrationBuilder.DropTable(
                name: "ExerciseMedia");

            migrationBuilder.DropTable(
                name: "Exercises");

            migrationBuilder.DropIndex(
                name: "IX_Equipment_TenantId_InternalCode",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "InternalCode",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "Units",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "Zone",
                table: "Equipment");

            migrationBuilder.AddColumn<Guid>(
                name: "GymId",
                table: "Equipment",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Equipment_GymId",
                table: "Equipment",
                column: "GymId");

            migrationBuilder.AddForeignKey(
                name: "FK_Equipment_Gyms_GymId",
                table: "Equipment",
                column: "GymId",
                principalTable: "Gyms",
                principalColumn: "Id");
        }
    }
}
