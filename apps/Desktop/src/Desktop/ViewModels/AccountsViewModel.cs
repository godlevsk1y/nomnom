using System.Net;
using AuthService.Contracts.Accounts;
using Desktop.Services;

namespace Desktop.ViewModels;

internal sealed class AccountsViewModel : ViewModel
{
    private const int PageSize = 20;
    private readonly AccountsApi api;
    private readonly MainViewModel main;
    private int page = 1;
    private long total;
    private int listRequest;
    private int detailRequest;
    private bool syncingSelection;
    private bool loadingList;
    private bool writing;
    private bool showPasswordForm;
    private bool showDeleteConfirmation;
    private bool unconfirmed;
    private bool unconfirmedPassword;
    private bool detailFailed;
    private bool keepForCopy;
    private bool missing;
    private string appliedSearch = "";
    private string search = "";
    private RoleOption roleFilter;
    private string listMessage = "";
    private string formMessage = "";
    private string verifiedValues = "";
    private string passwordMessage = "";
    private AccountEditor? editor;
    private AccountRow? selected;
    private IReadOnlyList<AccountRow> rows = [];

    public AccountsViewModel(AccountsApi api, MainViewModel main)
    {
        this.api = api;
        this.main = main;
        Filters = [new(null, "Все роли"), .. RoleOption.Roles];
        roleFilter = Filters[0];
        SearchCommand = Command.CreateAsync(ApplySearchAsync, () => CanBrowse);
        ReloadCommand = Command.CreateAsync(() => LoadListAsync(page), () => CanBrowse && !loadingList);
        PreviousCommand = Command.CreateAsync(() => ChangePageAsync(page - 1), () => CanBrowse && !loadingList && page > 1);
        NextCommand = Command.CreateAsync(() => ChangePageAsync(page + 1), () => CanBrowse && !loadingList && page < LastPage);
        LoadDetailsCommand = Command.CreateAsync(() => ReadDetailsAsync(Selected!.Id),
            () => CanBrowse && Selected is not null && Editor is null);
        SaveCommand = Command.CreateAsync(SaveAsync, () => CanEdit && !ShowPasswordForm && !ShowDeleteConfirmation);
        OpenPasswordCommand = Command.Create(() =>
        {
            PasswordMessage = "";
            ShowPasswordForm = true;
        }, () => CanEdit && !ShowPasswordForm && !ShowDeleteConfirmation);
        ClosePasswordCommand = Command.Create(() => ShowPasswordForm = false, () => !writing);
        ReplacePasswordCommand = new(input => ReplacePasswordAsync((PasswordInput)input!),
            input => input is PasswordInput && CanSubmitPassword);
        AskDeleteCommand = Command.Create(() => ShowDeleteConfirmation = true,
            () => CanEdit && !ShowPasswordForm && !ShowDeleteConfirmation);
        CancelDeleteCommand = Command.Create(() => ShowDeleteConfirmation = false, () => !writing);
        DeleteCommand = Command.CreateAsync(DeleteAsync, () => CanEdit && ShowDeleteConfirmation);
        VerifyCommand = Command.CreateAsync(VerifyAsync, () => CanBrowse && unconfirmed && !loadingList);
        CloseDraftCommand = Command.Create(() =>
        {
            Set(ref selected, null, nameof(Selected));
            CloseForm();
        }, () => !writing);
    }

    public Command SearchCommand { get; }
    public Command ReloadCommand { get; }
    public Command PreviousCommand { get; }
    public Command NextCommand { get; }
    public Command LoadDetailsCommand { get; }
    public Command SaveCommand { get; }
    public Command OpenPasswordCommand { get; }
    public Command ClosePasswordCommand { get; }
    public Command ReplacePasswordCommand { get; }
    public Command AskDeleteCommand { get; }
    public Command CancelDeleteCommand { get; }
    public Command DeleteCommand { get; }
    public Command VerifyCommand { get; }
    public Command CloseDraftCommand { get; }
    public IReadOnlyList<RoleOption> Roles => RoleOption.Roles;
    public IReadOnlyList<RoleOption> Filters { get; }
    public string Search { get => search; set => Set(ref search, value); }

    public RoleOption RoleFilter
    {
        get => roleFilter;
        set
        {
            if (value is not null && Set(ref roleFilter, value) && CanBrowse)
                SearchCommand.Execute(null);
        }
    }

