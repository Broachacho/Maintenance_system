using DwccWorkOrderSystem.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DwccWorkOrderSystem.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261214022000_AddAuditIpAndCategoryUpdatedAt")]
    public partial class AddAuditIpAndCategoryUpdatedAt : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IpAddress",
                table: "AuditLogs",
                type: "varchar(45)",
                maxLength: 45,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Categories",
                type: "datetime(6)",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "IpAddress", table: "AuditLogs");
            migrationBuilder.DropColumn(name: "UpdatedAt", table: "Categories");
        }
    }
}
