# Desktop

Desktop is the NomNom WPF client for Windows. It supports registration, sign-in, session restoration, sign-out, Account administration, and product browsing.
It connects to AuthService and CatalogService through nginx.

The project uses Microsoft's .NET SDK with `net10.0-windows`, `UseWPF` enabled, and `WinExe` output.

## Prerequisites

Install a stable .NET 10 SDK on Windows.
The repository's `global.json` selects 10.0.100 or a newer stable .NET 10 feature band.

## Build

Run these commands from the repository root on Windows.

```powershell
dotnet restore apps/Desktop/Desktop.slnx
dotnet build apps/Desktop/Desktop.slnx --no-restore
```

## Launch

Run this command from the repository root on Windows after building. The client sends account requests to `http://localhost/api/auth/` and catalog requests to `http://localhost/api/catalog/`.

```powershell
dotnet run --project apps/Desktop/src/Desktop/Desktop.csproj --no-build --no-restore
```

On first launch, `NomNom` shows the sign-in window. Registration opens its own window and returns to sign-in with the new login filled in after the server creates the Account.
The main window displays the signed-in User's first name, last name, and current role, along with a sign-out button.
Administrators can open «Пользователи» to browse active Accounts, search by first or last name, and filter by role.
Selecting an Account opens its details in the same tab. The tab supports creation, editing, password replacement, and deletion.
Managers and Administrators can open «Продукты» to search by product name and view the selected product's protein, fat, and carbohydrates per 100 g.
They can create products in a dialog and edit or delete the selected product in the same tab.

The client protects the token with DPAPI for the current Windows user and stores it in `%LOCALAPPDATA%\NomNom\session.bin`.
At startup it validates the token with AuthService before opening the main window. If the service is unavailable, the sign-in window offers to retry validation.
Signing out deletes the saved token and requests server-side session revocation. If server revocation cannot be confirmed, the sign-in window reports the outcome of local sign-out.

## Structure

`App.xaml.cs` checks for a saved session at startup and switches between the sign-in, registration, and main windows.

The `src/Desktop/` project follows Model–View–ViewModel (MVVM):

- `Views/Authentication/` and `Views/Main/` contain the sign-in and registration windows and the main window, respectively. Each XAML file sits next to its code-behind.
- `Views/Accounts/` contains the Users tab and its Account forms. `ViewModels/Accounts/` manages their state and actions.
- `Views/Products/` and `ViewModels/Products/` contain the Products tab.
- `ViewModels/Authentication/` and `ViewModels/Main/` contain form state and user actions. `ViewModels/Common/` contains the shared operation state.
- `Contracts/AuthService/Accounts/` and `Contracts/AuthService/Sessions/` contain exact local copies of the DTO source files from `AuthService.Contracts`. These files compile into Desktop and do not require a project reference to AuthService.
- `Models/Accounts/AccountRole.cs` provides the role codes and labels used by the client.
- `Services/Authentication/` contains the AuthService HTTP client. `Services/Sessions/` handles session restoration, sign-out, and Windows token storage.
- `Services/Catalog/` sends catalog requests with the current session. `Services/Http/` handles the shared API response format.

`tests/` reserves the agreed directory layout and contains no test projects or tests.
