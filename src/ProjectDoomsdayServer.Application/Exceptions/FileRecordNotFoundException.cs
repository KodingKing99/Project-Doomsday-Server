namespace ProjectDoomsdayServer.Application.Exceptions;

public sealed class FileRecordNotFoundException(string message) : Exception(message);
