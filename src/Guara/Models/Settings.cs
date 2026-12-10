namespace Guara;

sealed class Settings
{
    public string GameFolder { get; set; } = "";
    public string GameExe { get; set; } = "";
    public string Console { get; set; } = "series-s";
    public Dictionary<string, string> Env { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public int FpsCap { get; set; } = 30;
    public string? GraphicsProfile { get; set; }
    public bool CompactNavigation { get; set; }
    public bool LogAutoScroll { get; set; } = true;
}

sealed record SessionResult(DateTimeOffset EndedAt, string Task, int ExitCode, string LogFile);

static class Profiles
{
    public const string Custom = "Personalizado";
    public static readonly string[] Names = ["Desempenho", "Equilibrado", "Qualidade", Custom];

    static (string Output, string Scale, string Aniso) Values(string name) => name switch
    {
        "Desempenho" => ("1280x720", "0.5", "2"),
        "Equilibrado" => ("1280x720", "0.67", "4"),
        "Qualidade" => ("1920x1080", "1.0", "8"),
        _ => throw new ArgumentException("Perfil gráfico desconhecido.", nameof(name))
    };

    public static bool AffectsProfile(string key) =>
        key is "VICTORY_OUTPUT" or "VICTORY_RENDER_SCALE" or "VICTORY_ANISO";

    public static string Current(Settings settings) =>
        settings.GraphicsProfile == Custom ? Custom : Names.Take(3).FirstOrDefault(name =>
        {
            var (output, scale, aniso) = Values(name);
            return settings.Env.GetValueOrDefault("VICTORY_OUTPUT") == output &&
                   settings.Env.GetValueOrDefault("VICTORY_RENDER_SCALE") == scale &&
                   settings.Env.GetValueOrDefault("VICTORY_ANISO") == aniso;
        }) ?? Custom;

    public static void Apply(Settings settings, string name)
    {
        if (name != Custom)
        {
            var (output, scale, aniso) = Values(name);
            settings.Env["VICTORY_OUTPUT"] = output;
            settings.Env["VICTORY_RENDER_SCALE"] = scale;
            settings.Env["VICTORY_ANISO"] = aniso;
        }
        settings.GraphicsProfile = name;
    }
}
