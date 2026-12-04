namespace ConsumerComplaint.Domain.Exceptions;

public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}

public class InvalidStatusTransitionException : DomainException
{
    public InvalidStatusTransitionException(string currentStatus, string targetStatus)
        : base($"Status transition from '{currentStatus}' to '{targetStatus}' is not allowed.") { }
}

public class NotFoundException : DomainException
{
    public NotFoundException(string entityName, object key)
        : base($"{entityName} ({key}) was not found.") { }
}

public class UnauthorizedDomainException : DomainException
{
    public UnauthorizedDomainException(string message) : base(message) { }
}
