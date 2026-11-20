using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TradeJobbook.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeedStartingServiceCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "ServiceCategories",
                columns: new[] { "Id", "IsActive", "Name", "TradeTypeId" },
                values: new object[,]
                {
                    { new Guid("0535d3c4-0e5e-486e-94cc-02445343343a"), true, "Other electrical", new Guid("32b72431-67f8-406e-a424-b66301c6a26c") },
                    { new Guid("069bede7-90a5-4afa-901a-ce46cac351d2"), true, "Other plumbing", new Guid("03267ca6-6577-47c7-9804-83f5e2e7714c") },
                    { new Guid("52b72722-67cb-4cfb-8fe4-4eaa024f2c1b"), true, "Faulty power point or switch", new Guid("32b72431-67f8-406e-a424-b66301c6a26c") },
                    { new Guid("66e96b33-a4a1-4a75-a933-e52920b86834"), true, "Burst or leaking pipe", new Guid("03267ca6-6577-47c7-9804-83f5e2e7714c") },
                    { new Guid("9cb639fa-d160-4722-bf01-f2837b696aec"), true, "Lighting", new Guid("32b72431-67f8-406e-a424-b66301c6a26c") },
                    { new Guid("ae0877f0-1ff1-494c-a486-2d2ddcdb184b"), true, "Blocked drain", new Guid("03267ca6-6577-47c7-9804-83f5e2e7714c") },
                    { new Guid("c00a0e25-808f-4067-a62f-dd622d1825ce"), true, "Switchboard", new Guid("32b72431-67f8-406e-a424-b66301c6a26c") },
                    { new Guid("c3d56878-358f-4552-af2b-aa0ba0fd47b8"), true, "Leaking tap or toilet", new Guid("03267ca6-6577-47c7-9804-83f5e2e7714c") },
                    { new Guid("e3de5cbb-48c2-4b9b-a1fc-b2bd139bc8a0"), true, "Hot water", new Guid("03267ca6-6577-47c7-9804-83f5e2e7714c") },
                    { new Guid("ef598d2d-5af2-41a9-b964-3b97ac27cc84"), true, "Power outage", new Guid("32b72431-67f8-406e-a424-b66301c6a26c") }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: new Guid("0535d3c4-0e5e-486e-94cc-02445343343a"));

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: new Guid("069bede7-90a5-4afa-901a-ce46cac351d2"));

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: new Guid("52b72722-67cb-4cfb-8fe4-4eaa024f2c1b"));

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: new Guid("66e96b33-a4a1-4a75-a933-e52920b86834"));

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: new Guid("9cb639fa-d160-4722-bf01-f2837b696aec"));

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: new Guid("ae0877f0-1ff1-494c-a486-2d2ddcdb184b"));

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: new Guid("c00a0e25-808f-4067-a62f-dd622d1825ce"));

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: new Guid("c3d56878-358f-4552-af2b-aa0ba0fd47b8"));

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: new Guid("e3de5cbb-48c2-4b9b-a1fc-b2bd139bc8a0"));

            migrationBuilder.DeleteData(
                table: "ServiceCategories",
                keyColumn: "Id",
                keyValue: new Guid("ef598d2d-5af2-41a9-b964-3b97ac27cc84"));
        }
    }
}
