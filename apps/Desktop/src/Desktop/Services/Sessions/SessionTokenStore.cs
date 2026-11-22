using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Desktop.Services.Sessions;

internal sealed class SessionTokenStore
{
    private readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NomNom", "session.bin");

    public string? Read()
    {
        try
        {
            var protectedBytes = File.ReadAllBytes(_path);
            var tokenBytes = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(tokenBytes);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException)
        {
            throw new SessionStorageException("Не удалось прочитать сохранённый сеанс. Войдите снова.", exception);
        }
    }

    public void Save(string token)
    {
        var temporaryPath = $"{_path}.{Guid.NewGuid():N}.tmp";
        try
        {
            var protectedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser);
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            try
            {
                File.WriteAllBytes(temporaryPath, protectedBytes);
                File.Move(temporaryPath, _path, overwrite: true);
            }
            finally
            {
                File.Delete(temporaryPath);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException)
        {
            throw new SessionStorageException("Не удалось сохранить сеанс в Windows. Повторите вход позже.", exception);
        }
    }

    public void Clear()
    {
        try
        {
            File.Delete(_path);
        }
        catch (DirectoryNotFoundException)
        {
            // A missing directory already satisfies the requested state.
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new SessionStorageException("Не удалось удалить сохранённый сеанс. Повторите попытку.", exception);
        }
    }
}
