using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Submissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BuildingNumber",
                table: "erp_einvoicing_settings",
                type: "NVARCHAR2(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "erp_einvoicing_settings",
                type: "NVARCHAR2(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Governorate",
                table: "erp_einvoicing_settings",
                type: "NVARCHAR2(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Street",
                table: "erp_einvoicing_settings",
                type: "NVARCHAR2(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "erp_einvoicing_submissions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    DocumentNumber = table.Column<string>(type: "NVARCHAR2(40)", maxLength: 40, nullable: false),
                    Kind = table.Column<string>(type: "NVARCHAR2(12)", maxLength: 12, nullable: false),
                    Status = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Attempts = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    LastAttemptAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    LastError = table.Column<string>(type: "NVARCHAR2(1000)", maxLength: 1000, nullable: true),
                    Reasons = table.Column<string>(type: "NCLOB", maxLength: 4000, nullable: true),
                    SubmissionUuid = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    EtaUuid = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    EtaLongId = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    SignedDocument = table.Column<string>(type: "text(2000)", nullable: true),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_einvoicing_submissions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_submissions_TenantId",
                table: "erp_einvoicing_submissions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_submissions_TenantId_CompanyCode_DocumentNumber",
                table: "erp_einvoicing_submissions",
                columns: new[] { "TenantId", "CompanyCode", "DocumentNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_submissions_TenantId_Status_NextAttemptAt",
                table: "erp_einvoicing_submissions",
                columns: new[] { "TenantId", "Status", "NextAttemptAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_einvoicing_submissions");

            migrationBuilder.DropColumn(
                name: "BuildingNumber",
                table: "erp_einvoicing_settings");

            migrationBuilder.DropColumn(
                name: "City",
                table: "erp_einvoicing_settings");

            migrationBuilder.DropColumn(
                name: "Governorate",
                table: "erp_einvoicing_settings");

            migrationBuilder.DropColumn(
                name: "Street",
                table: "erp_einvoicing_settings");
        }
    }
}
