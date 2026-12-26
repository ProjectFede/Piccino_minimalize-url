using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Piccino.Data.Migrations
{
    public partial class AddPinOrder : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PinOrder",
                table: "ShortLinks",
                type: "INTEGER",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PinOrder",
                table: "ShortLinks");
        }
    }
}
