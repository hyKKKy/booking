namespace booking.Common
{
    // One place for the limits that DTO validation, the database column sizes and the tests share.
    public static class HotelLimits
    {
        public const int NameMin = 2;
        public const int NameMax = 100;
        public const int AddressMin = 5;
        public const int AddressMax = 200;
        public const int CityMin = 2;
        public const int CityMax = 100;
        public const int DescriptionMax = 500;

        // Hotels one partner may have waiting for review, so the queue cannot be flooded.
        public const int PendingPerOwnerMax = 5;
    }

    public static class InvitationLimits
    {
        public const int LifetimeDays = 7;
        public const int PendingPerHotelMax = 20;

        // Longer than the tokens issued, only to stop absurd request sizes.
        public const int TokenMax = 128;
    }

    public static class RoomTypeLimits
    {
        public const int NameMin = 2;
        public const int NameMax = 50;
        public const int CapacityMin = 1;
        public const int CapacityMax = 10;
        public const string BasePriceMin = "0.01";
        public const string BasePriceMax = "100000";
        public const int DescriptionMax = 200;
    }

    public static class UserLimits
    {
        public const int NameMin = 2;
        public const int NameMax = 100;
        public const int EmailMax = 254;
        public const int PasswordMin = 8;

        // bcrypt only reads the first 72 bytes, so a longer password would silently lose its tail.
        public const int PasswordMaxBytes = 72;

        // Login accepts any length up to this: it only has to stop absurd request sizes.
        public const int LoginPasswordMaxChars = 128;

        // Longer than the tokens issued, only to stop absurd request sizes.
        public const int ConfirmationTokenMax = 128;
    }

    public static class RoomLimits
    {
        public const int NumberMax = 6;
    }
}
