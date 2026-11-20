using AuthService.Core.Features.Accounts;
using AuthService.Infrastructure.Postgres.Configurations;
using Godleback.Shared.Kernel.Errors;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AuthService.Infrastructure.Postgres.Transactions;

internal static class PostgresExceptionMapper
{
    internal static Error? Map(Exception exception) => exception switch
    {
        DbUpdateException
        {
            InnerException: PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: AccountConfiguration.LoginUniqueIndexName,
            },
        } => AccountErrors.LoginUnavailable(),
        NpgsqlException { IsTransient: true } => AccountErrors.PersistenceUnavailable(),
        TimeoutException => AccountErrors.PersistenceUnavailable(),
        DbUpdateException { InnerException: { } innerException } => Map(innerException),
        // The Npgsql execution strategy wraps transient PostgreSQL errors when retries are disabled.
        InvalidOperationException { InnerException: { } innerException } => Map(innerException),
        _ => null,
    };
}
