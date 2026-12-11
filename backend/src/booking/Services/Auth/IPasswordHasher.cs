namespace booking.Services.Auth
{
    public interface IPasswordHasher
    {
        string Hash(string password);

        bool Verify(string password, string hash);

        // Does the same work as Verify against a hash nobody knows, so that a login for an unknown
        // email takes as long as one with a wrong password.
        void SpendVerificationTime(string password);

    }
}