    public IReadOnlyList<AccountRow> Rows { get => rows; private set => Set(ref rows, value); }
    public string ListMessage { get => listMessage; private set => Set(ref listMessage, value); }
    public string FormMessage { get => formMessage; private set => Set(ref formMessage, value); }
    public string VerifiedValues { get => verifiedValues; private set => Set(ref verifiedValues, value); }
    public string PasswordMessage { get => passwordMessage; private set => Set(ref passwordMessage, value); }
    public string PageLabel => $"Страница {page} из {LastPage}";
    public bool IsWriting => writing;
    public bool CanBrowse => main.CanManageAccounts && !writing;
    public bool CanEdit => CanBrowse && !loadingList && Editor is not null && !missing && !unconfirmed;
    public bool IsEditorReadOnly => !CanEdit;
    public bool ShowEditor => Editor is not null;
    public bool ShowReadRetry => Editor is null && Selected is not null && detailFailed;
    public bool ShowVerification => unconfirmed;
    public bool ShowCopy => keepForCopy;
    public bool CanSubmitPassword => CanEdit && ShowPasswordForm;
    public string DeletePrompt => Editor is { } form
        ? $"Удалить аккаунт «{form.Saved.FirstName} {form.Saved.LastName}» ({form.Saved.Login})?"
        : "";

    public AccountEditor? Editor { get => editor; private set => Set(ref editor, value); }

    public AccountRow? Selected
    {
        get => selected;
        set
        {
            if (syncingSelection || !CanBrowse || !Set(ref selected, value))
                return;

            CloseForm();
            if (value is not null)
                LoadDetailsCommand.Execute(null);
        }
    }

    public bool ShowPasswordForm
    {
        get => showPasswordForm;
        private set
        {
            if (Set(ref showPasswordForm, value))
                RefreshCommands();
        }
    }

    public bool ShowDeleteConfirmation
    {
        get => showDeleteConfirmation;
        private set
        {
            if (Set(ref showDeleteConfirmation, value))
                RefreshCommands();
        }
    }

    private int LastPage => (int)Math.Clamp(Math.Ceiling((double)total / PageSize), 1, int.MaxValue);

    public Task OpenAsync() => ApplySearchAsync();

    public void Close()
    {
        listRequest++;
        loadingList = false;
        total = 0;
        SetRows([]);
        ListMessage = "";
        CloseForm();
    }

    public void LoseAccess()
    {
        listRequest++;
        detailRequest++;
        loadingList = false;
        SetRows([]);
        ShowPasswordForm = false;
        ShowDeleteConfirmation = false;
        PasswordMessage = "";
        ListMessage = "";
        keepForCopy = Editor is not null;
        Notify(nameof(ShowCopy));
        RefreshCommands();
    }

    private Task ApplySearchAsync()
    {
        appliedSearch = Search.Trim();
        return ChangePageAsync(1);
    }

    private Task ChangePageAsync(int requestedPage)
    {
        CloseForm();
        SetRows([]);
        return LoadListAsync(requestedPage);
    }

    private async Task LoadListAsync(int requestedPage)
    {
        var request = ++listRequest;
        loadingList = true;
        page = requestedPage;
        ListMessage = "Загружаем аккаунты…";
        Notify(nameof(PageLabel));
        RefreshCommands();

        try
        {
            var result = await api.ListAsync(main.Token, page, PageSize, appliedSearch, RoleFilter.Value);
            if (result.Failure is { } failure)
            {
                await main.HandleAccessFailureAsync(failure);
                if (request == listRequest && main.IsCurrent)
                    ListMessage = failure.Text;
                return;
            }
            if (request != listRequest || !main.IsCurrent)
                return;

            var response = result.Value!;
            total = response.TotalCount;
            if (page > LastPage)
            {
                await LoadListAsync(LastPage);
                return;
            }

            SetRows(response.Items.Select(account => new AccountRow(account)).ToArray());
            Notify(nameof(PageLabel));
            ListMessage = Rows.Count == 0 ? "Аккаунты не найдены." : "";
        }
        finally
        {
            if (request == listRequest)
            {
                loadingList = false;
                RefreshCommands();
            }
        }
    }

