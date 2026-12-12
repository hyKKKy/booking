namespace booking.Common
{
    // Details are extra machine-readable fields for the error response.
    public record Error(ErrorType Type, string Message, IReadOnlyDictionary<string, object?>? Details = null);
}
