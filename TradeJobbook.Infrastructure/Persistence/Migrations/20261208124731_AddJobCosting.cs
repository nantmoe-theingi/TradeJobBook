using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TradeJobbook.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddJobCosting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CustomerCharge",
                table: "WorkOrders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CustomerChargeSetAtUtc",
                table: "WorkOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CustomerChargeSetByUserId",
                table: "WorkOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitCost",
                table: "MaterialUsages",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UnitCostSetAtUtc",
                table: "MaterialUsages",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "UnitCostSetByUserId",
                table: "MaterialUsages",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "JobCosts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ChangedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ChangedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobCosts", x => x.Id);
                    table.CheckConstraint("CK_JobCosts_Amount", "\"Amount\" >= 0 AND \"Amount\" <= 999999.99");
                    table.CheckConstraint("CK_JobCosts_ChangedBy", "(\"ChangedByUserId\" IS NULL) = (\"ChangedAtUtc\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_JobCosts_AspNetUsers_ChangedByUserId",
                        column: x => x.ChangedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobCosts_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobCosts_WorkOrders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "WorkOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnicianCostRates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TechnicianId = table.Column<Guid>(type: "uuid", nullable: false),
                    HourlyRate = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnicianCostRates", x => x.Id);
                    table.CheckConstraint("CK_TechnicianCostRates_HourlyRate", "\"HourlyRate\" >= 0 AND \"HourlyRate\" <= 500.00");
                    table.ForeignKey(
                        name: "FK_TechnicianCostRates_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TechnicianCostRates_Technicians_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "Technicians",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrders_CustomerChargeSetByUserId",
                table: "WorkOrders",
                column: "CustomerChargeSetByUserId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkOrders_CustomerCharge",
                table: "WorkOrders",
                sql: "\"CustomerCharge\" IS NULL OR (\"CustomerCharge\" >= 0 AND \"CustomerCharge\" <= 999999.99 AND \"Status\" = 'Completed')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkOrders_CustomerChargeSetBy",
                table: "WorkOrders",
                sql: "(\"CustomerCharge\" IS NULL) = (\"CustomerChargeSetByUserId\" IS NULL AND \"CustomerChargeSetAtUtc\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_MaterialUsages_UnitCostSetByUserId",
                table: "MaterialUsages",
                column: "UnitCostSetByUserId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MaterialUsages_UnitCost",
                table: "MaterialUsages",
                sql: "\"UnitCost\" IS NULL OR (\"UnitCost\" >= 0 AND \"UnitCost\" <= 999999.99)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MaterialUsages_UnitCostSetBy",
                table: "MaterialUsages",
                sql: "(\"UnitCost\" IS NULL) = (\"UnitCostSetByUserId\" IS NULL AND \"UnitCostSetAtUtc\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_JobCosts_ChangedByUserId",
                table: "JobCosts",
                column: "ChangedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_JobCosts_CreatedByUserId",
                table: "JobCosts",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_JobCosts_WorkOrderId_CreatedAtUtc",
                table: "JobCosts",
                columns: new[] { "WorkOrderId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TechnicianCostRates_CreatedByUserId",
                table: "TechnicianCostRates",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnicianCostRates_TechnicianId_EffectiveFrom",
                table: "TechnicianCostRates",
                columns: new[] { "TechnicianId", "EffectiveFrom" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_MaterialUsages_AspNetUsers_UnitCostSetByUserId",
                table: "MaterialUsages",
                column: "UnitCostSetByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkOrders_AspNetUsers_CustomerChargeSetByUserId",
                table: "WorkOrders",
                column: "CustomerChargeSetByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MaterialUsages_AspNetUsers_UnitCostSetByUserId",
                table: "MaterialUsages");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkOrders_AspNetUsers_CustomerChargeSetByUserId",
                table: "WorkOrders");

            migrationBuilder.DropTable(
                name: "JobCosts");

            migrationBuilder.DropTable(
                name: "TechnicianCostRates");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrders_CustomerChargeSetByUserId",
                table: "WorkOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkOrders_CustomerCharge",
                table: "WorkOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkOrders_CustomerChargeSetBy",
                table: "WorkOrders");

            migrationBuilder.DropIndex(
                name: "IX_MaterialUsages_UnitCostSetByUserId",
                table: "MaterialUsages");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MaterialUsages_UnitCost",
                table: "MaterialUsages");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MaterialUsages_UnitCostSetBy",
                table: "MaterialUsages");

            migrationBuilder.DropColumn(
                name: "CustomerCharge",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "CustomerChargeSetAtUtc",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "CustomerChargeSetByUserId",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "UnitCost",
                table: "MaterialUsages");

            migrationBuilder.DropColumn(
                name: "UnitCostSetAtUtc",
                table: "MaterialUsages");

            migrationBuilder.DropColumn(
                name: "UnitCostSetByUserId",
                table: "MaterialUsages");
        }
    }
}
