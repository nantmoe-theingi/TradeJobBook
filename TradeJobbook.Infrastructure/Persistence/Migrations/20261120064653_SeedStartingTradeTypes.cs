using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TradeJobbook.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeedStartingTradeTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "TradeTypes",
                columns: new[] { "Id", "IsActive", "Name" },
                values: new object[,]
                {
                    { new Guid("03267ca6-6577-47c7-9804-83f5e2e7714c"), true, "Plumbing" },
                    { new Guid("32b72431-67f8-406e-a424-b66301c6a26c"), true, "Electrical" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "TradeTypes",
                keyColumn: "Id",
                keyValue: new Guid("03267ca6-6577-47c7-9804-83f5e2e7714c"));

            migrationBuilder.DeleteData(
                table: "TradeTypes",
                keyColumn: "Id",
                keyValue: new Guid("32b72431-67f8-406e-a424-b66301c6a26c"));
        }
    }
}
