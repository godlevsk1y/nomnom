using AuthService.Core.Features.Accounts;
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
                ConstraintName: "uq_accounts_normalized_login",
            },
        } => AccountErrors.LoginUnavailable(),
        _ => null,
    };
}
