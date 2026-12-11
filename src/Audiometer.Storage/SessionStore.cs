using System.Text.Json;
using System.Text.Json.Serialization;

namespace Audiometer.Storage;

/// <summary>Local JSON persistence, one session per file. No cloud sync, no EHR.</summary>
public static class SessionStore
{
    public const string FileExtension = ".audsession.json";

    public static JsonSerializerOptions JsonOptions { get; } = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public static string Serialize(SessionDocument session) => JsonSerializer.Serialize(session, JsonOptions);

    public static SessionDocument Deserialize(string json)
    {
        var session = JsonSerializer.Deserialize<SessionDocument>(json, JsonOptions)
            ?? throw new InvalidDataException("Session file is empty.");
        if (session.SchemaVersion != SessionDocument.CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Unsupported session schema version {session.SchemaVersion}.");
        }

        if (!session.Synthetic)
        {
            throw new InvalidDataException("This prototype only opens sessions tagged as synthetic.");
        }

        return session;
    }

    public static void Save(SessionDocument session, string path)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, Serialize(session));
        File.Move(tmp, path, overwrite: true);
    }

    public static SessionDocument Load(string path) => Deserialize(File.ReadAllText(path));
}
