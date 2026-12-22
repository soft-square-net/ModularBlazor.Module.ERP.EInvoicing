using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_einvoicing_companies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    BaseCurrency = table.Column<string>(type: "NVARCHAR2(3)", maxLength: 3, nullable: false),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    SourceVersion = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_einvoicing_companies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_einvoicing_integration_inbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Type = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Source = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    ProcessedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_einvoicing_integration_inbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_einvoicing_integration_outbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Type = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Envelope = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    Attempts = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LastError = table.Column<string>(type: "NVARCHAR2(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_einvoicing_integration_outbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_einvoicing_settings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Enabled = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    Environment = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    IssuerRegistrationNumber = table.Column<string>(type: "NVARCHAR2(9)", maxLength: 9, nullable: false),
                    BranchCode = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    ActivityCode = table.Column<string>(type: "NVARCHAR2(6)", maxLength: 6, nullable: false),
                    ClientId = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    ProtectedClientSecret = table.Column<string>(type: "NCLOB", maxLength: 8000, nullable: false),
                    ProtectedCertificate = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false),
                    ProtectedCertificatePassword = table.Column<string>(type: "NCLOB", maxLength: 8000, nullable: false),
                    CertificateSubject = table.Column<string>(type: "NVARCHAR2(1000)", maxLength: 1000, nullable: true),
                    CertificateThumbprint = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    CertificateNotAfter = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_einvoicing_settings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_companies_TenantId",
                table: "erp_einvoicing_companies",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_companies_TenantId_Code",
                table: "erp_einvoicing_companies",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_integration_inbox_ProcessedAt",
                table: "erp_einvoicing_integration_inbox",
                column: "ProcessedAt");

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_integration_outbox_SentAt_OccurredAt",
                table: "erp_einvoicing_integration_outbox",
                columns: new[] { "SentAt", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_settings_TenantId",
                table: "erp_einvoicing_settings",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_settings_TenantId_CompanyCode",
                table: "erp_einvoicing_settings",
                columns: new[] { "TenantId", "CompanyCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_einvoicing_companies");

            migrationBuilder.DropTable(
                name: "erp_einvoicing_integration_inbox");

            migrationBuilder.DropTable(
                name: "erp_einvoicing_integration_outbox");

            migrationBuilder.DropTable(
                name: "erp_einvoicing_settings");
        }
    }
}
