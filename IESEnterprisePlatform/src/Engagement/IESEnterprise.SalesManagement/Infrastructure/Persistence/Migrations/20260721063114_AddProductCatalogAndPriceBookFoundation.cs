using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProductCatalogAndPriceBookFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProductBundles",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParentProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    RollUpPricingBehavior = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductBundles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProductFamilies",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductFamilies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Products",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    ProductCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PictureAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProductFamilyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    HardwareTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    CpuSpecificationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RegionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsQuantityEditable = table.Column<bool>(type: "bit", nullable: false),
                    QuantityScale = table.Column<int>(type: "int", nullable: false),
                    DefaultQuantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    BatchQuantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    PricingMethod = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    IsPricingMethodEditable = table.Column<bool>(type: "bit", nullable: false),
                    IsPriceEditable = table.Column<bool>(type: "bit", nullable: false),
                    SubscriptionPricingType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    SubscriptionTermMonths = table.Column<int>(type: "int", nullable: true),
                    DefaultPricingTableId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BlockPricingDimension = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    IsCostEditable = table.Column<bool>(type: "bit", nullable: false),
                    CostScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsOptional = table.Column<bool>(type: "bit", nullable: false),
                    IsPriceHiddenInSearch = table.Column<bool>(type: "bit", nullable: false),
                    PercentOfTotalRate = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    PercentOfTotalBase = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    PercentOfTotalCategory = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PercentOfTotalConstraint = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PercentOfTotalTargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsIncludedInPercentOfTotal = table.Column<bool>(type: "bit", nullable: false),
                    ExcludedFromPercentOfTotalCategory = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsNonDiscountable = table.Column<bool>(type: "bit", nullable: false),
                    IsNonPartnerDiscountable = table.Column<bool>(type: "bit", nullable: false),
                    DiscountScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DiscountCategory = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TermDiscountScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CompoundDiscountRate = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    TermDiscountLevel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    IsExcludedFromOpportunity = table.Column<bool>(type: "bit", nullable: false),
                    IsHidden = table.Column<bool>(type: "bit", nullable: false),
                    GeneratesContractedPrice = table.Column<bool>(type: "bit", nullable: false),
                    AssetConversionBehavior = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    AssetAmendmentBehavior = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    SubscriptionType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ChargeType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsTaxable = table.Column<bool>(type: "bit", nullable: false),
                    BillingType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    TaxCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Products", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProductBundleComponents",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductBundleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ComponentProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DefaultQuantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    MinQuantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    MaxQuantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    IsRequired = table.Column<bool>(type: "bit", nullable: false),
                    IsPriceRolledUp = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductBundleComponents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductBundleComponents_ProductBundles_ProductBundleId",
                        column: x => x.ProductBundleId,
                        principalSchema: "sales",
                        principalTable: "ProductBundles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProductAttributes",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttributeName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    AttributeType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AttributeValue = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsPricingDimension = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsRequired = table.Column<bool>(type: "bit", nullable: false),
                    DefaultValue = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AllowedValues = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductAttributes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductAttributes_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "sales",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProductCosts",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MinQuantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    MaxQuantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    UnitCost = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    EffectiveFrom = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    EffectiveTo = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductCosts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductCosts_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "sales",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductAttributes_ProductId",
                schema: "sales",
                table: "ProductAttributes",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductBundleComponents_ComponentProductId",
                schema: "sales",
                table: "ProductBundleComponents",
                column: "ComponentProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductBundleComponents_ProductBundleId",
                schema: "sales",
                table: "ProductBundleComponents",
                column: "ProductBundleId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductBundles_ParentProductId",
                schema: "sales",
                table: "ProductBundles",
                column: "ParentProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductBundles_TenantId",
                schema: "sales",
                table: "ProductBundles",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductBundles_TenantId_BusinessUnitId",
                schema: "sales",
                table: "ProductBundles",
                columns: new[] { "TenantId", "BusinessUnitId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductCosts_ProductId",
                schema: "sales",
                table: "ProductCosts",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductFamilies_TenantId_Name",
                schema: "sales",
                table: "ProductFamilies",
                columns: new[] { "TenantId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Products_TenantId",
                schema: "sales",
                table: "Products",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_TenantId_BusinessUnitId",
                schema: "sales",
                table: "Products",
                columns: new[] { "TenantId", "BusinessUnitId" });

            migrationBuilder.CreateIndex(
                name: "IX_Products_TenantId_BusinessUnitId_ProductCode",
                schema: "sales",
                table: "Products",
                columns: new[] { "TenantId", "BusinessUnitId", "ProductCode" },
                unique: true,
                filter: "[ProductCode] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductAttributes",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "ProductBundleComponents",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "ProductCosts",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "ProductFamilies",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "ProductBundles",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "Products",
                schema: "sales");
        }
    }
}
