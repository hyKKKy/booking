namespace booking.Services.Auth
{
    public static class AuthLimits
    {
        public static readonly TimeSpan AccessTokenLifetime = TimeSpan.FromMinutes(15);
        public static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(14);

        // Rotation cannot extend a login beyond this; after it the user signs in again.
        public static readonly TimeSpan MaxSessionLifetime = TimeSpan.FromDays(30);

        public const int MaxFailedLogins = 5;
        public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    }
}
