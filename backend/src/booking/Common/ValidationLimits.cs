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

    public static class RoomLimits
    {
        public const int NumberMax = 6;
    }
}
