namespace Desktop.Services.Sessions;

internal sealed class SessionStorageException(string message, Exception cause) : Exception(message, cause);
