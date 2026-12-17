using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskBoard.Api.Migrations
{
    /// <inheritdoc />
    public partial class TimeTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "TaskItemId",
                table: "TimeEntries",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "AreaId",
                table: "TimeEntries",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DayBlockId",
                table: "TimeEntries",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "TimeEntries",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Source",
                table: "TimeEntries",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "UserId",
                table: "TimeEntries",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Cada tramo que ya existe es del dueño de su tarea.
            // EXEC: en un script, la columna nueva aún no existe al analizar el lote.
            migrationBuilder.Sql("EXEC(N'UPDATE e SET e.[UserId] = t.[UserId] FROM [TimeEntries] e INNER JOIN [Tasks] t ON t.[Id] = e.[TaskItemId]');");

            migrationBuilder.CreateIndex(
                name: "IX_TimeEntries_AreaId",
                table: "TimeEntries",
                column: "AreaId");

            migrationBuilder.CreateIndex(
                name: "IX_TimeEntries_DayBlockId",
                table: "TimeEntries",
                column: "DayBlockId");

            migrationBuilder.CreateIndex(
                name: "IX_TimeEntries_UserId_StartedAt",
                table: "TimeEntries",
                columns: new[] { "UserId", "StartedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_TimeEntries_Areas_AreaId",
                table: "TimeEntries",
                column: "AreaId",
                principalTable: "Areas",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_TimeEntries_DayBlocks_DayBlockId",
                table: "TimeEntries",
                column: "DayBlockId",
                principalTable: "DayBlocks",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_TimeEntries_Users_UserId",
                table: "TimeEntries",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TimeEntries_Areas_AreaId",
                table: "TimeEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_TimeEntries_DayBlocks_DayBlockId",
                table: "TimeEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_TimeEntries_Users_UserId",
                table: "TimeEntries");

            migrationBuilder.DropIndex(
                name: "IX_TimeEntries_AreaId",
                table: "TimeEntries");

            migrationBuilder.DropIndex(
                name: "IX_TimeEntries_DayBlockId",
                table: "TimeEntries");

            migrationBuilder.DropIndex(
                name: "IX_TimeEntries_UserId_StartedAt",
                table: "TimeEntries");

            migrationBuilder.DropColumn(
                name: "AreaId",
                table: "TimeEntries");

            migrationBuilder.DropColumn(
                name: "DayBlockId",
                table: "TimeEntries");

            migrationBuilder.DropColumn(
                name: "Note",
                table: "TimeEntries");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "TimeEntries");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "TimeEntries");

            migrationBuilder.AlterColumn<int>(
                name: "TaskItemId",
                table: "TimeEntries",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
