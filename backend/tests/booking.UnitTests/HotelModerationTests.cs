using booking.Entities;
using booking.Entities.Enums;

namespace booking.UnitTests
{
    public class HotelModerationTests
    {
        private static Hotel With(HotelStatus status) =>
            new() { Name = "Crown", Address = "Main street 1", City = "Lviv", Status = status };

        [Theory]
        [InlineData(HotelStatus.PendingReview)]
        [InlineData(HotelStatus.Suspended)]
        public void Approve_NotActive_BecomesActive(HotelStatus status)
        {
            var hotel = With(status);

            Assert.True(hotel.Approve().IsSuccess);
            Assert.Equal(HotelStatus.Active, hotel.Status);
        }

        [Theory]
        [InlineData(HotelStatus.PendingReview)]
        [InlineData(HotelStatus.Active)]
        public void Suspend_NotSuspended_BecomesSuspended(HotelStatus status)
        {
            var hotel = With(status);

            Assert.True(hotel.Suspend().IsSuccess);
            Assert.Equal(HotelStatus.Suspended, hotel.Status);
        }

        [Theory]
        [InlineData(HotelStatus.Active, HotelStatus.PendingReview)]
        [InlineData(HotelStatus.PendingReview, HotelStatus.PendingReview)]
        [InlineData(HotelStatus.Suspended, HotelStatus.Suspended)] // editing does not lift a suspension
        public void ReturnToReview_OnlyAffectsAnActiveHotel(HotelStatus before, HotelStatus after)
        {
            var hotel = With(before);

            hotel.ReturnToReview();

            Assert.Equal(after, hotel.Status);
        }

        [Fact]
        public void ApproveActiveOrSuspendSuspended_IsRefused()
        {
            Assert.False(With(HotelStatus.Active).Approve().IsSuccess);
            Assert.False(With(HotelStatus.Suspended).Suspend().IsSuccess);
        }
    }
}
