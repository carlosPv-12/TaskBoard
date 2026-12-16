using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskBoard.Api.Migrations
{
    /// <inheritdoc />
    public partial class SplitLegMuscleGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // "Piernas" se divide en Cuádriceps, Isquios, Glúteos y Gemelos. Solo se tocan los ejercicios que hoy
            // están en "Piernas" y se reasignan por el nombre (sin distinguir mayúsculas ni tildes). El orden importa:
            // la primera regla que encaje gana. Lo que no encaje se queda en "Piernas" para revisarlo a mano.
            migrationBuilder.Sql(@"
                UPDATE [Exercises] SET [MuscleGroup] = N'Glúteos'
                WHERE [MuscleGroup] = N'Piernas'
                  AND ([Name] COLLATE Latin1_General_100_CI_AI LIKE N'%hip thrust%');

                UPDATE [Exercises] SET [MuscleGroup] = N'Gemelos'
                WHERE [MuscleGroup] = N'Piernas'
                  AND ([Name] COLLATE Latin1_General_100_CI_AI LIKE N'%gemelo%');

                UPDATE [Exercises] SET [MuscleGroup] = N'Isquios'
                WHERE [MuscleGroup] = N'Piernas'
                  AND ([Name] COLLATE Latin1_General_100_CI_AI LIKE N'%femoral%'
                    OR [Name] COLLATE Latin1_General_100_CI_AI LIKE N'%rumano%');

                UPDATE [Exercises] SET [MuscleGroup] = N'Cuádriceps'
                WHERE [MuscleGroup] = N'Piernas'
                  AND ([Name] COLLATE Latin1_General_100_CI_AI LIKE N'%sentadilla%'
                    OR [Name] COLLATE Latin1_General_100_CI_AI LIKE N'%prensa%'
                    OR [Name] COLLATE Latin1_General_100_CI_AI LIKE N'%extension%');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Los grupos nuevos vuelven a "Piernas". Isquios y Glúteos ya existían antes y se dejan como están.
            migrationBuilder.Sql(@"
                UPDATE [Exercises] SET [MuscleGroup] = N'Piernas'
                WHERE [MuscleGroup] IN (N'Cuádriceps', N'Gemelos');");
        }
    }
}
