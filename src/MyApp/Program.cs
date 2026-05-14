using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MyApp.Data;
using MyApp.Endpoints.Courses;
using MyApp.Endpoints.Students;
using MyApp.Endpoints.StudentCourseSubscription;
using MyApp.Infrastructure;
using MyApp.Services.StudentCourseSubscription;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// IUnitOfWork resolves the already-scoped ApplicationDbContext.
// Do NOT use AddScoped<IUnitOfWork, ApplicationDbContext>() — that creates a second instance.
builder.Services.AddScoped<IUnitOfWork>(sp =>
    sp.GetRequiredService<ApplicationDbContext>());

builder.Services.AddScoped<IStudentQueries, DbContextStudentQueries>();
builder.Services.AddScoped<ICourseQueries, DbContextCourseQueries>();
builder.Services.AddScoped<IStudentSubscriptionService, StudentSubscriptionService>();

builder.Services.AddValidatorsFromAssemblyContaining<Program>();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();

app.MapOpenApi();
app.MapScalarApiReference();

app.MapGet("/", () => Results.Redirect("/scalar/v1")).ExcludeFromDescription();

app.UseHttpsRedirection();

app.MapRegisterStudentEndpoint();
app.MapGetStudentByIdEndpoint();
app.MapListStudentsEndpoint();
app.MapApproveStudentEndpoint();
app.MapUpdateStudentAddressEndpoint();
app.MapCreateCourseEndpoint();
app.MapUpdateCourseEndpoint();
app.MapGetCourseByIdEndpoint();
app.MapListCoursesEndpoint();
app.MapAddCourseSessionEndpoint();
app.MapRemoveCourseSessionEndpoint();
app.MapGetCourseSessionsEndpoint();
app.MapStudentCourseSubscriptionEndpoint();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await dbContext.Database.MigrateAsync();
    await DevelopmentSeeder.SeedAsync(dbContext);
}

app.Run();

// Exposed for WebApplicationFactory in integration tests.
public partial class Program { }
