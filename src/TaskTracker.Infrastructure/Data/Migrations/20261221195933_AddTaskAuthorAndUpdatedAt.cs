using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskTracker.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTaskAuthorAndUpdatedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE TEMP TABLE "__TaskAuthorMigrationGuard" ("Value" INTEGER NOT NULL);
                CREATE TEMP TRIGGER "__RequireEmptyTaskItems"
                BEFORE INSERT ON "__TaskAuthorMigrationGuard"
                BEGIN
                    SELECT RAISE(ABORT, 'TaskItems must be empty before adding required task authors.')
                    WHERE EXISTS (SELECT 1 FROM "TaskItems");
                END;
                INSERT INTO "__TaskAuthorMigrationGuard" ("Value") VALUES (1);
                DROP TRIGGER "__RequireEmptyTaskItems";
                DROP TABLE "__TaskAuthorMigrationGuard";
                """);

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedById",
                table: "TaskItems",
                type: "TEXT",
                nullable: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "TaskItems",
                type: "TEXT",
                nullable: false);

            migrationBuilder.CreateIndex(
                name: "IX_TaskItems_CreatedById",
                table: "TaskItems",
                column: "CreatedById");

            migrationBuilder.AddForeignKey(
                name: "FK_TaskItems_AspNetUsers_CreatedById",
                table: "TaskItems",
                column: "CreatedById",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TaskItems_AspNetUsers_CreatedById",
                table: "TaskItems");

            migrationBuilder.DropIndex(
                name: "IX_TaskItems_CreatedById",
                table: "TaskItems");

            migrationBuilder.DropColumn(
                name: "CreatedById",
                table: "TaskItems");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "TaskItems");
        }
    }
}
