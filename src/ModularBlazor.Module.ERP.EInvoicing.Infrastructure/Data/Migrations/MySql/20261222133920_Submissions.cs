using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Data.Migrations.MySql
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
                type: "varchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "erp_einvoicing_settings",
                type: "varchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Governorate",
                table: "erp_einvoicing_settings",
                type: "varchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Street",
                table: "erp_einvoicing_settings",
                type: "varchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "erp_einvoicing_submissions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    DocumentNumber = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    Kind = table.Column<string>(type: "varchar(12)", maxLength: 12, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    NextAttemptAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    LastAttemptAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    LastError = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true),
                    Reasons = table.Column<string>(type: "varchar(4000)", maxLength: 4000, nullable: true),
                    SubmissionUuid = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    EtaUuid = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    EtaLongId = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    SignedDocument = table.Column<string>(type: "text", nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_einvoicing_submissions", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_submissions_TenantId",
                table: "erp_einvoicing_submissions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_submissions_TenantId_CompanyCode_DocumentNumb~",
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
