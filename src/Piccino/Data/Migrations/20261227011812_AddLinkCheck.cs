using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Piccino.Data.Migrations
{
    public partial class AddLinkCheck : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CheckError",
                table: "ShortLinks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CheckedAt",
                table: "ShortLinks",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsKept",
                table: "ShortLinks",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CheckError",
                table: "ShortLinks");

            migrationBuilder.DropColumn(
                name: "CheckedAt",
                table: "ShortLinks");

            migrationBuilder.DropColumn(
                name: "IsKept",
                table: "ShortLinks");
        }
    }
}
