using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RentHub.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddRentalCheckout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ReservationItems_OrganizationId_AssetId",
                table: "ReservationItems");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_OrganizationId",
                table: "AspNetUsers");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CheckedOutAtUtc",
                table: "Reservations",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CheckedOutByUserId",
                table: "Reservations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CheckoutNotes",
                table: "Reservations",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CheckedOutAtUtc",
                table: "ReservationItems",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CheckoutCondition",
                table: "ReservationItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CheckoutNotes",
                table: "ReservationItems",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReturnedAtUtc",
                table: "ReservationItems",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_AspNetUsers_OrganizationId_Id",
                table: "AspNetUsers",
                columns: new[] { "OrganizationId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_OrganizationId_CheckedOutByUserId",
                table: "Reservations",
                columns: new[] { "OrganizationId", "CheckedOutByUserId" });

            migrationBuilder.CreateIndex(
                name: "UX_ReservationItems_ActiveCheckout",
                table: "ReservationItems",
                columns: new[] { "OrganizationId", "AssetId" },
                unique: true,
                filter: "[CheckedOutAtUtc] IS NOT NULL AND [ReturnedAtUtc] IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReservationItems_HandoverState",
                table: "ReservationItems",
                sql: "(\n    [CheckedOutAtUtc] IS NULL\n    AND [CheckoutCondition] IS NULL\n    AND [ReturnedAtUtc] IS NULL\n)\nOR\n(\n    [CheckedOutAtUtc] IS NOT NULL\n    AND [CheckoutCondition] IS NOT NULL\n    AND [CheckoutCondition] IN (1, 2, 3, 4)\n    AND\n    (\n        [ReturnedAtUtc] IS NULL\n        OR [ReturnedAtUtc] >= [CheckedOutAtUtc]\n    )\n)");

            migrationBuilder.AddForeignKey(
                name: "FK_Reservations_AspNetUsers_OrganizationId_CheckedOutByUserId",
                table: "Reservations",
                columns: new[] { "OrganizationId", "CheckedOutByUserId" },
                principalTable: "AspNetUsers",
                principalColumns: new[] { "OrganizationId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Reservations_AspNetUsers_OrganizationId_CheckedOutByUserId",
                table: "Reservations");

            migrationBuilder.DropIndex(
                name: "IX_Reservations_OrganizationId_CheckedOutByUserId",
                table: "Reservations");

            migrationBuilder.DropIndex(
                name: "UX_ReservationItems_ActiveCheckout",
                table: "ReservationItems");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ReservationItems_HandoverState",
                table: "ReservationItems");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_AspNetUsers_OrganizationId_Id",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "CheckedOutAtUtc",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "CheckedOutByUserId",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "CheckoutNotes",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "CheckedOutAtUtc",
                table: "ReservationItems");

            migrationBuilder.DropColumn(
                name: "CheckoutCondition",
                table: "ReservationItems");

            migrationBuilder.DropColumn(
                name: "CheckoutNotes",
                table: "ReservationItems");

            migrationBuilder.DropColumn(
                name: "ReturnedAtUtc",
                table: "ReservationItems");

            migrationBuilder.CreateIndex(
                name: "IX_ReservationItems_OrganizationId_AssetId",
                table: "ReservationItems",
                columns: new[] { "OrganizationId", "AssetId" });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_OrganizationId",
                table: "AspNetUsers",
                column: "OrganizationId");
        }
    }
}
