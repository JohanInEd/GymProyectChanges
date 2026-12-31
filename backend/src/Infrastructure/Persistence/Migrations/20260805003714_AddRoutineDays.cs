using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymSaaS.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Los dias sueltos de una rutina: el 2, el 5, el 10, el 20 y el 30, en vez de "del 2 al 30".
    /// <para>
    /// 🔴 <b>Dos cosas se corrigieron a mano sobre lo que genero EF</b>, igual que en
    /// <c>AddTrainingDomain</c>. La columna <c>Days</c> salio <c>NOT NULL</c> <b>sin default y sin
    /// relleno</b>: aplicada asi, o falla en una tabla con filas, o —  si se le pone el default vacio y
    /// nada mas —  toda rutina ya asignada se queda con cero dias, y como el dia de hoy tiene que estar
    /// en esa lista para que la rutina se vea, <b>desapareceria del telefono del socio sin borrarse de
    /// ninguna tabla</b>. Aqui se anade con el array vacio por defecto, se rellena con todos los dias
    /// de su periodo (que es exactamente lo que esas rutinas significaban) y se le quita el default,
    /// para que a partir de ahora una rutina sin dias sea un error y no una rutina invisible.
    /// </para>
    /// <para>
    /// <c>RoutineExercises.DayOfWeek</c> (1 = lunes ... 7 = domingo) lo reemplaza <c>Date</c>, la fecha
    /// concreta. Las filas que ya existian se quedan con <c>Date = NULL</c>, que significa "todos los
    /// dias de la rutina": un numero de dia de la semana no se puede convertir en una fecha sin
    /// inventarsela, porque en una rutina de un mes hay cuatro o cinco lunes. Lo que se pierde es el
    /// reparto por dias de las rutinas ya asignadas, no la rutina. En produccion no se pierde nada:
    /// estas dos tablas todavia no existen alli (la migracion AddRoutines esta sin desplegar).
    /// </para>
    /// </summary>
    public partial class AddRoutineDays : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DayOfWeek",
                table: "RoutineExercises");

            migrationBuilder.AddColumn<List<DateOnly>>(
                name: "Days",
                table: "Routines",
                type: "date[]",
                nullable: false,
                defaultValueSql: "'{}'::date[]");

            // Cada rutina que ya existia pasa a tener, uno a uno, todos los dias de su periodo: es lo
            // que "del 2 al 30" queria decir, asi que sigue viendose exactamente igual.
            migrationBuilder.Sql(@"
                UPDATE ""Routines""
                SET ""Days"" = COALESCE((
                    SELECT array_agg(d::date ORDER BY d)
                    FROM generate_series(""StartDate""::timestamp, ""EndDate""::timestamp, interval '1 day') AS d
                ), ARRAY[]::date[]);");

            // El default solo existia para poder anadir la columna sobre filas ya escritas. Sin el, una
            // insercion que se olvide de los dias falla en vez de crear una rutina que nadie vera.
            migrationBuilder.Sql(@"ALTER TABLE ""Routines"" ALTER COLUMN ""Days"" DROP DEFAULT;");

            migrationBuilder.AddColumn<DateOnly>(
                name: "Date",
                table: "RoutineExercises",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Days",
                table: "Routines");

            migrationBuilder.DropColumn(
                name: "Date",
                table: "RoutineExercises");

            migrationBuilder.AddColumn<int>(
                name: "DayOfWeek",
                table: "RoutineExercises",
                type: "integer",
                nullable: true);
        }
    }
}
