using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace booking.Data
{
    public static class DbExceptionExtensions
    {
        // SQLSTATE 23505: a unique index or constraint was violated.
        public static bool IsUniqueViolation(this DbUpdateException exception) =>
            exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
    }
}
