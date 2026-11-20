using AuthService.Core.Validation;
using AuthService.Domain.Models;
using FluentValidation;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Core.Features.Accounts.Queries.ListAccounts;

public sealed class ListAccountsValidator : AbstractValidator<ListAccountsQuery>
{
    public ListAccountsValidator()
    {
        RuleFor(query => query.Page).GreaterThan(0)
            .WithError(Error.Validation(new ErrorMessage("account.page.invalid",
                "Номер страницы должен быть не меньше 1.", nameof(ListAccountsQuery.Page))));
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100)
            .WithError(Error.Validation(new ErrorMessage("account.page_size.invalid",
                "Размер страницы должен быть от 1 до 100.", nameof(ListAccountsQuery.PageSize))));
        RuleFor(query => query.Role)
            .Must(role => role is null or nameof(AccountRole.Chef) or nameof(AccountRole.Manager) or nameof(AccountRole.Administrator))
            .WithError(Error.Validation(new ErrorMessage("account.role.invalid",
                "Укажите роль Chef, Manager или Administrator.", nameof(ListAccountsQuery.Role))));
    }
}