    private async Task ReadDetailsAsync(Guid id)
    {
        var request = ++detailRequest;
        detailFailed = false;
        FormMessage = "Загружаем данные аккаунта…";
        RefreshCommands();
        var result = await api.GetAccountAsync(main.Token, id);
        if (result.Failure is { } failure)
            await main.HandleAccessFailureAsync(failure);
        if (request != detailRequest || !main.IsCurrent)
            return;

        if (result.Value is { } account)
        {
            Editor = new AccountEditor(account);
            FormMessage = "";
        }
        else if (result.Failure is { Status: HttpStatusCode.NotFound } absent)
        {
            await AccountMissingAsync(absent.Text);
        }
        else
        {
            detailFailed = true;
            FormMessage = result.Failure!.Text;
        }
        RefreshCommands();
    }

    private Task SaveAsync()
    {
        var form = Editor!;
        return WriteAsync(() => api.UpdateAsync(main.Token, form.Saved.Id, form.ToRequest()), async account =>
        {
            Editor = new AccountEditor(account);
            UpdateRow(account);
            if (account.Id == main.AccountId)
                main.UpdateIdentity(account);
            if (!main.CanManageAccounts)
                return;
            if (!MatchesFilter(account))
                CloseForm();
            FormMessage = "Данные аккаунта сохранены.";
            await LoadListAsync(page);
        });
    }

    private bool MatchesFilter(AccountDto account) =>
        (RoleFilter.Value is null || account.Role == RoleFilter.Value) &&
        (account.FirstName.Contains(appliedSearch, StringComparison.OrdinalIgnoreCase) ||
         account.LastName.Contains(appliedSearch, StringComparison.OrdinalIgnoreCase));

    private Task ReplacePasswordAsync(PasswordInput input)
    {
        if (string.IsNullOrEmpty(input.Password) || string.IsNullOrEmpty(input.Confirmation))
        {
            PasswordMessage = "Введите новый пароль и его подтверждение.";
            return Task.CompletedTask;
        }
        if (input.Password != input.Confirmation)
        {
            PasswordMessage = "Пароли должны совпадать.";
            return Task.CompletedTask;
        }

        var id = Editor!.Saved.Id;
        return WriteAsync(() => api.ReplacePasswordAsync(main.Token, id, input.Password, input.Confirmation), _ =>
        {
            ShowPasswordForm = false;
            if (id == main.AccountId)
                return main.EndSessionAsync("Ваш пароль изменён. Войдите с новым паролем.");
            FormMessage = "Пароль изменён. Все сеансы аккаунта завершены.";
            return Task.CompletedTask;
        }, changesPassword: true);
    }

    private Task DeleteAsync()
    {
        var id = Editor!.Saved.Id;
        ShowDeleteConfirmation = false;
        return WriteAsync(() => api.DeleteAsync(main.Token, id), async _ =>
        {
            if (id == main.AccountId)
            {
                await main.EndSessionAsync("Ваш аккаунт удалён. Войдите с другим аккаунтом.");
                return;
            }
            CloseForm();
            UpdateRowsAfterDeletion(id);
            FormMessage = "Аккаунт удалён.";
            await LoadListAsync(page);
        });
    }

    private async Task WriteAsync<T>(Func<Task<ApiResult<T>>> request, Func<T, Task> confirmed,
        bool changesPassword = false) where T : class
    {
        FormMessage = "Выполняем запрос…";
        PasswordMessage = "";
        VerifiedValues = "";
        SetWriting(true);
        try
        {
            var result = await request();
            if (!main.IsCurrent)
                return;
            if (result.Value is { } value)
            {
                await confirmed(value);
                return;
            }

            var failure = result.Failure!;
            if (await main.HandleAccessFailureAsync(failure))
            {
                if (main.IsCurrent && main.IsAdministrator)
                    FormMessage = failure.Text;
                return;
            }
            if (failure.Status == HttpStatusCode.NotFound)
            {
                await AccountMissingAsync(failure.Text);
                return;
            }
            if (failure.Unconfirmed)
            {
                unconfirmed = true;
                unconfirmedPassword = changesPassword;
                FormMessage = $"Изменение не подтверждено. Проверьте данные перед повторной отправкой.\n{failure.Text}";
                return;
            }
            if (changesPassword)
            {
                FormMessage = "";
                PasswordMessage = failure.Text;
                return;
            }
            FormMessage = failure.Text;
        }
        finally
        {
            SetWriting(false);
        }
    }

