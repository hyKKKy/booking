namespace booking.Entities.Enums
{
    public enum PaymentStatus
    {
        RequiresAction, // the guest has not paid yet
        Succeeded,
        NeedsReview, // the provider reports another amount than ours: a person has to look
        RefundPending, // the money has to go back and the provider has not accepted the refund yet
        Refunded
    }
}
