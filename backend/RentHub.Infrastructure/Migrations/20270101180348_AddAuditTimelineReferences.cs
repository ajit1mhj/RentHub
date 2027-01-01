using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RentHub.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditTimelineReferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RelatedAssetId",
                table: "AuditLogs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RelatedCustomerId",
                table: "AuditLogs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RelatedReservationId",
                table: "AuditLogs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_OrganizationId_RelatedAssetId_OccurredAtUtc",
                table: "AuditLogs",
                columns: new[] { "OrganizationId", "RelatedAssetId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_OrganizationId_RelatedCustomerId_OccurredAtUtc",
                table: "AuditLogs",
                columns: new[] { "OrganizationId", "RelatedCustomerId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_OrganizationId_RelatedReservationId_OccurredAtUtc",
                table: "AuditLogs",
                columns: new[] { "OrganizationId", "RelatedReservationId", "OccurredAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_OrganizationId_RelatedAssetId_OccurredAtUtc",
                table: "AuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_OrganizationId_RelatedCustomerId_OccurredAtUtc",
                table: "AuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_OrganizationId_RelatedReservationId_OccurredAtUtc",
                table: "AuditLogs");

            migrationBuilder.DropColumn(
                name: "RelatedAssetId",
                table: "AuditLogs");

            migrationBuilder.DropColumn(
                name: "RelatedCustomerId",
                table: "AuditLogs");

            migrationBuilder.DropColumn(
                name: "RelatedReservationId",
                table: "AuditLogs");
        }
    }
}
