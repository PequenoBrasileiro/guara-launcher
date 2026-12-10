using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Guara;

sealed partial class Store
{
    public string Home { get; }
    public string Root { get; }
    public string Runtime => Path.Combine(Root, "runtime", "victory.exe");
    public string Config => Path.Combine(Home, "settings.json");
    public string Skip => Path.Combine(Home, "skip.txt");
    public string Toml => Path.Combine(Home, "victory.toml");
    public string Marker => Path.Combine(Home, "session.active");
    public string Logs => Path.Combine(Home, "logs");
    public string Cache => Path.Combine(Home, "cache");
    public string Backups => Path.Combine(Home, "backups");
    string Defaults => Path.Combine(Root, "profiles", "default.json");
    string LastSession => Path.Combine(Home, "last-session.json");
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "VICTORY_CONFIG", "VICTORY_GAME_DIR", "VICTORY_CACHE_DIR", "VICTORY_DATA_DIR",
        "VICTORY_FIDELITYFX_DIR", "VICTORY_SKIP_FILE", "VICTORY_TEST_TITLES", "VICTORY_WINDOW_TITLE",
        "VICTORY_PATCH", "VICTORY_WRITE_SITES", "VICTORY_SCRIPHOOK", "VICTORY_SCRIPHOOK_DIR",
        "VICTORY_SCRIPHOOK_PATH", "VICTORY_SCRIPHOOK_ENABLE", "VICTORY_SCRIPHOOK_DLL", "VICTORY_SCRIPHOOK_ARGS",
        "VICTORY_HANG_GUARD", "VICTORY_HANG_GUARD_FILE"
    };

    public Store(string? home = null, string? root = null)
    {
        Home = home ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Guara");
        Root = root ?? AppContext.BaseDirectory;
    }

    [GeneratedRegex(@"^VICTORY_[A-Z0-9_]+$")]
    private static partial Regex KeyPattern();
    [GeneratedRegex(@"^\s*@(fpscap|dstorage_file_reads)\s*=", RegexOptions.IgnoreCase)]
    private static partial Regex LivePattern();

    public static bool Allowed(string key) => KeyPattern().IsMatch(key) && !Reserved.Contains(key) &&
        !key.Contains("SCRIPHOOK", StringComparison.OrdinalIgnoreCase) &&
        !key.Contains("TRAINER", StringComparison.OrdinalIgnoreCase) &&
        !key.StartsWith("VICTORY_PATCH_", StringComparison.OrdinalIgnoreCase);

    public void Initialize()
    {
        foreach (string folder in new[] { Home, Cache, Path.Combine(Home, "data"), Logs, Backups })
            Directory.CreateDirectory(folder);
        if (!File.Exists(Skip))
        {
            string seed = Path.Combine(Root, "profiles", "skip-seed.txt");
            if (File.Exists(seed)) File.Copy(seed, Skip);
            else WriteAtomic(Skip, "# Guara local shader settings\n");
        }
        if (!File.Exists(Toml)) WriteAtomic(Toml, "[paths]\ntest_titles = []\n");
    }

    public Settings Load() => File.Exists(Config) ? ReadSettings(Config, false) : ReadDefaults();
    public Settings ReadDefaults() => File.Exists(Defaults) ? ReadSettings(Defaults, false) : new Settings();

    public static Settings ReadSettings(string path, bool strict = true)
    {
        var incoming = ReadJson<Settings>(path);
        incoming.GameFolder ??= "";
        incoming.GameExe ??= "";
        if (incoming.Console is not ("series-s" or "series-x") || incoming.FpsCap is < 0 or > 1000)
            throw new FormatException("O perfil de console ou o limite de FPS é inválido.");
        incoming.Env = Normalize(incoming.Env, strict);
        return incoming;
    }

    public sealed record ProfileFile(Dictionary<string, string> Env, string Console, int FpsCap);

    public static ProfileFile ReadProfile(string path)
    {
        var profile = ReadJson<ProfileFile>(path);
        if (profile.Env is null || profile.Console is not ("series-s" or "series-x") || profile.FpsCap is < 0 or > 1000)
            throw new FormatException("O JSON deve conter as variáveis, o perfil de console e o limite de FPS.");
        return profile with { Env = Normalize(profile.Env, true) };
    }

    static T ReadJson<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json)
        ?? throw new FormatException("O arquivo JSON está vazio.");

    static Dictionary<string, string> Normalize(Dictionary<string, string>? items, bool strict)
    {
        var normalized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (rawKey, rawValue) in items ?? [])
        {
            string key = rawKey.Trim().ToUpperInvariant();
            if (!Allowed(key) && !strict) continue;
            string value = strict ? rawValue?.Trim() ?? "" : rawValue ?? "";
            ValidateOption(key, value, strict);
            if (!normalized.TryAdd(key, value))
                throw new FormatException($"Variável duplicada: {key}.");
        }
        return normalized;
    }

    public static void ValidateOption(string key, string value, bool validateRange = true)
    {
        if (!Allowed(key)) throw new FormatException($"Variável inválida ou gerenciada pelo Guará: {key}.");
        if (value.IndexOfAny(['\r', '\n', '\0']) >= 0)
            throw new FormatException($"O valor de {key} deve ocupar uma única linha.");
        if (validateRange && value.Length > 0 && !Options.ValidValue(key, value))
            throw new FormatException($"Valor inválido para {Options.ByKey[key].Name}: {value}.");
    }

    public void Save(Settings settings)
    {
        if (!GameInstallation.IsValid(settings))
            throw new InvalidOperationException("Selecione uma instalação válida antes de salvar.");
        Normalize(settings.Env, strict: false);
        Backup();
        string original = File.ReadAllText(Skip);
        string[] live = File.ReadAllLines(Skip)
            .Where(line => !LivePattern().IsMatch(line))
            .Concat(["@fpscap=" + settings.FpsCap.ToString(CultureInfo.InvariantCulture),
                     "@dstorage_file_reads=" + (settings.Env.GetValueOrDefault("VICTORY_DSTORAGE_FILE_READS") == "1" ? "1" : "0")])
            .ToArray();
        WriteAtomic(Skip, string.Join(Environment.NewLine, live) + Environment.NewLine);
        try { Export(Config, settings); }
        catch
        {
            WriteAtomic(Skip, original);
            throw;
        }
    }

    public void Backup()
    {
        string stamp = $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}";
        if (File.Exists(Config)) File.Copy(Config, Path.Combine(Backups, stamp + ".json"));
        if (File.Exists(Skip)) File.Copy(Skip, Path.Combine(Backups, stamp + ".skip.txt"));
    }

    public SessionResult? ReadLastSession()
    {
        try { return File.Exists(LastSession) ? ReadJson<SessionResult>(LastSession) : null; }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException or FormatException) { return null; }
    }

    public DateTime? LastRunLog()
    {
        var log = new DirectoryInfo(Logs).EnumerateFiles("*-run.log").MaxBy(file => file.CreationTimeUtc);
        return log?.CreationTime;
    }

    public void SaveLastSession(SessionResult session) => Export(LastSession, session);
    public static void Export<T>(string path, T value) => WriteAtomic(path, JsonSerializer.Serialize(value, Json));

    public static void WriteAtomic(string path, string content)
    {
        string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tmp, content, new UTF8Encoding(false));
            File.Move(tmp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }
}
