namespace MyApp.Domain;

public sealed class NotFoundException(string message) : Exception(message);
