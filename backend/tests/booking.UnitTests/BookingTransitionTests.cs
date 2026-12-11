using booking.Common;
using booking.Entities;
using booking.Entities.Enums;

namespace booking.UnitTests
{
    public class BookingTransitionTests
    {
        [Fact]
        public void Confirm_Pending_BecomesConfirmed()
        {
            var subject = new Booking { Status = Status.Pending };

            var result = subject.Confirm();

            Assert.True(result.IsSuccess);
            Assert.Equal(Status.Confirmed, subject.Status);
        }

        [Theory]
        [InlineData(Status.Confirmed)]
        [InlineData(Status.Cancelled)]
        [InlineData(Status.CheckedIn)]
        [InlineData(Status.CheckedOut)]
        public void Confirm_NotPending_ConflictsAndKeepsStatus(Status status)
        {
            var subject = new Booking { Status = status };

            var result = subject.Confirm();

            Assert.Equal(ErrorType.Conflict, result.Error!.Type);
            Assert.Equal(status, subject.Status);
        }

        [Theory]
        [InlineData(Status.Pending)]
        [InlineData(Status.Confirmed)]
        public void Cancel_PendingOrConfirmed_BecomesCancelled(Status status)
        {
            var subject = new Booking { Status = status };

            var result = subject.Cancel();

            Assert.True(result.IsSuccess);
            Assert.Equal(Status.Cancelled, subject.Status);
        }

        [Theory]
        [InlineData(Status.Cancelled)]
        [InlineData(Status.CheckedIn)]
        [InlineData(Status.CheckedOut)]
        public void Cancel_OtherStatus_ConflictsAndKeepsStatus(Status status)
        {
            var subject = new Booking { Status = status };

            var result = subject.Cancel();

            Assert.Equal(ErrorType.Conflict, result.Error!.Type);
            Assert.Equal(status, subject.Status);
        }

        [Fact]
        public void ActiveStatuses_CancelledAndCheckedOut_DoNotOccupyRooms()
        {
            Assert.Equal([Status.Pending, Status.Confirmed, Status.CheckedIn], Booking.ActiveStatuses);
        }
    }
}
