using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyApp.Domain.Students;

namespace MyApp.Data;

public sealed class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> builder)
    {
        builder.ToTable("Students");

        builder.HasKey(x => x.Id);

        // Strongly typed ID <-> database column conversion.
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, value => StudentId.From(value))
            .HasColumnType("uuid")
            .ValueGeneratedNever(); // The domain assigns the ID, not the database.

        builder.Property<uint>("xmin")
            .HasColumnType("xid")
            .IsRowVersion();

        // Shadow property to force row updates when subscriptions change.
        builder.Property<int>("Version")
            .HasDefaultValue(0);

        // TPH discriminator: the CLR type is the state.
        builder.HasDiscriminator<string>("StudentType")
            .HasValue<RegisteredStudent>("Registered")
            .HasValue<ApprovedStudent>("Approved");

        // Address value object as owned entity (embedded columns).
        builder.OwnsOne(s => s.Address, address =>
        {
            address.Property(a => a.Street)
                .HasConversion(v => v.Value, s => Street.From(s))
                .HasColumnName("Address_Street")
                .HasMaxLength(200)
                .IsRequired();

            address.Property(a => a.City)
                .HasConversion(v => v.Value, s => City.From(s))
                .HasColumnName("Address_City")
                .HasMaxLength(100)
                .IsRequired();

            address.Property(a => a.State)
                .HasConversion(
                    v => v == null ? null : v.Value.Value,
                    s => s == null ? null : State.From(s))
                .HasColumnName("Address_State")
                .HasMaxLength(100)
                .IsRequired(false);

            address.Property(a => a.ZipCode)
                .HasConversion(v => v.Value, s => ZipCode.From(s))
                .HasColumnName("Address_ZipCode")
                .HasMaxLength(20)
                .IsRequired();

            address.Property(a => a.Country)
                .HasConversion(v => v.Value, s => Country.From(s))
                .HasColumnName("Address_Country")
                .HasMaxLength(2)
                .IsRequired();
        });

        builder.Navigation(s => s.Address).IsRequired();
    }
}
