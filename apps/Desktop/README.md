# Desktop

Desktop provides sign-in, catalog navigation, and account administration in WPF.
The catalog tabs show their current availability.
Desktop runs outside Docker Compose and uses AuthService through nginx.

The project pins [LibreWPF.Sdk/0.1.0-preview.69](https://www.nuget.org/packages/LibreWPF.Sdk/0.1.0-preview.69).
It retains `net10.0-windows`, `UseWPF`, and `WinExe`, including on macOS.
The SDK supplies its default ManagedPortable renderer and automatic bootstrap.

## Prerequisites

Install a stable .NET 10 SDK on macOS or Windows.
The repository's `global.json` selects 10.0.100 or a newer stable .NET 10 feature band.

On macOS, install Xcode Command Line Tools for the C compiler used by the SDK's compatibility-library targets.

```sh
xcode-select --install
```

Verify the compiler after installation.

```sh
cc --version
```

## Build

Run these commands from the repository root on either platform.

```sh
dotnet restore apps/Desktop/Desktop.slnx
dotnet build apps/Desktop/Desktop.slnx --no-restore
```

Desktop keeps local copies of the AuthService request and response types in `Contracts/`.
Update these copies when the corresponding HTTP contract changes.
It reads the HTTP Envelope through `System.Text.Json`.
Desktop requires the .NET runtime and uses public NuGet packages.

The project inherits shared build settings from `Directory.Build.props` and central package management from `Directory.Packages.props`.
`CentralPackageVersionOverrideEnabled` remains enabled so the pinned SDK can supply its dependency versions through `VersionOverride`.


## Launch

Start nginx and AuthService with the [local development stack](../../docs/local-development.md#start-and-inspect).
Use an active NomNom account to sign in.

Run this command from the repository root on macOS or Windows after building.

```sh
dotnet run --project apps/Desktop/src/Desktop/Desktop.csproj --no-build --no-restore
```

Desktop connects to `http://localhost` by default.
Set `NOMNOM_SERVER_URL` to override the nginx origin, for example `http://localhost:8080`.
Use HTTPS for a remote origin.
The client adds the `/api/auth/` prefix to requests.

Desktop opens the main window after AuthService confirms the saved session.
The client stores the session token with Windows DPAPI or macOS Keychain.
Use the sign-out button to end the session and clear the stored token.
Closing the window preserves the session for the next launch.

## Structure

`App.xaml` supplies shared styles and resources.
`App.xaml.cs` configures the client and opens the window for the current session state.
`Views/` supplies the WPF windows and bindings.
`ViewModels/` handles navigation, forms, and commands.
`Services/` handles session storage and HTTP requests to AuthService.
