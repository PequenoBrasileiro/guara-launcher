using System.Globalization;
using System.Text.RegularExpressions;

namespace Guara;

sealed record RuntimeOption(string Key, string Name, string Category, string Description,
    string? Default = null, bool Experimental = false, Func<string, bool>? Validator = null);

static class Options
{
    public const string Cpu = "Processador e threads";
    public const string Gpu = "GPU e renderização";
    public const string Memory = "Memória e VRAM";
    public const string Streaming = "Streaming e DirectStorage";
    public const string Shaders = "Compilação de shaders";
    public const string Descriptors = "Descritores e recursos gráficos";
    public const string Sync = "Sincronização";
    public const string Polaris = "Compatibilidade Polaris";
    public const string Other = "Variáveis de ambiente";
    public static readonly string[] Categories = [Cpu, Gpu, Memory, Streaming, Shaders, Descriptors, Sync, Polaris, Other];

    static bool Size(string value) => Regex.IsMatch(value, @"^[1-9][0-9]{1,4}x[1-9][0-9]{1,4}$");
    static bool DecimalBetween(string value, double lower, double upper) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double result) &&
        result >= lower && result <= upper;
    static bool Aniso(string value) => int.TryParse(value, out int n) && n is >= 1 and <= 16;
    static bool Bit(string value) => value is "0" or "1";

    public static readonly RuntimeOption[] Catalog =
    [
        new("VICTORY_CPU_PROFILE", "Distribuição de threads", Cpu, "Ajusta o uso de núcleos e threads auxiliares conforme o perfil da CPU."),
        new("VICTORY_THIN_THREADS", "Threads auxiliares", Cpu, "Ajusta a quantidade de threads auxiliares do runtime."),
        new("VICTORY_MAP_THREADS", "Threads de mapeamento", Cpu, "Ajusta o paralelismo durante o mapeamento de recursos."),
        new("VICTORY_LAND_THREADS", "Threads de processamento", Cpu, "Ajusta os workers responsáveis pelo processamento de recursos."),
        new("VICTORY_RECORD_THREADS", "Threads de gravação", Cpu, "Ajusta o paralelismo de gravação dos comandos gráficos."),
        new("VICTORY_OUTPUT", "Resolução de saída", Gpu, "Define a resolução de saída solicitada ao jogo.", Validator: Size),
        new("VICTORY_WINDOW_MAX", "Limite da janela", Gpu, "Limita as dimensões máximas da janela do runtime.", Validator: Size),
        new("VICTORY_RENDER_SCALE", "Resolução interna", Gpu, "Define a fração da resolução de saída usada na renderização.", Validator: v => DecimalBetween(v, 0.1, 2)),
        new("VICTORY_ANISO", "Filtragem de texturas", Gpu, "Define o piso de filtragem anisotrópica dos materiais.", Default: "1", Validator: Aniso),
        new("VICTORY_UPSCALER", "Tecnologia de upscaling", Gpu, "Seleciona o método do jogo (6) ou AMD FidelityFX (7).", Experimental: true, Validator: v => v is "6" or "7"),
        new("VICTORY_SHARPEN", "Nitidez", Gpu, "Aplica nitidez CAS na composição. Uma linha @sharpen no skip.txt tem precedência.", "0", Validator: v => DecimalBetween(v, 0, 3)),
        new("VICTORY_AMBIENT", "Estimativa ambiental", Gpu, "Controla a estimativa de iluminação ambiental."),
        new("VICTORY_AMBIENT_FLOOR", "Piso de iluminação", Gpu, "Define um valor mínimo de iluminação ambiental."),
        new("VICTORY_AMBIENT_SAFE", "Estimativa ambiental conservadora", Gpu, "Controla o caminho conservador da estimativa ambiental."),
        new("VICTORY_FLOOR_GLOSS_FIX", "Correção de brilho no piso", Gpu, "Controla a correção de reflexos em superfícies de piso."),
        new("VICTORY_RELAY", "Modo de transferência", Gpu, "Controla o caminho de transferência de recursos para a GPU."),
        new("VICTORY_RESIDENCY", "Residência de recursos", Memory, "Controla a gestão de residência na memória gráfica."),
        new("VICTORY_RESIDENCY_LIMITED", "Residência limitada", Memory, "Controla o modo limitado da residência de recursos."),
        new("VICTORY_L0_MAX_MB", "Limite de overflow L0", Memory, "Define o limite de overflow L0 em MB."),
        new("VICTORY_TEXTURE_POOL", "Pool de texturas", Memory, "Controla o agrupamento de alocações para texturas."),
        new("VICTORY_DSTORAGE_FILE_READS", "Leitura serial de arquivos", Streaming, "Limita a um leitor de arquivos. Pode ajudar HDs e reduzir a vazão de leitura.", Validator: Bit),
        new("VICTORY_DSTORAGE_IO", "Método de leitura", Streaming, "Seleciona o mecanismo de acesso ao armazenamento."),
        new("VICTORY_DSTORAGE_WORKERS", "Workers de streaming", Streaming, "Define o número de workers de leitura do DirectStorage."),
        new("VICTORY_DSTORAGE_HALF", "Envio antecipado", Streaming, "Controla o envio antecipado de leituras. O perfil fornecido usa 0.", Experimental: true),
        new("VICTORY_DSTORAGE_TRACE", "Rastreamento de leituras", Streaming, "Controla registros adicionais do DirectStorage."),
        new("VICTORY_BOOT_WARM", "Preparação inicial de shaders", Shaders, "Prepara pipelines durante a inicialização.", Validator: Bit),
        new("VICTORY_PIPELINE_WORKERS", "Workers de pipelines", Shaders, "Define o número de workers de compilação de pipelines."),
        new("VICTORY_PIPELINE_SCREEN_WORKERS", "Workers na tela inicial", Shaders, "Ajusta os workers de pipelines durante a preparação inicial."),
        new("VICTORY_LIBRARY_MAP", "Mapeamento da biblioteca", Shaders, "Controla o mapeamento da biblioteca de pipelines."),
        new("VICTORY_LIBRARY_HANDLE", "Acesso à biblioteca", Shaders, "Controla o acesso à biblioteca por identificador."),
        new("VICTORY_LIBRARY_TRIM", "Redução da biblioteca", Shaders, "Controla a redução da biblioteca usada pelo runtime."),
        new("VICTORY_TWIN_SHIFT", "Compensação de descritores", Descriptors, "Controla o ajuste de descritores desalinhados."),
        new("VICTORY_VIEW_BYTES", "Visões em bytes", Descriptors, "Controla o uso de visões de recursos baseadas em bytes."),
        new("VICTORY_DEFERRED_NULLS", "Descarte adiado de descritores", Descriptors, "Adia o processamento de descritores nulos.", Experimental: true),
        new("VICTORY_ASYNC_SUBMIT", "Submissão assíncrona", Sync, "Altera a submissão de comandos gráficos.", Experimental: true),
        new("VICTORY_SYNC_IN_PLACE", "Sincronização na mesma página", Sync, "Controla onde o runtime sincroniza as páginas de descritores.", "1", true, Bit),
        new("VICTORY_PANEL", "Painel de desempenho", Other, "Mostra a sobreposição de telemetria do runtime.", Validator: Bit),
        new("VICTORY_AUDIO", "Áudio do jogo", Other, "Controla a reprodução de áudio.", Validator: v => v is "on" or "off"),
        new("VICTORY_SKIP_MOVIES", "Ignorar cenas", Other, "Controla a reprodução de cenas. Use 0 para preservá-las.")
    ];

    public static readonly Dictionary<string, RuntimeOption> ByKey = Catalog.ToDictionary(option => option.Key, StringComparer.OrdinalIgnoreCase);
    public static bool ValidValue(string key, string value) =>
        !ByKey.TryGetValue(key, out var option) || option.Validator?.Invoke(value) != false;
}
