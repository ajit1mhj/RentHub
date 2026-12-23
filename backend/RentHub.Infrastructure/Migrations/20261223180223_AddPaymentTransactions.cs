using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RentHub.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentTransactions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PaymentTransactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Method = table.Column<int>(type: "int", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ReferenceNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RecordedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentTransactions", x => x.Id);
                    table.CheckConstraint("CK_PaymentTransaction_Amount", "[Amount] > 0");
                    table.CheckConstraint("CK_PaymentTransaction_Kind", "[Kind] IN (1, 2, 3, 4)");
                    table.CheckConstraint("CK_PaymentTransaction_Method", "(\n    [Kind] IN (1, 2, 3) AND\n    [Method] IS NOT NULL AND\n    [Method] IN (1, 2, 3, 4)\n)\nOR\n(\n    [Kind] = 4 AND\n    [Method] IS NULL\n)");
                    table.CheckConstraint("CK_PaymentTransaction_Reference", "[Method] IS NULL OR\n[Method] = 1 OR\n(\n    [ReferenceNumber] IS NOT NULL AND\n    LEN(LTRIM(RTRIM([ReferenceNumber]))) > 0\n)");
                    table.ForeignKey(
                        name: "FK_PaymentTransactions_AspNetUsers_OrganizationId_RecordedByUserId",
                        columns: x => new { x.OrganizationId, x.RecordedByUserId },
                        principalTable: "AspNetUsers",
                        principalColumns: new[] { "OrganizationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentTransactions_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentTransactions_Reservations_OrganizationId_ReservationId",
                        columns: x => new { x.OrganizationId, x.ReservationId },
                        principalTable: "Reservations",
                        principalColumns: new[] { "OrganizationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_OrganizationId_RecordedByUserId",
                table: "PaymentTransactions",
                columns: new[] { "OrganizationId", "RecordedByUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_OrganizationId_RequestId",
                table: "PaymentTransactions",
                columns: new[] { "OrganizationId", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_OrganizationId_ReservationId_Kind",
                table: "PaymentTransactions",
                columns: new[] { "OrganizationId", "ReservationId", "Kind" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PaymentTransactions");
        }
    }
}
