# Desktop

Desktop is the NomNom WPF client for Windows. It supports registration, sign-in, session restoration, and sign-out.
Account operations use AuthService through nginx.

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

Run this command from the repository root on Windows after building. The client sends account requests to `http://localhost/api/auth/`.

```powershell
dotnet run --project apps/Desktop/src/Desktop/Desktop.csproj --no-build --no-restore
```

On first launch, `NomNom` shows the sign-in window. Registration opens its own window and returns to sign-in with the new login filled in after the server creates the Account.
The main window displays the signed-in User's first name, last name, and current role, along with a sign-out button.

The client protects the token with DPAPI for the current Windows user and stores it in `%LOCALAPPDATA%\NomNom\session.bin`.
At startup it validates the token with AuthService before opening the main window. If the service is unavailable, the sign-in window offers to retry validation.
Signing out deletes the saved token and requests server-side session revocation. If server revocation cannot be confirmed, the sign-in window reports the outcome of local sign-out.

## Structure

`App.xaml.cs` checks for a saved session at startup and switches between the sign-in, registration, and main windows.

The `src/Desktop/` project follows Model–View–ViewModel (MVVM):

- `Views/Authentication/` and `Views/Main/` contain the sign-in and registration windows and the main window, respectively. Each XAML file sits next to its code-behind.
- `ViewModels/Authentication/` and `ViewModels/Main/` contain form state and user actions. `ViewModels/Common/` contains the shared operation state.
- `Models/Accounts/` contains the Account summary and registration request. `Models/Sessions/` contains the signed-in session.
- `Services/Authentication/` contains the AuthService HTTP client. `Services/Sessions/` handles session restoration, sign-out, and Windows token storage.

`tests/` reserves the agreed directory layout and contains no test projects or tests.
