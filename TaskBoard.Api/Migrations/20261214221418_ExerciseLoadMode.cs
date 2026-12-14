using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskBoard.Api.Migrations
{
    /// <inheritdoc />
    public partial class ExerciseLoadMode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "BodyweightFactor",
                table: "Exercises",
                type: "decimal(4,2)",
                precision: 4,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsUnilateral",
                table: "Exercises",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "LoadConfigured",
                table: "Exercises",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "LoadMode",
                table: "Exercises",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "SecondaryMuscleGroups",
                table: "Exercises",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BodyweightFactor",
                table: "Exercises");

            migrationBuilder.DropColumn(
                name: "IsUnilateral",
                table: "Exercises");

            migrationBuilder.DropColumn(
                name: "LoadConfigured",
                table: "Exercises");

            migrationBuilder.DropColumn(
                name: "LoadMode",
                table: "Exercises");

            migrationBuilder.DropColumn(
                name: "SecondaryMuscleGroups",
                table: "Exercises");
        }
    }
}
