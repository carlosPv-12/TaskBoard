using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskBoard.Api.Migrations
{
    /// <inheritdoc />
    public partial class RoutineTargetsAndArchive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "SessionExercises",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RestSeconds",
                table: "SessionExercises",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SupersetGroup",
                table: "SessionExercises",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TargetRepsMax",
                table: "SessionExercises",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TargetRepsMin",
                table: "SessionExercises",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TargetRir",
                table: "SessionExercises",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TargetSets",
                table: "SessionExercises",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Color",
                table: "Routines",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DayOfWeek",
                table: "Routines",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Routines",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "Routines",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "RoutineExercises",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RestSeconds",
                table: "RoutineExercises",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SupersetGroup",
                table: "RoutineExercises",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TargetRepsMax",
                table: "RoutineExercises",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TargetRepsMin",
                table: "RoutineExercises",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TargetRir",
                table: "RoutineExercises",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TargetSets",
                table: "RoutineExercises",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Notes",
                table: "SessionExercises");

            migrationBuilder.DropColumn(
                name: "RestSeconds",
                table: "SessionExercises");

            migrationBuilder.DropColumn(
                name: "SupersetGroup",
                table: "SessionExercises");

            migrationBuilder.DropColumn(
                name: "TargetRepsMax",
                table: "SessionExercises");

            migrationBuilder.DropColumn(
                name: "TargetRepsMin",
                table: "SessionExercises");

            migrationBuilder.DropColumn(
                name: "TargetRir",
                table: "SessionExercises");

            migrationBuilder.DropColumn(
                name: "TargetSets",
                table: "SessionExercises");

            migrationBuilder.DropColumn(
                name: "Color",
                table: "Routines");

            migrationBuilder.DropColumn(
                name: "DayOfWeek",
                table: "Routines");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "Routines");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "Routines");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "RoutineExercises");

            migrationBuilder.DropColumn(
                name: "RestSeconds",
                table: "RoutineExercises");

            migrationBuilder.DropColumn(
                name: "SupersetGroup",
                table: "RoutineExercises");

            migrationBuilder.DropColumn(
                name: "TargetRepsMax",
                table: "RoutineExercises");

            migrationBuilder.DropColumn(
                name: "TargetRepsMin",
                table: "RoutineExercises");

            migrationBuilder.DropColumn(
                name: "TargetRir",
                table: "RoutineExercises");

            migrationBuilder.DropColumn(
                name: "TargetSets",
                table: "RoutineExercises");
        }
    }
}
