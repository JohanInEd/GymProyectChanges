using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymSaaS.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Los pagos con fecha elegida por recepcion pasan de la medianoche UTC a la medianoche de Colombia.
    /// <para>
    /// <c>RegisterPayment</c> guardaba la fecha elegida como <c>fecha 00:00 UTC</c>, que en Colombia son
    /// las 19:00 del dia anterior: la pantalla mostraba el pago con la fecha de ayer y, desde que los
    /// meses de Finanzas son los del gimnasio (<c>IGymClock</c>), uno elegido para el dia 1 caeria en el
    /// mes anterior. Ahora se guarda <c>IGymClock.StartOf(fecha)</c> y esto mueve los que ya existen.
    /// </para>
    /// <para>
    /// Se reconocen por la hora: exactamente 00:00:00 UTC solo sale de una fecha elegida, nunca del
    /// "ahora" de un pago registrado al momento. La zona va escrita aqui y no leida de App:TimeZone
    /// porque una migracion tiene que dar siempre el mismo resultado, y todos los gimnasios que existen
    /// hoy estan en Colombia.
    /// </para>
    /// </summary>
    public partial class ChosenPaymentDatesAtGymMidnight : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "Payments"
                SET "PaidAt" = (("PaidAt" AT TIME ZONE 'UTC')::date)::timestamp AT TIME ZONE 'America/Bogota'
                WHERE "PaidAt" IS NOT NULL
                  AND ("PaidAt" AT TIME ZONE 'UTC')::time = TIME '00:00:00';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "Payments"
                SET "PaidAt" = (("PaidAt" AT TIME ZONE 'America/Bogota')::date)::timestamp AT TIME ZONE 'UTC'
                WHERE "PaidAt" IS NOT NULL
                  AND ("PaidAt" AT TIME ZONE 'America/Bogota')::time = TIME '00:00:00';
                """);
        }
    }
}
