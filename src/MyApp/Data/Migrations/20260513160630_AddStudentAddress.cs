using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyApp.Data.Migrations;

/// <inheritdoc />
public partial class AddStudentAddress : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Address_City",
            table: "Students",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "Unknown");

        migrationBuilder.AddColumn<string>(
            name: "Address_Country",
            table: "Students",
            type: "character varying(2)",
            maxLength: 2,
            nullable: false,
            defaultValue: "US");

        migrationBuilder.AddColumn<string>(
            name: "Address_State",
            table: "Students",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Address_Street",
            table: "Students",
            type: "character varying(200)",
            maxLength: 200,
            nullable: false,
            defaultValue: "Unknown");

        migrationBuilder.AddColumn<string>(
            name: "Address_ZipCode",
            table: "Students",
            type: "character varying(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "00000");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Address_City",
            table: "Students");

        migrationBuilder.DropColumn(
            name: "Address_Country",
            table: "Students");

        migrationBuilder.DropColumn(
            name: "Address_State",
            table: "Students");

        migrationBuilder.DropColumn(
            name: "Address_Street",
            table: "Students");

        migrationBuilder.DropColumn(
            name: "Address_ZipCode",
            table: "Students");
    }
}
