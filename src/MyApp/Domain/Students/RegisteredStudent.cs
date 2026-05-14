namespace MyApp.Domain.Students;

public sealed record RegisteredStudent : Student
{
    // Required by EF Core materialiser.
    private RegisteredStudent() { }

    private RegisteredStudent(StudentId id, Address address) : base(id, address) { }

    public static RegisteredStudent Register(Address address) => new(StudentId.New(), address);

    public ApprovedStudent Approve() => ApprovedStudent.FromRegistered(Id, Address);
}
