using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TradeJobbook.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddJobCompletion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAtUtc",
                table: "WorkOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompletedByUserId",
                table: "WorkOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CompletedVisitCount",
                table: "WorkOrders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "CompletionSummary",
                table: "WorkOrders",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartedAtUtc",
                table: "WorkOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "StartedByUserId",
                table: "WorkOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAtUtc",
                table: "Appointments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompletedByUserId",
                table: "Appointments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Outcome",
                table: "Appointments",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OutcomeReason",
                table: "Appointments",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "JobAttachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    OriginalFileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    StoragePath = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Caption = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobAttachments", x => x.Id);
                    table.CheckConstraint("CK_JobAttachments_FileSize", "\"FileSizeBytes\" > 0 AND \"FileSizeBytes\" <= 10485760");
                    table.ForeignKey(
                        name: "FK_JobAttachments_Appointments_AppointmentId",
                        column: x => x.AppointmentId,
                        principalTable: "Appointments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobAttachments_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobAttachments_WorkOrders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "WorkOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "JobNotes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobNotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobNotes_Appointments_AppointmentId",
                        column: x => x.AppointmentId,
                        principalTable: "Appointments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobNotes_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobNotes_WorkOrders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "WorkOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LabourEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    TechnicianId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LabourEntries", x => x.Id);
                    table.CheckConstraint("CK_LabourEntries_EndAfterStart", "\"EndUtc\" > \"StartUtc\"");
                    table.CheckConstraint("CK_LabourEntries_MaxDuration", "\"EndUtc\" - \"StartUtc\" <= interval '12 hours'");
                    table.ForeignKey(
                        name: "FK_LabourEntries_Appointments_AppointmentId",
                        column: x => x.AppointmentId,
                        principalTable: "Appointments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LabourEntries_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LabourEntries_Technicians_TechnicianId",
                        column: x => x.TechnicianId,
                        principalTable: "Technicians",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LabourEntries_WorkOrders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "WorkOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MaterialUsages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    AppointmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    Unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaterialUsages", x => x.Id);
                    table.CheckConstraint("CK_MaterialUsages_QuantityPositive", "\"Quantity\" > 0");
                    table.ForeignKey(
                        name: "FK_MaterialUsages_Appointments_AppointmentId",
                        column: x => x.AppointmentId,
                        principalTable: "Appointments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaterialUsages_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaterialUsages_WorkOrders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "WorkOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrders_CompletedByUserId",
                table: "WorkOrders",
                column: "CompletedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrders_StartedByUserId",
                table: "WorkOrders",
                column: "StartedByUserId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkOrders_CompletedVisitCount",
                table: "WorkOrders",
                sql: "\"CompletedVisitCount\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkOrders_Completion",
                table: "WorkOrders",
                sql: "(\"Status\" = 'Completed') = (\"CompletedAtUtc\" IS NOT NULL AND \"CompletedByUserId\" IS NOT NULL AND \"CompletionSummary\" IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_CompletedByUserId",
                table: "Appointments",
                column: "CompletedByUserId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Appointments_Completion",
                table: "Appointments",
                sql: "(\"Status\" = 'Completed') = (\"Outcome\" IS NOT NULL AND \"CompletedAtUtc\" IS NOT NULL AND \"CompletedByUserId\" IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Appointments_OutcomeReason",
                table: "Appointments",
                sql: "(\"Outcome\" = 'NeedsAnotherVisit') = (\"OutcomeReason\" IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_JobAttachments_AppointmentId",
                table: "JobAttachments",
                column: "AppointmentId");

            migrationBuilder.CreateIndex(
                name: "IX_JobAttachments_CreatedByUserId",
                table: "JobAttachments",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_JobAttachments_WorkOrderId_CreatedAtUtc",
                table: "JobAttachments",
                columns: new[] { "WorkOrderId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_JobNotes_AppointmentId",
                table: "JobNotes",
                column: "AppointmentId");

            migrationBuilder.CreateIndex(
                name: "IX_JobNotes_CreatedByUserId",
                table: "JobNotes",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_JobNotes_WorkOrderId_CreatedAtUtc",
                table: "JobNotes",
                columns: new[] { "WorkOrderId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_LabourEntries_AppointmentId",
                table: "LabourEntries",
                column: "AppointmentId");

            migrationBuilder.CreateIndex(
                name: "IX_LabourEntries_CreatedByUserId",
                table: "LabourEntries",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_LabourEntries_TechnicianId_StartUtc",
                table: "LabourEntries",
                columns: new[] { "TechnicianId", "StartUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_LabourEntries_WorkOrderId_StartUtc",
                table: "LabourEntries",
                columns: new[] { "WorkOrderId", "StartUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MaterialUsages_AppointmentId",
                table: "MaterialUsages",
                column: "AppointmentId");

            migrationBuilder.CreateIndex(
                name: "IX_MaterialUsages_CreatedByUserId",
                table: "MaterialUsages",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_MaterialUsages_WorkOrderId",
                table: "MaterialUsages",
                column: "WorkOrderId");

            migrationBuilder.AddForeignKey(
                name: "FK_Appointments_AspNetUsers_CompletedByUserId",
                table: "Appointments",
                column: "CompletedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkOrders_AspNetUsers_CompletedByUserId",
                table: "WorkOrders",
                column: "CompletedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkOrders_AspNetUsers_StartedByUserId",
                table: "WorkOrders",
                column: "StartedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Appointments_AspNetUsers_CompletedByUserId",
                table: "Appointments");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkOrders_AspNetUsers_CompletedByUserId",
                table: "WorkOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkOrders_AspNetUsers_StartedByUserId",
                table: "WorkOrders");

            migrationBuilder.DropTable(
                name: "JobAttachments");

            migrationBuilder.DropTable(
                name: "JobNotes");

            migrationBuilder.DropTable(
                name: "LabourEntries");

            migrationBuilder.DropTable(
                name: "MaterialUsages");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrders_CompletedByUserId",
                table: "WorkOrders");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrders_StartedByUserId",
                table: "WorkOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkOrders_CompletedVisitCount",
                table: "WorkOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkOrders_Completion",
                table: "WorkOrders");

            migrationBuilder.DropIndex(
                name: "IX_Appointments_CompletedByUserId",
                table: "Appointments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Appointments_Completion",
                table: "Appointments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Appointments_OutcomeReason",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "CompletedAtUtc",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "CompletedByUserId",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "CompletedVisitCount",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "CompletionSummary",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "StartedAtUtc",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "StartedByUserId",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "CompletedAtUtc",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "CompletedByUserId",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "Outcome",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "OutcomeReason",
                table: "Appointments");
        }
    }
}
