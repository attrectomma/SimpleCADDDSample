using Microsoft.EntityFrameworkCore;
using MyApp.Domain.Courses;
using MyApp.Domain.Students;

namespace MyApp.Data;

public static class DevelopmentSeeder
{
    public static async Task SeedAsync(ApplicationDbContext dbContext)
    {
        if (await dbContext.Courses.AnyAsync())
            return;

        var courses = new[]
        {
            Course.Create(
                CourseTitle.From("Introduction to Domain-Driven Design"),
                CourseDescription.From("Learn the fundamentals of DDD including aggregates, value objects, and bounded contexts."),
                MaxCapacity.From(30)),
            Course.Create(
                CourseTitle.From("Advanced C# Programming"),
                CourseDescription.From("Deep dive into async/await, LINQ, pattern matching, and performance."),
                MaxCapacity.From(25)),
            Course.Create(
                CourseTitle.From("ASP.NET Core Minimal APIs"),
                CourseDescription.From("Build lightweight HTTP APIs with minimal boilerplate."),
                MaxCapacity.From(40)),
            Course.Create(
                CourseTitle.From("PostgreSQL for .NET Developers"),
                CourseDescription.From("Understand indexing, query optimization, and EF Core integration with PostgreSQL."),
                MaxCapacity.From(20)),
            Course.Create(
                CourseTitle.From("Software Architecture Patterns"),
                CourseDescription.From("Explore hexagonal, clean, and vertical-slice architectures."),
                MaxCapacity.From(35)),
        };

        dbContext.Courses.AddRange(courses);

        var students = new[]
        {
            RegisteredStudent.Register(MakeAddress("123 Main St", "Springfield", "IL", "62701", "US")),
            RegisteredStudent.Register(MakeAddress("456 Oak Ave", "Portland", "OR", "97201", "US")),
            RegisteredStudent.Register(MakeAddress("789 Pine Rd", "Austin", "TX", "73301", "US")),
            RegisteredStudent.Register(MakeAddress("10 Downing St", "London", null, "SW1A 2AA", "GB")),
            RegisteredStudent.Register(MakeAddress("1 Andrássy út", "Budapest", null, "1061", "HU")),
        };

        dbContext.RegisteredStudents.AddRange(students);

        await dbContext.SaveChangesAsync();
    }

    private static Address MakeAddress(string street, string city, string? state, string zip, string country)
    {
        return new Address(
            Street.From(street),
            City.From(city),
            state is not null ? State.From(state) : null,
            ZipCode.From(zip),
            Country.From(country));
    }
}
