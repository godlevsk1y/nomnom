using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace Desktop.Services;

internal abstract class SessionTokenStore
{
    public static SessionTokenStore ForCurrentPlatform(Uri server) =>
        OperatingSystem.IsMacOS() ? new KeychainTokenStore(server) :
        OperatingSystem.IsWindows() ? new DpapiTokenStore(server) :
        throw new PlatformNotSupportedException();

    public abstract string? Read();
    public abstract void Save(string token);
    public abstract void Clear();
}

[SupportedOSPlatform("windows")]
internal sealed class DpapiTokenStore(Uri server) : SessionTokenStore
{
    private readonly string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NomNom", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(server.AbsoluteUri))) + ".session");

    public override string? Read()
    {
        try
        {
            return Encoding.UTF8.GetString(
                ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser));
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    public override void Save(string token)
    {
        var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    public override void Clear()
    {
        try
        {
            File.Delete(path);
        }
        catch (DirectoryNotFoundException)
        {
        }
    }
}

[SupportedOSPlatform("macos")]
internal sealed class KeychainTokenStore(Uri server) : SessionTokenStore
{
    private const string Security = "/System/Library/Frameworks/Security.framework/Security";
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const int ItemNotFound = -25300;
    private const int DuplicateItem = -25299;
    private static readonly byte[] Service = "NomNom Desktop"u8.ToArray();
    private readonly byte[] account = Encoding.UTF8.GetBytes(server.AbsoluteUri);

    public override string? Read()
    {
        var status = SecKeychainFindGenericPassword(0, Service.Length, Service, account.Length, account,
            out var length, out var data, 0);
        if (status == ItemNotFound)
            return null;
        Check(status);
        try
        {
            return Marshal.PtrToStringUTF8(data, length);
        }
        finally
        {
            SecKeychainItemFreeContent(0, data);
        }
    }

    public override void Save(string token)
    {
        var password = Encoding.UTF8.GetBytes(token);
        try
        {
            var status = SecKeychainAddGenericPassword(0, Service.Length, Service, account.Length, account,
                password.Length, password, 0);
            if (status != DuplicateItem)
            {
                Check(status);
                return;
            }

            var item = FindItem();
            if (item == 0)
                throw new IOException("Keychain item disappeared.");
            try
            {
                Check(SecKeychainItemModifyAttributesAndData(item, 0, password.Length, password));
            }
            finally
            {
                CFRelease(item);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(password);
        }
    }

    public override void Clear()
    {
        var item = FindItem();
        if (item == 0)
            return;
        try
        {
            var status = SecKeychainItemDelete(item);
            if (status != ItemNotFound)
                Check(status);
        }
        finally
        {
            CFRelease(item);
        }
    }

    private nint FindItem()
    {
        var status = FindGenericPasswordItem(0, Service.Length, Service, account.Length, account, 0, 0, out var item);
        if (status == ItemNotFound)
            return 0;
        Check(status);
        return item;
    }

    private static void Check(int status)
    {
        if (status != 0)
            throw new KeychainException(status);
    }

    [DllImport(Security)]
    private static extern int SecKeychainAddGenericPassword(nint keychain, int serviceLength, byte[] service,
        int accountLength, byte[] account, int passwordLength, byte[] password, nint item);

    [DllImport(Security)]
    private static extern int SecKeychainFindGenericPassword(nint keychain, int serviceLength, byte[] service,
        int accountLength, byte[] account, out int passwordLength, out nint password, nint item);

    [DllImport(Security, EntryPoint = nameof(SecKeychainFindGenericPassword))]
    private static extern int FindGenericPasswordItem(nint keychain, int serviceLength, byte[] service,
        int accountLength, byte[] account, nint passwordLength, nint password, out nint item);

    [DllImport(Security)]
    private static extern int SecKeychainItemModifyAttributesAndData(nint item, nint attributes,
        int passwordLength, byte[] password);

    [DllImport(Security)]
    private static extern int SecKeychainItemFreeContent(nint attributes, nint data);

    [DllImport(Security)]
    private static extern int SecKeychainItemDelete(nint item);

    [DllImport(CoreFoundation)]
    private static extern void CFRelease(nint value);
}


internal sealed class KeychainException(int status) : IOException
{
    public int Status { get; } = status;
}
