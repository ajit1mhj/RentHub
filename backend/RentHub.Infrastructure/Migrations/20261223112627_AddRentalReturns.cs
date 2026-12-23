using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RentHub.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddRentalReturns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LateDays",
                table: "Reservations",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReturnNotes",
                table: "Reservations",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReturnedAtUtc",
                table: "Reservations",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReturnedByUserId",
                table: "Reservations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DamageDescription",
                table: "ReservationItems",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "DamageReported",
                table: "ReservationItems",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReturnCondition",
                table: "ReservationItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReturnNotes",
                table: "ReservationItems",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_OrganizationId_ReturnedByUserId",
                table: "Reservations",
                columns: new[] { "OrganizationId", "ReturnedByUserId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Reservations_ReturnState",
                table: "Reservations",
                sql: "(\n    [ReturnedAtUtc] IS NULL\n    AND [ReturnedByUserId] IS NULL\n    AND [LateDays] IS NULL\n    AND [Status] <> 4\n)\nOR\n(\n    [ReturnedAtUtc] IS NOT NULL\n    AND [ReturnedByUserId] IS NOT NULL\n    AND [CheckedOutAtUtc] IS NOT NULL\n    AND [ReturnedAtUtc] >= [CheckedOutAtUtc]\n    AND [LateDays] IS NOT NULL\n    AND [LateDays] >= 0\n    AND [Status] = 4\n)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReservationItems_ReturnInspection",
                table: "ReservationItems",
                sql: "(\n    [ReturnedAtUtc] IS NULL\n    AND [ReturnCondition] IS NULL\n    AND [DamageReported] IS NULL\n    AND [DamageDescription] IS NULL\n)\nOR\n(\n    [ReturnedAtUtc] IS NOT NULL\n    AND [ReturnCondition] IS NOT NULL\n    AND [ReturnCondition] IN (1, 2, 3, 4)\n    AND [DamageReported] IS NOT NULL\n    AND\n    (\n        (\n            [DamageReported] = 0\n            AND [DamageDescription] IS NULL\n        )\n        OR\n        (\n            [DamageReported] = 1\n            AND [DamageDescription] IS NOT NULL\n            AND LEN(LTRIM(RTRIM([DamageDescription]))) > 0\n        )\n    )\n)");

            migrationBuilder.AddForeignKey(
                name: "FK_Reservations_AspNetUsers_OrganizationId_ReturnedByUserId",
                table: "Reservations",
                columns: new[] { "OrganizationId", "ReturnedByUserId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "OrganizationId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Reservations_AspNetUsers_OrganizationId_ReturnedByUserId",
                table: "Reservations");

            migrationBuilder.DropIndex(
                name: "IX_Reservations_OrganizationId_ReturnedByUserId",
                table: "Reservations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Reservations_ReturnState",
                table: "Reservations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ReservationItems_ReturnInspection",
                table: "ReservationItems");

            migrationBuilder.DropColumn(
                name: "LateDays",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "ReturnNotes",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "ReturnedAtUtc",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "ReturnedByUserId",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "DamageDescription",
                table: "ReservationItems");

            migrationBuilder.DropColumn(
                name: "DamageReported",
                table: "ReservationItems");

            migrationBuilder.DropColumn(
                name: "ReturnCondition",
                table: "ReservationItems");

            migrationBuilder.DropColumn(
                name: "ReturnNotes",
                table: "ReservationItems");
        }
    }
}
