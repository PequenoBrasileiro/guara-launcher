using System.Diagnostics;

namespace Guara;

sealed record GameInstallation(string Folder, string Executable)
{
    public const string DefaultExecutable = "game_scarlett_master.exe";
    static readonly string[] RequiredArchives = ["common.rpf", "data.rpf", "levels.rpf", "shaders.rpf"];

    public static (GameInstallation? Installation, string? Error) Validate(string folder, string? executable)
    {
        if (string.IsNullOrWhiteSpace(folder)) return (null, "Informe a pasta onde o jogo está instalado.");
        try
        {
            if (!Path.IsPathFullyQualified(folder.Trim()))
                return (null, "Informe o caminho completo da pasta.");
            string path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder.Trim()));
            if (!Directory.Exists(path)) return (null, "A pasta informada não foi encontrada.");
            if (!string.IsNullOrWhiteSpace(executable) && !Path.IsPathFullyQualified(executable.Trim()))
                return (null, "Informe o caminho completo do executável.");
            string exe = string.IsNullOrWhiteSpace(executable)
                ? Path.Combine(path, DefaultExecutable)
                : Path.GetFullPath(executable.Trim());
            if (!string.Equals(Path.GetDirectoryName(exe), path, StringComparison.OrdinalIgnoreCase) ||
                !Path.GetExtension(exe).Equals(".exe", StringComparison.OrdinalIgnoreCase))
                return (null, "O executável deve estar na pasta selecionada.");
            if (!HasPeHeader(exe))
                return (null, $"Executável ausente ou inválido. Localize {DefaultExecutable} ou escolha um executável compatível.");
            var missing = RequiredArchives.Where(name => !HasContent(Path.Combine(path, name))).ToArray();
            if (missing.Length > 0)
                return (null, "Arquivos necessários ausentes ou vazios: " + string.Join(", ", missing) + ".");
            return (new GameInstallation(path, exe), null);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return (null, "Não foi possível ler os arquivos da instalação. " + error.Message);
        }
    }

    static bool HasContent(string path) => File.Exists(path) && new FileInfo(path).Length > 0;

    static bool HasPeHeader(string path)
    {
        if (!HasContent(path)) return false;
        using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new BinaryReader(stream);
        if (stream.Length < 64 || reader.ReadUInt16() != 0x5A4D) return false;
        stream.Position = 60;
        int offset = reader.ReadInt32();
        if (offset < 64 || offset > stream.Length - 24) return false;
        stream.Position = offset;
        return reader.ReadUInt32() == 0x4550 && reader.ReadUInt16() == 0x8664;
    }

    public static bool IsValid(Settings settings) => !string.IsNullOrWhiteSpace(settings.GameExe) &&
        Validate(settings.GameFolder, settings.GameExe).Installation is not null;

    public void Apply(Settings settings)
    {
        settings.GameFolder = Folder;
        settings.GameExe = Executable;
    }

    public static string DisplayName(Settings settings) =>
        string.Equals(Path.GetFileName(settings.GameExe), DefaultExecutable, StringComparison.OrdinalIgnoreCase)
            ? "Grand Theft Auto VI" : Path.GetFileNameWithoutExtension(settings.GameExe);
}

static class FileActions
{
    public static void Open(string path)
    {
        if (!Directory.Exists(path) && !File.Exists(path))
            throw new FileNotFoundException("Caminho não encontrado.", path);
        Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
    }

    public static void ClearCache(Store store)
    {
        var folder = new DirectoryInfo(store.Cache);
        if ((folder.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("A pasta de cache é um link.");
        foreach (var item in folder.EnumerateFileSystemInfos())
        {
            if (item is DirectoryInfo subfolder)
                subfolder.Delete((subfolder.Attributes & FileAttributes.ReparsePoint) == 0);
            else item.Delete();
        }
    }
}
