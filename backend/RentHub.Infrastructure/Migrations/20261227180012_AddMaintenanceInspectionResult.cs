using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RentHub.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMaintenanceInspectionResult : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Maintenance_Result",
                table: "MaintenanceRecords");

            migrationBuilder.AddColumn<bool>(
                name: "PassedInspection",
                table: "MaintenanceRecords",
                type: "bit",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Maintenance_Result",
                table: "MaintenanceRecords",
                sql: "       (\n      [Status] = 3 AND\n     [ActualCost] IS NOT NULL AND\n      [ActualCost] >= 0 AND\n       [ResultCondition] IS NOT NULL AND\n     [ResultCondition] IN (1, 2, 3, 4) AND\n       [PassedInspection] IS NOT NULL AND\n        (\n           [PassedInspection] = 0 OR\n      [ResultCondition] IN (1, 2, 3)\n         )\n       )\n               OR\n          (\n         [Status] <> 3 AND\n         [ActualCost] IS NULL AND\n            [ResultCondition] IS NULL AND\n            [PassedInspection] IS NULL\n)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Maintenance_Result",
                table: "MaintenanceRecords");

            migrationBuilder.DropColumn(
                name: "PassedInspection",
                table: "MaintenanceRecords");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Maintenance_Result",
                table: "MaintenanceRecords",
                sql: "(\n    [Status] = 3 AND\n    [ActualCost] IS NOT NULL AND\n    [ActualCost] >= 0 AND\n    [ResultCondition] IS NOT NULL AND\n    [ResultCondition] IN (1, 2, 3, 4)\n)\nOR\n(\n    [Status] <> 3 AND\n    [ActualCost] IS NULL AND\n    [ResultCondition] IS NULL\n)");
        }
    }
}
