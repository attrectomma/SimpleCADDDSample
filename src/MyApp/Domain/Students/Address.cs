namespace MyApp.Domain.Students;

public sealed record Address(Street Street, City City, State? State, ZipCode ZipCode, Country Country);
