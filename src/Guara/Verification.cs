#if DEBUG
using System.Diagnostics;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Guara;

static class Verification
{
    public static void Run(string evidence, string sandbox)
    {
        Directory.CreateDirectory(evidence);
        Directory.CreateDirectory(sandbox);
        try { Verify(evidence, sandbox); }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(evidence, "erro.txt"), error.ToString());
            Environment.ExitCode = 1;
        }
    }

    static void Verify(string evidence, string sandbox)
    {
        var validated = new List<string>();
        void Require(bool proof, string message)
        {
            if (!proof) throw new InvalidOperationException(message);
            validated.Add(message);
        }

        string gameFolder = @"D:\gta6\GTA6";
        string distribution = @"D:\gta6\Guara\dist\Guara";
        var store = new Store(Path.Combine(sandbox, "dados"), distribution);
        store.Initialize();
        var settings = store.Load();
        var check = GameInstallation.Validate(gameFolder, null);
        Require(check.Installation is not null, "Instalação existente validada pelo cabeçalho PE x64 e pelos arquivos essenciais.");
        Require(GameInstallation.Validate(sandbox, null).Installation is null, "Pasta sem executável rejeitada.");
        string emptyGame = Path.Combine(sandbox, "instalacao-incompleta");
        Directory.CreateDirectory(emptyGame);
        string emptyExe = Path.Combine(emptyGame, GameInstallation.DefaultExecutable);
        File.Copy(Environment.ProcessPath!, emptyExe, true);
        Require(GameInstallation.Validate(emptyGame, null).Error!.Contains("common.rpf"), "Executável PE sem os arquivos essenciais rejeitado.");

        check.Installation!.Apply(settings);
        foreach (string name in Profiles.Names.Take(3))
        {
            Profiles.Apply(settings, name);
            Require(Profiles.Current(settings) == name, $"Perfil {name} mantém os valores reconhecidos.");
        }
        Profiles.Apply(settings, "Desempenho");
        settings.FpsCap = 40;
        settings.LogAutoScroll = false;
        settings.Env["VICTORY_GUARA_VERIFICATION"] = "preservado";
        store.Save(settings);
        var loaded = store.Load();
        Require(loaded.GameExe == check.Installation.Executable && loaded.FpsCap == 40 &&
            !loaded.LogAutoScroll && loaded.Env["VICTORY_GUARA_VERIFICATION"] == "preservado" &&
            Profiles.Current(loaded) == "Desempenho", "Configuração, perfil e variáveis existentes persistem após recarga.");
        settings.FpsCap = 30;
        store.Save(settings);
        Require(File.ReadAllLines(store.Skip).Count(line => line.StartsWith("@fpscap=")) == 1 &&
            File.ReadAllText(store.Skip).Contains("@fpscap=30") && Directory.EnumerateFiles(store.Backups, "*.json").Any(),
            "Backup criado e opção de FPS atualizada sem duplicação no skip.txt.");
        string exported = Path.Combine(sandbox, "perfil.json");
        Store.Export(exported, new Store.ProfileFile(settings.Env, settings.Console, settings.FpsCap));
        var restored = Store.ReadProfile(exported);
        Require(restored.FpsCap == 30 && restored.Env["VICTORY_GUARA_VERIFICATION"] == "preservado",
            "Perfil exportado pode ser importado com os mesmos valores.");
        exported = Path.Combine(sandbox, "configuracoes.json");
        Store.Export(exported, settings);
        Require(Store.ReadSettings(exported).GameExe == settings.GameExe, "Exportação e importação de configurações preservam a instalação.");
        try
        {
            Store.ValidateOption("VICTORY_HANG_GUARD", "0");
            throw new InvalidOperationException("Chave reservada deveria ser bloqueada.");
        }
        catch (FormatException) { validated.Add("Chave reservada de proteção rejeitada."); }
        try
        {
            Store.ValidateOption("VICTORY_SHARPEN", "9");
            throw new InvalidOperationException("Nitidez fora da faixa deveria ser bloqueada.");
        }
        catch (FormatException) { validated.Add("Valor fora da faixa rejeitado."); }

        Environment.SetEnvironmentVariable("VICTORY_PATCH", "test");
        foreach (var (name, arguments) in new (string, string[])[]
        {
            ("run", ["run", "--execute", "--console", settings.Console, settings.GameExe]),
            ("config", ["config"]),
            ("shaders", ["shaders", settings.GameFolder]),
            ("warm", ["warm", "--jobs", "2"])
        })
        {
            var info = RuntimeSession.BuildStartInfo(store, settings, name);
            Require(info.ArgumentList.SequenceEqual(arguments) && info.Environment["VICTORY_HANG_GUARD"] == "1" &&
                info.Environment["VICTORY_SKIP_FILE"] == store.Skip && !info.Environment.ContainsKey("VICTORY_PATCH"),
                $"Contrato de inicialização: {name}. O comando não foi iniciado.");
        }

        File.WriteAllText(Path.Combine(store.Cache, "validacao.tmp"), "cache de teste");
        string userData = Path.Combine(store.Home, "data", "preservar.txt");
        File.WriteAllText(userData, "dados de teste");
        FileActions.ClearCache(store);
        Require(!Directory.EnumerateFileSystemEntries(store.Cache).Any() && File.Exists(userData) && File.Exists(store.Config),
            "A limpeza isolada removeu apenas arquivos da pasta de cache de teste.");

        using var runtime = new RuntimeSession(store);
        string realLogs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Guara", "logs");
        string? realLog = new DirectoryInfo(realLogs).EnumerateFiles("*-run.log").Where(entry => entry.Length > 0)
            .OrderByDescending(entry => entry.LastWriteTimeUtc).Select(entry => entry.FullName).FirstOrDefault();
        if (realLog is not null)
        {
            using var input = new StreamReader(new FileStream(realLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
            while (input.ReadLine() is { } line)
            {
                runtime.Telemetry.Accept(line);
                if (runtime.Telemetry.History("fps").Count >= 8) break;
            }
            Require(runtime.Telemetry.Fps is > 0 && runtime.Telemetry.Frame is > 0 && runtime.Telemetry.Vram is > 0 &&
                runtime.Telemetry.Disk is not null && runtime.Telemetry.Pipelines is not null,
                "FPS, frametime, VRAM, DirectStorage e pipelines extraídos de um log original do Victory.");
            Require(runtime.Telemetry.Filter("", LogLevel.Warn).Any(), "A severidade WARN foi extraída do log original.");
        }
        else throw new FileNotFoundException("Arquivo original do Victory não localizado.");
        for (int i = 0; i < 130; i++) runtime.Telemetry.SampleMemory(null);
        Require(runtime.Telemetry.History("ram").Count == 120 && runtime.Telemetry.Filter("", null).Count() <= 1000,
            "Histórico limitado a 120 amostras e 1.000 linhas.");

        var window = new MainWindow(settings, store, runtime);
        Offscreen(window);
        window.Show();
        var pages = new[] { "home", "graphics", "advanced", "diagnostics", "settings" };
        var labels = new[] { "inicio", "graficos", "avancado", "diagnostico", "configuracoes" };
        Resize(window, 1280, 780);
        for (int i = 0; i < pages.Length; i++)
        {
            window.Navigate(pages[i], animate: false);
            Stabilize(window);
            Capture(window.ScreenContent, Path.Combine(evidence, $"0{i + 1}-{labels[i]}.png"), 96);
        }
        window.Navigate("advanced", false);
        Stabilize(window);
        Find<TextBox>(window.ScreenContent, "Pesquisar variáveis").Text = "VICTORY_SHARPEN";
        Stabilize(window);
        Require(Descendants<TextBlock>(window.ScreenContent).Any(item => item.Text == "VICTORY_SHARPEN") &&
            !Descendants<TextBlock>(window.ScreenContent).Any(item => item.Text == "VICTORY_CPU_PROFILE"),
            "Pesquisa avançada exibiu somente a opção correspondente.");
        Capture(window.ScreenContent, Path.Combine(evidence, "07-avancado-filtrado.png"), 96);
        var saveButton = Find<Button>(window.ScreenContent, "Salvar");
        window.Navigate("home", false);
        Stabilize(window);
        Invoke(Find<Button>(window.ScreenContent, "Qualidade"));
        Stabilize(window);
        Require(saveButton.IsEnabled && Profiles.Current(settings) == "Qualidade", "Clique no perfil atualiza o estado e habilita Salvar.");
        Invoke(saveButton);
        Require(Profiles.Current(store.Load()) == "Qualidade", "Botão Salvar gravou o novo perfil e a recarga confirmou o estado.");

        window.Navigate("diagnostics", false);
        Stabilize(window);
        var logs = Find<Button>(window.ScreenContent, "Logs do runtime");
        Invoke(logs);
        logs.BringIntoView();
        Stabilize(window);
        var bodyScroll = Descendants<ScrollViewer>(window.ScreenContent).First();
        bodyScroll.ScrollToEnd();
        Stabilize(window);
        Capture(window.ScreenContent, Path.Combine(evidence, "06-logs-expandidos.png"), 96);

        foreach (var (width, height, percent) in new[] { (1366, 768, 100), (1366, 768, 125), (1600, 900, 125), (1920, 1080, 150) })
        {
            Resize(window, Math.Floor((width - 34) * 100.0 / percent), Math.Floor((height - 56) * 100.0 / percent));
            foreach (string name in pages)
            {
                window.Navigate(name, false);
                Stabilize(window);
                Require(Descendants<ScrollViewer>(window.ScreenContent).First().ViewportWidth > 450 &&
                    !Descendants<ScrollViewer>(window.ScreenContent).First().ComputedHorizontalScrollBarVisibility.Equals(Visibility.Visible),
                    $"Layout {name} em {width}x{height} a {percent}% com área de conteúdo e rolagem vertical.");
                if (width == 1366 && percent == 125)
                    Capture(window.ScreenContent, Path.Combine(sandbox, $"{name}-1366-125.png"), 120);
            }
        }

        window.Close();

        var wizard = new SetupWizard(new Settings(), store);
        Offscreen(wizard);
        Resize(wizard, 720, 600);
        wizard.Show();
        for (int step = 0; step < 4; step++)
        {
            wizard.VerifyStep(step, gameFolder);
            Stabilize(wizard);
            Capture(wizard.ScreenContent, Path.Combine(evidence, $"1{step + 1}-assistente.png"), 96);
        }
        wizard.VerifyStep(1, sandbox);
        Stabilize(wizard);
        Require(!Find<Button>(wizard.ScreenContent, "Continuar").IsEnabled, "Assistente bloqueia o avanço com uma pasta inválida.");
        wizard.Close();

        // Exercise the actual wizard save path in a separate empty data directory.
        var first = new Store(Path.Combine(sandbox, "primeira-execucao"), distribution);
        first.Initialize();
        var setup = new SetupWizard(first.Load(), first);
        Offscreen(setup);
        setup.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            setup.VerifyStep(1, gameFolder);
            Stabilize(setup);
            Invoke(Find<Button>(setup.ScreenContent, "Continuar"));
            Invoke(Find<Button>(setup.ScreenContent, "Continuar"));
            Invoke(Find<Button>(setup.ScreenContent, "Continuar"));
        }));
        Require(setup.ShowDialog() == true && GameInstallation.IsValid(first.Load()),
            "O assistente concluiu e a configuração persistida é reconhecida na próxima inicialização.");
        var dxgi = Hardware.Detect(gameFolder);
        Require(dxgi.Gpus.Count > 0 && dxgi.Gpus.Any(gpu => gpu.DedicatedGiB > 0) && dxgi.Storage is "HDD" or "SSD / sem busca mecânica",
            "GPU, VRAM e tipo de disco lidos pelas APIs nativas do Windows.");

        var processes = Process.GetProcessesByName("dwm");
        try
        {
            using var current = Process.GetCurrentProcess();
            var compositor = processes.FirstOrDefault(entry => entry.SessionId == current.SessionId);
            if (compositor is not null)
            {
                using var meter = new GpuMeter(compositor.Id);
                bool sampled = SpinWait.SpinUntil(() => meter.Utilization.HasValue, TimeSpan.FromSeconds(7));
                Require(sampled && meter.Utilization is >= 0 and <= 100,
                    "Contador de uso de GPU retornou uma medição do compositor do Windows, sem abrir o jogo.");
            }
        }
        finally { foreach (var process in processes) process.Dispose(); }

        string stage = Path.Combine(sandbox, "runtime-config");
        Directory.CreateDirectory(Path.Combine(stage, "runtime"));
        File.Copy(store.Runtime, Path.Combine(stage, "runtime", "victory.exe"), true);
        var configStore = new Store(Path.Combine(sandbox, "config-runtime-dados"), stage);
        configStore.Initialize();
        using var configRuntime = new RuntimeSession(configStore);
        configRuntime.Start(settings, "config");
        SessionResult? result = null;
        bool finished = SpinWait.SpinUntil(() => { result = configRuntime.Poll(); return result is not null; }, TimeSpan.FromSeconds(10));
        Require(finished && result?.ExitCode == 0 && !File.Exists(configStore.Marker) && File.Exists(result.LogFile),
            "Victory config executado em pasta isolada com saída 0 e log gravado.");
        File.WriteAllLines(Path.Combine(evidence, "checks.txt"), validated);
    }

    static void Invoke(Button button)
    {
        var peer = (IInvokeProvider)new ButtonAutomationPeer(button).GetPattern(PatternInterface.Invoke)!;
        peer.Invoke();
        button.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    }

    static T Find<T>(DependencyObject root, string name) where T : FrameworkElement =>
        Descendants<T>(root).First(item => System.Windows.Automation.AutomationProperties.GetName(item) == name);

    static IEnumerable<T> Descendants<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T typed) yield return typed;
            foreach (var match in Descendants<T>(child)) yield return match;
        }
    }

    static void Offscreen(Window window)
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -5000;
        window.Top = -5000;
        window.ShowActivated = false;
        window.ShowInTaskbar = false;
    }

    static void Resize(Window window, double width, double height)
    {
        window.Width = width;
        window.Height = height;
        Stabilize(window);
    }

    static void Stabilize(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        window.UpdateLayout();
    }

    static void Capture(FrameworkElement view, string path, double dpi)
    {
        double factor = dpi / 96;
        var raster = new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth * factor),
            (int)Math.Ceiling(view.ActualHeight * factor), dpi, dpi, PixelFormats.Pbgra32);
        raster.Render(view);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(raster));
        using var file = File.Create(path);
        encoder.Save(file);
    }
}
#endif
