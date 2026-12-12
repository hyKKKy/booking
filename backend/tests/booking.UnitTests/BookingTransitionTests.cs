using booking.Common;
using booking.Entities;
using booking.Entities.Enums;

namespace booking.UnitTests
{
    public class BookingTransitionTests
    {
        private static readonly DateTimeOffset Now = new(2030, 6, 10, 12, 0, 0, TimeSpan.Zero);
        private static readonly DateOnly Today = new(2030, 6, 10);

        private static Booking With(Status status) => new()
        {
            Status = status,
            CheckIn = Today,
            CheckOut = Today.AddDays(2),
            HoldExpiresAt = status == Status.Pending ? Now.AddHours(1) : null
        };

        private static void AssertRefused(Booking subject, Status unchanged, Result result)
        {
            Assert.Equal(ErrorType.Conflict, result.Error!.Type);
            Assert.Equal(unchanged, subject.Status);
        }

        [Fact]
        public void Confirm_PendingBeforeDeadline_BecomesConfirmedWithoutDeadline()
        {
            var subject = With(Status.Pending);

            var result = subject.Confirm(Now);

            Assert.True(result.IsSuccess);
            Assert.Equal(Status.Confirmed, subject.Status);
            Assert.Null(subject.HoldExpiresAt);
        }

        [Fact]
        public void Confirm_AtTheDeadline_IsRefused()
        {
            var subject = With(Status.Pending);

            AssertRefused(subject, Status.Pending, subject.Confirm(Now.AddHours(1)));
        }

        [Theory]
        [InlineData(Status.Confirmed)]
        [InlineData(Status.Cancelled)]
        [InlineData(Status.CheckedIn)]
        [InlineData(Status.CheckedOut)]
        [InlineData(Status.Expired)]
        public void Confirm_NotPending_IsRefused(Status status)
        {
            var subject = With(status);

            AssertRefused(subject, status, subject.Confirm(Now));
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
            Assert.Null(subject.HoldExpiresAt);
        }

        [Theory]
        [InlineData(Status.Cancelled)]
        [InlineData(Status.CheckedIn)]
        [InlineData(Status.CheckedOut)]
        [InlineData(Status.Expired)]
        public void Cancel_OtherStatus_IsRefused(Status status)
        {
            var subject = With(status);

            AssertRefused(subject, status, subject.Cancel());
        }

        [Fact]
        public void Expire_AtTheDeadline_BecomesExpired()
        {
            var subject = With(Status.Pending);

            var result = subject.Expire(Now.AddHours(1));

            Assert.True(result.IsSuccess);
            Assert.Equal(Status.Expired, subject.Status);
        }

        [Fact]
        public void Expire_BeforeTheDeadline_IsRefused()
        {
            var subject = With(Status.Pending);

            AssertRefused(subject, Status.Pending, subject.Expire(Now));
        }

        [Fact]
        public void Expire_ConfirmedBooking_IsRefused()
        {
            var subject = With(Status.Confirmed);

            AssertRefused(subject, Status.Confirmed, subject.Expire(Now.AddYears(1)));
        }

        [Fact]
        public void ActiveStatuses_CancelledExpiredAndCheckedOut_DoNotOccupyRooms()
        {
            Assert.Equal([Status.Pending, Status.Confirmed, Status.CheckedIn], Booking.ActiveStatuses);
        }
    }
}
