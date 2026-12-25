namespace backend.Services;

public enum TicketOperationError
{
    None,
    BadRequest,
    Forbidden,
    NotFound,
    Conflict,
}

public sealed record TicketOperationResult<T>(T? Value, TicketOperationError Error, string? Message, string? Field = null)
{
    public bool Succeeded => Error == TicketOperationError.None;

    public static TicketOperationResult<T> Success(T value) => new(value, TicketOperationError.None, null);
    public static TicketOperationResult<T> BadRequest(string message, string? field = null) => new(default, TicketOperationError.BadRequest, message, field);
    public static TicketOperationResult<T> Forbidden(string message) => new(default, TicketOperationError.Forbidden, message);
    public static TicketOperationResult<T> NotFound(string message) => new(default, TicketOperationError.NotFound, message);
    public static TicketOperationResult<T> Conflict(string message) => new(default, TicketOperationError.Conflict, message);
}
