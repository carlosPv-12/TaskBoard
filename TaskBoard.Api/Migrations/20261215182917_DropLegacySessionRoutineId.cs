using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskBoard.Api.Migrations
{
    /// <inheritdoc />
    public partial class DropLegacySessionRoutineId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Antes de borrar la columna: todo entreno con RoutineId debe tener esa rutina en
            // WorkoutSessionRoutines. La migración GymImprovements ya los copió; esto cubre cualquier
            // entreno creado después con el campo antiguo, para no perder ningún dato.
            migrationBuilder.Sql(@"
                INSERT INTO [WorkoutSessionRoutines] ([WorkoutSessionId], [RoutineId], [Order])
                SELECT s.[Id], s.[RoutineId], 0
                FROM [WorkoutSessions] s
                WHERE s.[RoutineId] IS NOT NULL
                  AND NOT EXISTS (
                      SELECT 1 FROM [WorkoutSessionRoutines] sr
                      WHERE sr.[WorkoutSessionId] = s.[Id] AND sr.[RoutineId] = s.[RoutineId]);");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkoutSessions_Routines_RoutineId",
                table: "WorkoutSessions");

            migrationBuilder.DropIndex(
                name: "IX_WorkoutSessions_RoutineId",
                table: "WorkoutSessions");

            migrationBuilder.DropColumn(
                name: "RoutineId",
                table: "WorkoutSessions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RoutineId",
                table: "WorkoutSessions",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutSessions_RoutineId",
                table: "WorkoutSessions",
                column: "RoutineId");

            migrationBuilder.AddForeignKey(
                name: "FK_WorkoutSessions_Routines_RoutineId",
                table: "WorkoutSessions",
                column: "RoutineId",
                principalTable: "Routines",
                principalColumn: "Id");

            // Al volver atrás, la primera rutina de cada entreno vuelve a la columna antigua
            migrationBuilder.Sql(@"
                UPDATE s SET s.[RoutineId] = sr.[RoutineId]
                FROM [WorkoutSessions] s
                JOIN [WorkoutSessionRoutines] sr ON sr.[WorkoutSessionId] = s.[Id] AND sr.[Order] = 0;");
        }
    }
}
