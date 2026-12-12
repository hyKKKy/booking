namespace booking.Services.Auth
{
    public class PasswordHasher : IPasswordHasher
    {
        public string Hash(string password)
        {
            return BCrypt.Net.BCrypt.HashPassword(password);
        }
        private static readonly string UnknownUserHash =
            BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString());

        public void SpendVerificationTime(string password)
        {
            BCrypt.Net.BCrypt.Verify(password, UnknownUserHash);
        }

        public bool Verify(string password, string hash)
        {
            try
            {
                return BCrypt.Net.BCrypt.Verify(password, hash);
            }
            catch (BCrypt.Net.SaltParseException)
            {
                // A stored value that is not a BCrypt hash matches no password.
                return false;
            }
        }
    }
}
