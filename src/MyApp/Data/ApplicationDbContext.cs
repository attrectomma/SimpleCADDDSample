using Microsoft.EntityFrameworkCore;
using MyApp.Domain.Courses;
using MyApp.Domain.Students;

namespace MyApp.Data;

public partial class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : DbContext(options),
      IUnitOfWork,
      IRepository<RegisteredStudent, StudentId>,
      IRepository<ApprovedStudent, StudentId>,
      IRepository<Course, CourseId>
{
    public DbSet<Student> Students => Set<Student>();

    public DbSet<RegisteredStudent> RegisteredStudents => Set<RegisteredStudent>();

    public DbSet<ApprovedStudent> ApprovedStudents => Set<ApprovedStudent>();

    public DbSet<Course> Courses => Set<Course>();

    public IRepository<TAggregate, TKey> GetRepository<TAggregate, TKey>() where TAggregate : class
    {
        if (this is IRepository<TAggregate, TKey> repository)
            return repository;

        throw new NotSupportedException(
            $"No repository registered for aggregate '{typeof(TAggregate).Name}' " +
            $"with key '{typeof(TKey).Name}'.");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new StudentConfiguration());
        modelBuilder.ApplyConfiguration(new CourseConfiguration());

        // Many-to-many: ApprovedStudent <-> Course via a join table (bidirectional).
        modelBuilder.Entity<ApprovedStudent>()
            .HasMany(s => s.Courses)
            .WithMany(c => c.Students)
            .UsingEntity(j => j.ToTable("StudentCourseSubscriptions"));
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        // Auto-increment Version shadow property on tracked aggregates whose
        // navigations changed (e.g., many-to-many join table inserts). This
        // forces a row UPDATE so that xmin advances and optimistic concurrency
        // detects conflicting writes.
        ChangeTracker.DetectChanges();

        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is EntityState.Detached or EntityState.Deleted)
                continue;

            if (entry.Metadata.FindProperty("Version") is null)
                continue;

            if (entry.Navigations.Any(n => n.IsModified))
                entry.Property("Version").CurrentValue = (int)entry.Property("Version").CurrentValue! + 1;
        }

        return await base.SaveChangesAsync(cancellationToken);
    }
}
