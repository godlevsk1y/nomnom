# Desktop

Desktop contains one WPF application with an empty NomNom window.
It runs independently of Docker Compose and requires no backend services, database, environment file, or GitHub Packages credentials.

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

The project inherits shared build settings from `Directory.Build.props` and central package management from `Directory.Packages.props`.
`CentralPackageVersionOverrideEnabled` remains enabled so the pinned SDK can supply its dependency versions through `VersionOverride`.
The root `NuGet.Config` routes Desktop's public dependencies to nuget.org.

## Launch

Run this command from the repository root on macOS or Windows after building.

```sh
dotnet run --project apps/Desktop/src/Desktop/Desktop.csproj --no-build --no-restore
```

The application should open an empty window titled `NomNom`.
Close the window with its native close control.
The application should then exit.
Build success alone does not verify visible-window behavior; check opening and closing separately on each platform.

## Structure

`App.xaml` supplies the application entry point and opens `Views/MainWindow.xaml` through `StartupUri`.

The `src/Desktop/` project follows Model–View–ViewModel (MVVM):

- `Views/` contains XAML windows and views. The main window's code-behind only initializes its XAML.
- `ViewModels/` is for presentation state and commands that views can bind to.
- `Models/` is for data used by the desktop client.
- `Services/` is for HTTP clients that call APIs and handle API responses for the view models.

The reserved folders use `.gitkeep` so they are present after checkout.
`tests/` reserves the agreed directory layout and contains no test projects or tests.
