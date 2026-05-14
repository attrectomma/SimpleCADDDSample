using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyApp.Data.Migrations;

/// <inheritdoc />
public partial class AddStudentTypeDiscriminator : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_StudentCourseSubscriptions_Students_StudentId",
            table: "StudentCourseSubscriptions");

        migrationBuilder.DropPrimaryKey(
            name: "PK_StudentCourseSubscriptions",
            table: "StudentCourseSubscriptions");

        migrationBuilder.DropIndex(
            name: "IX_StudentCourseSubscriptions_StudentId",
            table: "StudentCourseSubscriptions");

        migrationBuilder.RenameColumn(
            name: "StudentId",
            table: "StudentCourseSubscriptions",
            newName: "ApprovedStudentId");

        migrationBuilder.AddColumn<string>(
            name: "StudentType",
            table: "Students",
            type: "character varying(13)",
            maxLength: 13,
            nullable: false,
            defaultValue: "Approved");

        migrationBuilder.AddPrimaryKey(
            name: "PK_StudentCourseSubscriptions",
            table: "StudentCourseSubscriptions",
            columns: new[] { "ApprovedStudentId", "CoursesId" });

        migrationBuilder.CreateIndex(
            name: "IX_StudentCourseSubscriptions_CoursesId",
            table: "StudentCourseSubscriptions",
            column: "CoursesId");

        migrationBuilder.AddForeignKey(
            name: "FK_StudentCourseSubscriptions_Students_ApprovedStudentId",
            table: "StudentCourseSubscriptions",
            column: "ApprovedStudentId",
            principalTable: "Students",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_StudentCourseSubscriptions_Students_ApprovedStudentId",
            table: "StudentCourseSubscriptions");

        migrationBuilder.DropPrimaryKey(
            name: "PK_StudentCourseSubscriptions",
            table: "StudentCourseSubscriptions");

        migrationBuilder.DropIndex(
            name: "IX_StudentCourseSubscriptions_CoursesId",
            table: "StudentCourseSubscriptions");

        migrationBuilder.DropColumn(
            name: "StudentType",
            table: "Students");

        migrationBuilder.RenameColumn(
            name: "ApprovedStudentId",
            table: "StudentCourseSubscriptions",
            newName: "StudentId");

        migrationBuilder.AddPrimaryKey(
            name: "PK_StudentCourseSubscriptions",
            table: "StudentCourseSubscriptions",
            columns: new[] { "CoursesId", "StudentId" });

        migrationBuilder.CreateIndex(
            name: "IX_StudentCourseSubscriptions_StudentId",
            table: "StudentCourseSubscriptions",
            column: "StudentId");

        migrationBuilder.AddForeignKey(
            name: "FK_StudentCourseSubscriptions_Students_StudentId",
            table: "StudentCourseSubscriptions",
            column: "StudentId",
            principalTable: "Students",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }
}
