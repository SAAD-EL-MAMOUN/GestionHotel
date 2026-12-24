using GestionHotel.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GestionHotel.Migrations;

[DbContext(typeof(HotelContext))]
[Migration("20261210120000_AddPublicHotelFlag")]
public partial class AddPublicHotelFlag : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<bool>(name: "IsPublic", table: "Tenants", type: "bit", nullable: false, defaultValue: false);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(name: "IsPublic", table: "Tenants");
}
