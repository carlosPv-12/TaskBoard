using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskBoard.Api.Migrations
{
    /// <inheritdoc />
    public partial class SessionExerciseState : Migration
    {
        /// <summary>Los ejercicios que ya tenían series quedan hechos (SQL estándar: lo prueba SQLite en los tests).</summary>
        public const string BackfillSql =
            "UPDATE SessionExercises SET Status = 1, " +
            "CompletedAt = (SELECT MAX(ws.CreatedAt) FROM WorkoutSets ws WHERE ws.SessionExerciseId = SessionExercises.Id) " +
            "WHERE EXISTS (SELECT 1 FROM WorkoutSets ws WHERE ws.SessionExerciseId = SessionExercises.Id)";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAt",
                table: "SessionExercises",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "SessionExercises",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // EXEC: la columna acaba de crearse y, en un script de un solo lote, SQL Server no la vería al compilar
            migrationBuilder.Sql($"EXEC(N'{BackfillSql}')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompletedAt",
                table: "SessionExercises");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "SessionExercises");
        }
    }
}
