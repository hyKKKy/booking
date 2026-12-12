using booking.Services.Auth;

namespace booking.UnitTests
{
    public class CommonPasswordsTests
    {
        [Theory]
        [InlineData("password")]
        [InlineData("12345678")]
        [InlineData("qwertyuiop")]
        [InlineData("password123")]
        [InlineData("PassWord123")] // case does not make it harder to guess
        public void Contains_WellKnownPassword_IsTrue(string password)
        {
            Assert.True(CommonPasswords.Contains(password));
        }

        [Theory]
        [InlineData("correct-horse")]
        [InlineData("password123 ")] // spaces are part of a password
        [InlineData("vintage-lamp-orbit-47")]
        [InlineData("")]
        public void Contains_OtherPassword_IsFalse(string password)
        {
            Assert.False(CommonPasswords.Contains(password));
        }
    }
}
