using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyApp.Data.Migrations;

/// <inheritdoc />
public partial class AddConcurrencyAndBidirectionalNav : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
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

        migrationBuilder.RenameColumn(
            name: "ApprovedStudentId",
            table: "StudentCourseSubscriptions",
            newName: "StudentsId");

        migrationBuilder.AddColumn<int>(
            name: "Version",
            table: "Students",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<uint>(
            name: "xmin",
            table: "Students",
            type: "xid",
            rowVersion: true,
            nullable: false,
            defaultValue: 0u);

        migrationBuilder.AddColumn<int>(
            name: "Version",
            table: "Courses",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<uint>(
            name: "xmin",
            table: "Courses",
            type: "xid",
            rowVersion: true,
            nullable: false,
            defaultValue: 0u);

        migrationBuilder.AddPrimaryKey(
            name: "PK_StudentCourseSubscriptions",
            table: "StudentCourseSubscriptions",
            columns: new[] { "CoursesId", "StudentsId" });

        migrationBuilder.CreateIndex(
            name: "IX_StudentCourseSubscriptions_StudentsId",
            table: "StudentCourseSubscriptions",
            column: "StudentsId");

        migrationBuilder.AddForeignKey(
            name: "FK_StudentCourseSubscriptions_Students_StudentsId",
            table: "StudentCourseSubscriptions",
            column: "StudentsId",
            principalTable: "Students",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_StudentCourseSubscriptions_Students_StudentsId",
            table: "StudentCourseSubscriptions");

        migrationBuilder.DropPrimaryKey(
            name: "PK_StudentCourseSubscriptions",
            table: "StudentCourseSubscriptions");

        migrationBuilder.DropIndex(
            name: "IX_StudentCourseSubscriptions_StudentsId",
            table: "StudentCourseSubscriptions");

        migrationBuilder.DropColumn(
            name: "Version",
            table: "Students");

        migrationBuilder.DropColumn(
            name: "xmin",
            table: "Students");

        migrationBuilder.DropColumn(
            name: "Version",
            table: "Courses");

        migrationBuilder.DropColumn(
            name: "xmin",
            table: "Courses");

        migrationBuilder.RenameColumn(
            name: "StudentsId",
            table: "StudentCourseSubscriptions",
            newName: "ApprovedStudentId");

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
}
