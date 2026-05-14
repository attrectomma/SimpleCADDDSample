using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyApp.Domain.Courses;

namespace MyApp.Data;

public sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("Courses");

        builder.HasKey(x => x.Id);

        // Strongly typed ID <-> database column conversion.
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, value => CourseId.From(value))
            .HasColumnType("uuid")
            .ValueGeneratedNever(); // The domain assigns the ID, not the database.

        builder.Property(x => x.Title)
            .HasConversion(t => t.Value, v => CourseTitle.From(v))
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(x => x.Description)
            .HasConversion(d => d.Value, v => CourseDescription.From(v))
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(x => x.MaxCapacity)
            .HasConversion(m => m.Value, v => MaxCapacity.From(v))
            .IsRequired();

        builder.Property<uint>("xmin")
            .HasColumnType("xid")
            .IsRowVersion();

        // Shadow property to force row updates when subscriptions change.
        builder.Property<int>("Version")
            .HasDefaultValue(0);

        builder.OwnsMany(c => c.Sessions, sb =>
        {
            sb.ToTable("CourseSessions");

            sb.HasKey(s => s.Id);

            sb.Property(s => s.Id)
                .HasConversion(id => id.Value, value => SessionId.From(value))
                .HasColumnType("uuid")
                .ValueGeneratedNever();

            sb.Property(s => s.Title)
                .HasMaxLength(200)
                .IsRequired();

            sb.Property(s => s.StartDate)
                .IsRequired();

            sb.Property(s => s.EndDate)
                .IsRequired();
        });
    }
}
