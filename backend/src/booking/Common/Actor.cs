namespace booking.Common
{
    // Who is asking, taken from the validated token.
    public sealed record Actor(Guid UserId, bool IsAdmin);
}
