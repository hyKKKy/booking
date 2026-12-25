namespace booking.Services.Audit
{
    public static class AuditActions
    {
        public const string BookingConfirmed = "booking.confirmed";
        public const string BookingCancelled = "booking.cancelled";
        public const string BookingCheckedIn = "booking.checked_in";
        public const string BookingCheckedOut = "booking.checked_out";

        public const string HotelCreated = "hotel.created";
        public const string HotelUpdated = "hotel.updated";
        public const string HotelApproved = "hotel.approved";
        public const string HotelSuspended = "hotel.suspended";
        public const string HotelReturnedToReview = "hotel.returned_to_review";

        public const string RoomTypeCreated = "room_type.created";
        public const string RoomTypeUpdated = "room_type.updated";
        public const string RoomCreated = "room.created";
        public const string RoomUpdated = "room.updated";

        public const string PricesSet = "prices.set";
        public const string PricesRemoved = "prices.removed";

        public const string PhotoApproved = "photo.approved";
        public const string PhotoRejected = "photo.rejected";
        public const string PhotoDeleted = "photo.deleted";

        public const string MemberRemoved = "member.removed";
        public const string InvitationCreated = "invitation.created";
        public const string InvitationRevoked = "invitation.revoked";
        public const string InvitationAccepted = "invitation.accepted";

        public const string ReviewCreated = "review.created";
        public const string ReviewHidden = "review.hidden";
        public const string ReviewRestored = "review.restored";

        public const string PasswordReset = "auth.password_reset";
        public const string PasswordChanged = "auth.password_changed";
    }

    public static class AuditTargets
    {
        public const string Booking = "booking";
        public const string Hotel = "hotel";
        public const string RoomType = "room_type";
        public const string Room = "room";
        public const string Photo = "photo";
        public const string User = "user";
        public const string Invitation = "invitation";
        public const string Review = "review";
    }
}
