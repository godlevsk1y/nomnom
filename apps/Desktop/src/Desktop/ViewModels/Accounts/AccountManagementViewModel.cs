using System.Net;
using AuthService.Contracts.Accounts;
using Desktop.Models.Accounts;
using Desktop.Services.Authentication;
using Desktop.ViewModels.Common;

namespace Desktop.ViewModels.Accounts;

internal sealed class AccountManagementViewModel(
    AuthApiClient api, string token, Guid accountId, CancellationToken windowClosed) : OperationViewModel
{
    private string _appliedSearch = string.Empty;
    private string _appliedRole = string.Empty;

    public event Action<string, string, string>? CurrentAccountChanged;
    public event Action<string>? SessionEnded;

    public string Search { get; set; } = string.Empty;
    public string RoleFilter { get; set; } = string.Empty;
    public IReadOnlyList<AccountRole> FilterRoles { get; } = [new(string.Empty, "Все роли"), .. AccountRole.All];

    public AccountPageDto? Page { get; private set; }

    public IReadOnlyList<AccountDto> Accounts
    {
        get;
        private set => Change(ref field, value);
    } = [];

    public AccountDto? SelectedRow
    {
        get;
        private set => Change(ref field, value);
    }

    public AccountDto? SelectedAccount
    {
        get;
        private set => Change(ref field, value);
    }

    public AccountFieldsViewModel? Editor
    {
        get;
        private set => Change(ref field, value);
    }

    public bool CanManage
    {
        get;
        private set => Change(ref field, value);
    } = true;

    public bool CanEditAccount
    {
        get;
        private set => Change(ref field, value);
    }

    public bool HasPreviousPage
    {
        get;
        private set => Change(ref field, value);
    }

    public bool HasNextPage
    {
        get;
        private set => Change(ref field, value);
    }

    public string PageLabel
    {
        get;
        private set => Change(ref field, value);
    } = string.Empty;

    public Task LoadPageAsync(int page) => RunRequestAsync(async () =>
    {
        await ReadPageAsync(page, _appliedSearch, _appliedRole);
        ShowAccount(null);
        return true;
    });

    public Task RefreshAsync() => Search != _appliedSearch || RoleFilter != _appliedRole
        ? ApplyFiltersAsync()
        : LoadPageAsync(Page?.Page ?? 1);

    public Task ApplyFiltersAsync() => RunRequestAsync(async () =>
    {
        var search = Search;
        var role = RoleFilter;
        await ReadPageAsync(1, search, role);
        _appliedSearch = search;
        _appliedRole = role;
        ShowAccount(null);
        return true;
    });

    public Task SelectAsync(AccountDto row) => RunRequestAsync(async () =>
    {
        ShowAccount(null);
        SelectedRow = row;
        try
        {
            var account = await api.GetAccountAsync(token, row.Id, windowClosed);
            windowClosed.ThrowIfCancellationRequested();
            if (SelectedRow?.Id == row.Id)
                ShowAccount(account);
        }
        catch (AuthApiException)
        {
            SelectedRow = null;
            throw;
        }
        return true;
    }, targetId: row.Id);

    public void CloseEditor()
    {
        ShowAccount(null);
        SelectedRow = null;
    }

    public void ClearMessage() => Message = string.Empty;

    public Task<bool> SaveAsync()
    {
        if (!CanEditAccount || SelectedAccount is not { } account || Editor is not { } editor)
            return Task.FromResult(false);

        return RunRequestAsync(async () =>
        {
            var updated = await api.UpdateAccountAsync(token, account.Id, editor.ToUpdate(), windowClosed);
            windowClosed.ThrowIfCancellationRequested();
            if (SelectedAccount?.Id == updated.Id)
                ShowAccount(updated);

            if (updated.Id == accountId)
            {
                if (updated.Role != AccountRole.Administrator)
                    RevokeAccess();

                CurrentAccountChanged?.Invoke(updated.FirstName, updated.LastName, updated.Role);
            }

            if (CanManage)
                await RefreshAfterChangeAsync("Изменения сохранены.");
            else
                Message = "Изменения сохранены. Ваша новая роль не позволяет управлять аккаунтами.";

            return true;
        }, "Не удалось подтвердить сохранение изменений.", account.Id);
    }

    public Task<bool> CreateAsync(CreateAccountRequest account) => RunRequestAsync(async () =>
    {
        await api.CreateAccountAsync(token, account, windowClosed);
        windowClosed.ThrowIfCancellationRequested();
        return true;
    }, "Не удалось подтвердить создание аккаунта. Обновите список перед повторной попыткой.");

    public Task RefreshAfterCreationAsync() => RunRequestAsync(async () =>
    {
        await RefreshAfterChangeAsync("Аккаунт создан.");
        return true;
    });

    public Task<bool> ReplacePasswordAsync(AccountDto account, ReplaceAccountPasswordRequest password) => RunRequestAsync(async () =>
    {
        await api.ReplaceAccountPasswordAsync(token, account.Id, password, windowClosed);
        windowClosed.ThrowIfCancellationRequested();
        if (account.Id == accountId)
            SessionEnded?.Invoke("Пароль изменён. Войдите с новым паролем.");
        else
            Message = "Пароль изменён.";

        return true;
    }, "Не удалось подтвердить смену пароля.", account.Id);

    public Task DeleteAsync(AccountDto account) => RunRequestAsync(async () =>
    {
        await api.DeleteAccountAsync(token, account.Id, windowClosed);
        windowClosed.ThrowIfCancellationRequested();
        if (account.Id == accountId)
        {
            SessionEnded?.Invoke("Ваш аккаунт удалён.");
            return true;
        }

        ShowAccount(null);
        SelectedRow = null;
        Accounts = Accounts.Where(row => row.Id != account.Id).ToArray();
        await RefreshAfterChangeAsync("Аккаунт удалён.");
        return true;
    }, "Не удалось подтвердить удаление аккаунта. Обновите список перед повторной попыткой.", account.Id);

    private async Task RefreshAfterChangeAsync(string successMessage)
    {
        try
        {
            await ReadPageAsync(Page?.Page ?? 1, _appliedSearch, _appliedRole, SelectedAccount?.Id);
            Message = successMessage;
        }
        catch (AuthApiException exception) when (exception.StatusCode is not (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden))
        {
            Message = $"{successMessage} Не удалось обновить список. {exception.Message}";
        }
    }

    private async Task ReadPageAsync(int pageNumber, string search, string role, Guid? selectedId = null)
    {
        var page = await api.ListAccountsAsync(token, pageNumber, search, role, windowClosed);
        if (page.Items.Count == 0 && page.Page > 1)
        {
            var previousPage = (int)Math.Min(page.Page - 1, PageCount(page));
            page = await api.ListAccountsAsync(token, previousPage, search, role, windowClosed);
        }

        windowClosed.ThrowIfCancellationRequested();
        Page = page;
        Accounts = page.Items;
        SelectedRow = SelectedAccount?.Id == selectedId
            ? Accounts.FirstOrDefault(row => row.Id == selectedId)
            : null;
        HasPreviousPage = page.Page > 1;
        HasNextPage = page.Page < PageCount(page);
        PageLabel = page.TotalCount == 0 ? "Список пуст" : $"Страница {page.Page} из {PageCount(page)}";
    }

    private static long PageCount(AccountPageDto page) => Math.Max(1, (page.TotalCount - 1) / page.PageSize + 1);

    private void ShowAccount(AccountDto? account)
    {
        Editor = account is null ? null : new AccountFieldsViewModel(account);
        SelectedAccount = account;
        CanEditAccount = CanManage && account is not null;
    }

    private Task<bool> RunRequestAsync(Func<Task<bool>> request, string? unconfirmedMessage = null, Guid? targetId = null)
    {
        if (!CanManage || windowClosed.IsCancellationRequested)
            return Task.FromResult(false);

        return RunAsync<bool>(async () =>
        {
            try
            {
                try
                {
                    return await request();
                }
                catch (AuthApiException exception) when (targetId.HasValue && exception.StatusCode == HttpStatusCode.NotFound)
                {
                    CanEditAccount = false;
                    SelectedRow = null;
                    Accounts = Accounts.Where(account => account.Id != targetId.Value).ToArray();
                    await RefreshAfterChangeAsync(exception.Message);
                    return false;
                }
            }
            catch (OperationCanceledException) when (windowClosed.IsCancellationRequested)
            {
                return false;
            }
            catch (AuthApiException) when (windowClosed.IsCancellationRequested)
            {
                return false;
            }
            catch (AuthApiException exception) when (exception.StatusCode == HttpStatusCode.Unauthorized)
            {
                SessionEnded?.Invoke(exception.Message);
                return false;
            }
            catch (AuthApiException exception) when (exception.StatusCode == HttpStatusCode.Forbidden)
            {
                RevokeAccess();
                Message = exception.Message;
                await RefreshCurrentRoleAsync();
                return false;
            }
            catch (AuthApiException exception) when (unconfirmedMessage is not null && exception.OutcomeUnconfirmed)
            {
                Message = unconfirmedMessage;
                return false;
            }
        });
    }

    private void RevokeAccess()
    {
        CanManage = false;
        CanEditAccount = false;
        Accounts = [];
        SelectedRow = null;
    }

    private async Task RefreshCurrentRoleAsync()
    {
        try
        {
            var session = await api.GetCurrentSessionAsync(token, windowClosed);
            windowClosed.ThrowIfCancellationRequested();
            CurrentAccountChanged?.Invoke(session.FirstName, session.LastName, session.Role);
        }
        catch (AuthApiException exception) when (!windowClosed.IsCancellationRequested)
        {
            if (exception.StatusCode == HttpStatusCode.Unauthorized)
                SessionEnded?.Invoke(exception.Message);
            else
                Message += $" {exception.Message}";
        }
        catch (AuthApiException) when (windowClosed.IsCancellationRequested)
        {
        }
        catch (OperationCanceledException) when (windowClosed.IsCancellationRequested)
        {
        }
    }
}