    private async Task VerifyAsync()
    {
        var id = Editor!.Saved.Id;
        SetWriting(true);
        try
        {
            var result = await api.GetAccountAsync(main.Token, id);
            if (!main.IsCurrent || (result.Failure is { } failure && await main.HandleAccessFailureAsync(failure)))
                return;

            if (result.Value is { } account)
            {
                Editor!.Saved = account;
                unconfirmed = false;
                VerifiedValues = $"На сервере: {account.FirstName} {account.LastName} · {account.Login} · {RoleOption.LabelFor(account.Role)}";
                FormMessage = unconfirmedPassword
                    ? "Данные обновлены. Чтение аккаунта не показывает, изменился ли пароль."
                    : "Данные с сервера обновлены. Введённые значения сохранены в форме.";
                UpdateRow(account);
                if (id == main.AccountId)
                    main.UpdateIdentity(account);
                if (main.CanManageAccounts)
                    await LoadListAsync(page);
            }
            else if (result.Failure is { Status: HttpStatusCode.NotFound } absent)
            {
                await AccountMissingAsync(absent.Text);
            }
            else
            {
                FormMessage = $"Изменение не подтверждено.\n{result.Failure!.Text}";
            }
        }
        finally
        {
            SetWriting(false);
        }
    }

    private async Task AccountMissingAsync(string reason)
    {
        var id = Editor?.Saved.Id ?? Selected?.Id;
        missing = true;
        unconfirmed = false;
        ShowPasswordForm = false;
        ShowDeleteConfirmation = false;
        FormMessage = reason;
        if (id is { } accountId)
            UpdateRowsAfterDeletion(accountId);
        RefreshCommands();
        await LoadListAsync(page);
    }

    private void UpdateRowsAfterDeletion(Guid id) =>
        SetRows(Rows.Where(row => row.Id != id).ToArray());

    private void UpdateRow(AccountDto account) =>
        SetRows(Rows.Select(row => row.Id == account.Id ? new AccountRow(account) : row).ToArray());

    private void SetRows(IReadOnlyList<AccountRow> value)
    {
        var id = Selected?.Id;
        syncingSelection = true;
        Rows = value;
        selected = value.FirstOrDefault(row => row.Id == id);
        Notify(nameof(Selected));
        syncingSelection = false;
    }

    private void CloseForm()
    {
        detailRequest++;
        detailFailed = false;
        missing = false;
        unconfirmed = false;
        keepForCopy = false;
        Editor = null;
        ShowPasswordForm = false;
        ShowDeleteConfirmation = false;
        PasswordMessage = "";
        VerifiedValues = "";
        FormMessage = "";
        Notify(nameof(ShowCopy));
        RefreshCommands();
    }

    private void SetWriting(bool value)
    {
        Set(ref writing, value, nameof(IsWriting));
        RefreshCommands();
    }

    public void RefreshCommands()
    {
        Notify(nameof(CanBrowse));
        Notify(nameof(CanEdit));
        Notify(nameof(IsEditorReadOnly));
        Notify(nameof(ShowEditor));
        Notify(nameof(ShowReadRetry));
        Notify(nameof(ShowVerification));
        Notify(nameof(CanSubmitPassword));
        Notify(nameof(DeletePrompt));
        SearchCommand.Refresh();
        ReloadCommand.Refresh();
        PreviousCommand.Refresh();
        NextCommand.Refresh();
        LoadDetailsCommand.Refresh();
        SaveCommand.Refresh();
        OpenPasswordCommand.Refresh();
        ClosePasswordCommand.Refresh();
        ReplacePasswordCommand.Refresh();
        AskDeleteCommand.Refresh();
        CancelDeleteCommand.Refresh();
        DeleteCommand.Refresh();
        VerifyCommand.Refresh();
        CloseDraftCommand.Refresh();
    }
}

public sealed class AccountRow(AccountDto account)
{
    public Guid Id => account.Id;
    public string Name => $"{account.FirstName} {account.LastName}";
    public string Login => account.Login;
    public string Role => RoleOption.LabelFor(account.Role);
}

internal sealed record PasswordInput(string Password, string Confirmation);
