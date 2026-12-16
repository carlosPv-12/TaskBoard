using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskBoard.Api.Migrations
{
    /// <inheritdoc />
    public partial class RoutineTargetSeconds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TargetSeconds",
                table: "SessionExercises",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TargetSeconds",
                table: "RoutineExercises",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TargetSeconds",
                table: "SessionExercises");

            migrationBuilder.DropColumn(
                name: "TargetSeconds",
                table: "RoutineExercises");
        }
    }
}
