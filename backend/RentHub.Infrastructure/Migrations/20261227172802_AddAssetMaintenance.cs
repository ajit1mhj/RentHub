using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RentHub.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAssetMaintenance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MaintenanceRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MaintenanceCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    VendorName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ExpectedCompletionDate = table.Column<DateOnly>(type: "date", nullable: true),
                    PreviousAssetStatus = table.Column<int>(type: "int", nullable: false),
                    ActualCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    ResultCondition = table.Column<int>(type: "int", nullable: true),
                    ResolutionNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OpenedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    StartedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ClosedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ClosedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaintenanceRecords", x => x.Id);
                    table.CheckConstraint("CK_Maintenance_ClosureInformation", "(\n    [ClosedAtUtc] IS NULL AND\n    [ClosedByUserId] IS NULL AND\n    [ResolutionNotes] IS NULL\n)\nOR\n(\n    [ClosedAtUtc] IS NOT NULL AND\n    [ClosedByUserId] IS NOT NULL AND\n    [ClosedAtUtc] >= [CreatedAtUtc] AND\n    (\n        [StartedAtUtc] IS NULL OR\n        [ClosedAtUtc] >= [StartedAtUtc]\n    ) AND\n    [ResolutionNotes] IS NOT NULL AND\n    LEN(LTRIM(RTRIM([ResolutionNotes]))) > 0\n)");
                    table.CheckConstraint("CK_Maintenance_Lifecycle", "(\n    [Status] = 1 AND\n    [StartedAtUtc] IS NULL AND\n    [ClosedAtUtc] IS NULL\n)\nOR\n(\n    [Status] = 2 AND\n    [StartedAtUtc] IS NOT NULL AND\n    [ClosedAtUtc] IS NULL\n)\nOR\n(\n    [Status] = 3 AND\n    [StartedAtUtc] IS NOT NULL AND\n    [ClosedAtUtc] IS NOT NULL\n)\nOR\n(\n    [Status] = 4 AND\n    [StartedAtUtc] IS NULL AND\n    [ClosedAtUtc] IS NOT NULL\n)");
                    table.CheckConstraint("CK_Maintenance_PreviousAssetStatus", "[PreviousAssetStatus] IN (1, 2, 4)");
                    table.CheckConstraint("CK_Maintenance_Result", "(\n    [Status] = 3 AND\n    [ActualCost] IS NOT NULL AND\n    [ActualCost] >= 0 AND\n    [ResultCondition] IS NOT NULL AND\n    [ResultCondition] IN (1, 2, 3, 4)\n)\nOR\n(\n    [Status] <> 3 AND\n    [ActualCost] IS NULL AND\n    [ResultCondition] IS NULL\n)");
                    table.CheckConstraint("CK_Maintenance_StartInformation", "(\n    [StartedAtUtc] IS NULL AND\n    [StartedByUserId] IS NULL\n)\nOR\n(\n    [StartedAtUtc] IS NOT NULL AND\n    [StartedByUserId] IS NOT NULL AND\n    [StartedAtUtc] >= [CreatedAtUtc]\n)");
                    table.CheckConstraint("CK_Maintenance_Status", "[Status] IN (1, 2, 3, 4)");
                    table.CheckConstraint("CK_Maintenance_Type", "[Type] IN (1, 2, 3)");
                    table.ForeignKey(
                        name: "FK_MaintenanceRecords_AspNetUsers_OrganizationId_ClosedByUserId",
                        columns: x => new { x.OrganizationId, x.ClosedByUserId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "OrganizationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaintenanceRecords_AspNetUsers_OrganizationId_OpenedByUserId",
                        columns: x => new { x.OrganizationId, x.OpenedByUserId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "OrganizationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaintenanceRecords_AspNetUsers_OrganizationId_StartedByUserId",
                        columns: x => new { x.OrganizationId, x.StartedByUserId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "OrganizationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaintenanceRecords_Assets_OrganizationId_AssetId",
                        columns: x => new { x.OrganizationId, x.AssetId },
                        principalTable: "Assets",
                        principalColumns: new[] { "OrganizationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaintenanceRecords_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRecords_OrganizationId_AssetId_CreatedAtUtc",
                table: "MaintenanceRecords",
                columns: new[] { "OrganizationId", "AssetId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRecords_OrganizationId_ClosedByUserId",
                table: "MaintenanceRecords",
                columns: new[] { "OrganizationId", "ClosedByUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRecords_OrganizationId_MaintenanceCode",
                table: "MaintenanceRecords",
                columns: new[] { "OrganizationId", "MaintenanceCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRecords_OrganizationId_OpenedByUserId",
                table: "MaintenanceRecords",
                columns: new[] { "OrganizationId", "OpenedByUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRecords_OrganizationId_StartedByUserId",
                table: "MaintenanceRecords",
                columns: new[] { "OrganizationId", "StartedByUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRecords_OrganizationId_Status_CreatedAtUtc",
                table: "MaintenanceRecords",
                columns: new[] { "OrganizationId", "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_AssetMaintenance_OpenJob",
                table: "MaintenanceRecords",
                columns: new[] { "OrganizationId", "AssetId" },
                unique: true,
                filter: "[ClosedAtUtc] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MaintenanceRecords");
        }
    }
}
