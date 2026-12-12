using booking.Entities;
using Microsoft.AspNetCore.Identity;

namespace booking.Services.Auth
{
    // Lets Identity keep using BCrypt, so password hashes created before Identity stay valid.
    public class BcryptPasswordHasher(IPasswordHasher hasher) : IPasswordHasher<User>
    {
        public string HashPassword(User user, string password) => hasher.Hash(password);

        public PasswordVerificationResult VerifyHashedPassword(User user, string hashedPassword, string providedPassword) =>
            hasher.Verify(providedPassword, hashedPassword)
                ? PasswordVerificationResult.Success
                : PasswordVerificationResult.Failed;
    }
}
