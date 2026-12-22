using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Submissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BuildingNumber",
                schema: "erp_einvoicing",
                table: "settings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "City",
                schema: "erp_einvoicing",
                table: "settings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Governorate",
                schema: "erp_einvoicing",
                table: "settings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Street",
                schema: "erp_einvoicing",
                table: "settings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "submissions",
                schema: "erp_einvoicing",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DocumentNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastAttemptAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Reasons = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    SubmissionUuid = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    EtaUuid = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    EtaLongId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SignedDocument = table.Column<string>(type: "text", nullable: true),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_submissions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_submissions_TenantId",
                schema: "erp_einvoicing",
                table: "submissions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_submissions_TenantId_CompanyCode_DocumentNumber",
                schema: "erp_einvoicing",
                table: "submissions",
                columns: new[] { "TenantId", "CompanyCode", "DocumentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_submissions_TenantId_Status_NextAttemptAt",
                schema: "erp_einvoicing",
                table: "submissions",
                columns: new[] { "TenantId", "Status", "NextAttemptAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "submissions",
                schema: "erp_einvoicing");

            migrationBuilder.DropColumn(
                name: "BuildingNumber",
                schema: "erp_einvoicing",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "City",
                schema: "erp_einvoicing",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "Governorate",
                schema: "erp_einvoicing",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "Street",
                schema: "erp_einvoicing",
                table: "settings");
        }
    }
}
