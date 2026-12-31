using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymSaaS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddExerciseMuscleDetail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EquipmentCategory",
                table: "Exercises",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Otro");

            // 🔴 Los tres defaultValueSql estan puestos a mano. EF los genero NOT NULL y sin default,
            // y "ALTER TABLE ... ADD COLUMN text[] NOT NULL" sin default lo rechaza Postgres en
            // cuanto la tabla tiene una sola fila ("column contains null values"). Exercises tiene
            // las 39 fichas del catalogo por gimnasio, asi que esto habria reventado el despliegue.
            // El arreglo es ademas lo que las columnas significan: un arreglo vacio es "nadie
            // declaro nada", que es el estado de todo lo que existe hoy y del que MuscleRules
            // rescata el mapa cayendo al grupo.
            migrationBuilder.AddColumn<List<string>>(
                name: "InstructionSteps",
                table: "Exercises",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            migrationBuilder.AddColumn<List<string>>(
                name: "PrimaryMuscles",
                table: "Exercises",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            migrationBuilder.AddColumn<List<string>>(
                name: "SecondaryMuscles",
                table: "Exercises",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EquipmentCategory",
                table: "Exercises");

            migrationBuilder.DropColumn(
                name: "InstructionSteps",
                table: "Exercises");

            migrationBuilder.DropColumn(
                name: "PrimaryMuscles",
                table: "Exercises");

            migrationBuilder.DropColumn(
                name: "SecondaryMuscles",
                table: "Exercises");
        }
    }
}
