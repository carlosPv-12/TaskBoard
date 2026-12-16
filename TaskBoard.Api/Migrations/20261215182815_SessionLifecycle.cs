using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskBoard.Api.Migrations
{
    /// <inheritdoc />
    public partial class SessionLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WorkoutSessions_UserId",
                table: "WorkoutSessions");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "WorkoutSets",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BodyWeightKg",
                table: "WorkoutSessions",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FinishedAt",
                table: "WorkoutSessions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "WorkoutSessions",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SessionRpe",
                table: "WorkoutSessions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartedAt",
                table: "WorkoutSessions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "WorkoutSessions",
                type: "int",
                nullable: false,
                // Migración de datos: los entrenos que ya existen quedan TERMINADOS (1), no en curso (0)
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "GymHabitId",
                table: "UserProfiles",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutSessions_UserId_Status",
                table: "WorkoutSessions",
                columns: new[] { "UserId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WorkoutSessions_UserId_Status",
                table: "WorkoutSessions");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "WorkoutSets");

            migrationBuilder.DropColumn(
                name: "BodyWeightKg",
                table: "WorkoutSessions");

            migrationBuilder.DropColumn(
                name: "FinishedAt",
                table: "WorkoutSessions");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "WorkoutSessions");

            migrationBuilder.DropColumn(
                name: "SessionRpe",
                table: "WorkoutSessions");

            migrationBuilder.DropColumn(
                name: "StartedAt",
                table: "WorkoutSessions");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "WorkoutSessions");

            migrationBuilder.DropColumn(
                name: "GymHabitId",
                table: "UserProfiles");

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutSessions_UserId",
                table: "WorkoutSessions",
                column: "UserId");
        }
    }
}
