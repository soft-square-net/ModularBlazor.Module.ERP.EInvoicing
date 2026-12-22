using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class PostedDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_einvoicing_documents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Kind = table.Column<string>(type: "NVARCHAR2(12)", maxLength: 12, nullable: false),
                    Number = table.Column<string>(type: "NVARCHAR2(40)", maxLength: 40, nullable: false),
                    Date = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    Currency = table.Column<string>(type: "NVARCHAR2(3)", maxLength: 3, nullable: false),
                    PartyCode = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    PartyNameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    PartyNameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    PartyTaxNumber = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    OriginalNumber = table.Column<string>(type: "NVARCHAR2(40)", maxLength: 40, nullable: true),
                    Net = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: false),
                    Tax = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: false),
                    Gross = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: false),
                    PostedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_einvoicing_documents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_einvoicing_items",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    UnitCode = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    EtaCodeType = table.Column<string>(type: "NVARCHAR2(3)", maxLength: 3, nullable: true),
                    EtaCode = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    SourceVersion = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_einvoicing_items", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_einvoicing_parties",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    TaxRegistrationNumber = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    Country = table.Column<string>(type: "NVARCHAR2(2)", maxLength: 2, nullable: false),
                    IsCustomer = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    SourceVersion = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_einvoicing_parties", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_einvoicing_units",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    EtaUnitCode = table.Column<string>(type: "NVARCHAR2(5)", maxLength: 5, nullable: true),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    SourceVersion = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_einvoicing_units", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "document_lines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    LineNumber = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ItemCode = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: true),
                    Description = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: false),
                    Quantity = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: false),
                    DiscountPercent = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    TaxCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    TaxRate = table.Column<decimal>(type: "DECIMAL(9,4)", precision: 9, scale: 4, nullable: false),
                    Net = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: false),
                    Tax = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: false),
                    DocumentId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_document_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_document_lines_erp_einvoicing_documents_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "erp_einvoicing_documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_document_lines_DocumentId",
                table: "document_lines",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_documents_TenantId",
                table: "erp_einvoicing_documents",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_documents_TenantId_CompanyCode_Date",
                table: "erp_einvoicing_documents",
                columns: new[] { "TenantId", "CompanyCode", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_documents_TenantId_CompanyCode_Number",
                table: "erp_einvoicing_documents",
                columns: new[] { "TenantId", "CompanyCode", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_items_TenantId",
                table: "erp_einvoicing_items",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_items_TenantId_Code",
                table: "erp_einvoicing_items",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_parties_TenantId",
                table: "erp_einvoicing_parties",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_parties_TenantId_Code",
                table: "erp_einvoicing_parties",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_units_TenantId",
                table: "erp_einvoicing_units",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_einvoicing_units_TenantId_Code",
                table: "erp_einvoicing_units",
                columns: new[] { "TenantId", "Code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "document_lines");

            migrationBuilder.DropTable(
                name: "erp_einvoicing_items");

            migrationBuilder.DropTable(
                name: "erp_einvoicing_parties");

            migrationBuilder.DropTable(
                name: "erp_einvoicing_units");

            migrationBuilder.DropTable(
                name: "erp_einvoicing_documents");
        }
    }
}
