namespace booking.Common
{
    public enum ErrorType
    {
        NotFound,
        Conflict,
        Validation,
        Forbidden,
        // The server cannot do it right now; the same request may work later.
        Unavailable
    }
}
