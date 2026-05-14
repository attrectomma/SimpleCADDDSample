namespace MyApp.Domain.Students;

public abstract record Student
{
    public StudentId Id { get; private set; }

    public Address Address { get; private set; } = default!;

    // Required by EF Core materialiser.
    protected Student() { }

    protected Student(StudentId id, Address address)
    {
        Id = id;
        Address = address;
    }

    public void UpdateAddress(Address address) => Address = address;
}
