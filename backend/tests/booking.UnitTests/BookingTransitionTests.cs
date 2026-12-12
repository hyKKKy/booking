using booking.Common;
using booking.Entities;
using booking.Entities.Enums;

namespace booking.UnitTests
{
    public class BookingTransitionTests
    {
        private static readonly DateOnly Today = new(2030, 6, 10);

        private static Booking With(Status status) => new()
        {
            Status = status,
            CheckIn = Today,
            CheckOut = Today.AddDays(2)
        };

        private static void AssertRefused(Booking subject, Status unchanged, Result result)
        {
            Assert.Equal(ErrorType.Conflict, result.Error!.Type);
            Assert.Equal(unchanged, subject.Status);
        }

        [Fact]
        public void Confirm_Pending_BecomesConfirmed()
        {
            var subject = With(Status.Pending);

            var result = subject.Confirm();

            Assert.True(result.IsSuccess);
            Assert.Equal(Status.Confirmed, subject.Status);
        }

        [Theory]
        [InlineData(Status.Confirmed)]
        [InlineData(Status.Cancelled)]
        [InlineData(Status.CheckedIn)]
        [InlineData(Status.CheckedOut)]
        public void Confirm_NotPending_IsRefused(Status status)
        {
            var subject = With(status);

            AssertRefused(subject, status, subject.Confirm());
        }

        [Theory]
        [InlineData(Status.Pending)]
        [InlineData(Status.Confirmed)]
        public void Cancel_PendingOrConfirmed_BecomesCancelled(Status status)
        {
            var subject = With(status);

            var result = subject.Cancel();

            Assert.True(result.IsSuccess);
            Assert.Equal(Status.Cancelled, subject.Status);
        }

        [Theory]
        [InlineData(Status.Cancelled)]
        [InlineData(Status.CheckedIn)]
        [InlineData(Status.CheckedOut)]
        public void Cancel_OtherStatus_IsRefused(Status status)
        {
            var subject = With(status);

            AssertRefused(subject, status, subject.Cancel());
        }

        [Fact]
        public void ActiveStatuses_CancelledAndCheckedOut_DoNotOccupyRooms()
        {
            Assert.Equal([Status.Pending, Status.Confirmed, Status.CheckedIn], Booking.ActiveStatuses);
        }
    }
}
