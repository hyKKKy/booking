namespace booking.Entities.Enums
{
    public enum PaymentStatus
    {
        RequiresAction, // the guest has not paid yet
        Succeeded,
        Refunded
    }
}
