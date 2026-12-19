using CUE4Parse.UE4.Readers;

namespace CUE4Parse.UE4.Exceptions
{
    [Serializable]
    public class ParserException : Exception
    {
        public ParserException(string? message = null, Exception? innerException = null) : base(message, innerException)
        { }

        public ParserException(FArchive reader, string? message = null, Exception? innerException = null)
            : base($"{message}\n{reader.GetType().Name} Info: {reader.Name} | Pos:{reader.Position} Length:{reader.Length} ({(reader.Length == 0 ? 0 : Math.Round((decimal)reader.Position / reader.Length * 100, 1))}% done)", innerException)
        { }
    }

    public class MappingException(string message) : ParserException(message);
    public class VersionException(FArchive reader, string message) : ParserException(reader, message);
    public class IoGlobalException(FArchive reader, string message) : ParserException(reader, message);
}
