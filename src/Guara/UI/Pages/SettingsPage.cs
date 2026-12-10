using Microsoft.Win32;

namespace Guara;

sealed partial class MainWindow
{
    bool cacheOperation;

    FrameworkElement SettingsPage()
    {
        var page = Page();
        page.Children.Add(PageTitle("Configurações"));
        page.Children.Add(Space(Small("Gerencie a instalação, as preferências e os arquivos locais do Guará."), 3, 15));

        var fields = new InstallationFields(this, settings.GameFolder,
            string.Equals(Path.GetFileName(settings.GameExe), GameInstallation.DefaultExecutable, StringComparison.OrdinalIgnoreCase)
                ? "" : settings.GameExe);
        var update = Button("Usar esta instalação", () => Perform(() =>
        {
            if (!AllowEditing()) return;
            if (fields.Installation is not { } installation) throw new InvalidOperationException("Selecione uma instalação válida.");
            installation.Apply(settings);
            computer = Hardware.Detect(settings.GameFolder);
            Changed();
            Announce("Instalação selecionada. Salve para aplicar.", "Accent");
        }), primary: true);
        update.HorizontalAlignment = HorizontalAlignment.Left;
        update.IsEnabled = !runtime.Busy && fields.Installation is not null;
        fields.Validated += () => update.IsEnabled = !runtime.Busy && fields.Installation is not null;
        fields.Content.IsEnabled = !runtime.Busy;
        page.Children.Add(Space(SettingsCard("folder", "Instalação do jogo", fields.Content, Space(update, 9)), 0, 12));

        var shortcuts = Actions(
            Button("Abrir dados", () => Perform(() => FileActions.Open(store.Home))),
            Button("Abrir runtime", () => Perform(() => FileActions.Open(Path.GetDirectoryName(store.Runtime)!))));
        var cache = Button("Limpar cache", () => _ = ClearCache());
        cache.IsEnabled = !runtime.Busy && !cacheOperation;
        var data = SettingsCard("folder", "Arquivos locais",
            Small(store.Home, "Accent"), Space(shortcuts, 7),
            Small("A limpeza remove o cache do runtime. A próxima execução poderá recompilar shaders."),
            Space(Actions(Button("Abrir cache", () => Perform(() => FileActions.Open(store.Cache))), cache), 6));

        var prefs = SettingsCard("advanced", "Interface",
            Switch("Navegação compacta", settings.CompactNavigation, value =>
            {
                settings.CompactNavigation = value;
                SetNavigation(ActualWidth);
                Changed();
            }),
            Switch("Rolagem automática nos logs", settings.LogAutoScroll, value =>
            {
                settings.LogAutoScroll = value;
                Changed();
            }));
        prefs.IsEnabled = !runtime.Busy;

        var backups = SettingsCard("save", "Backups e configurações",
            Small("O Guará cria uma cópia dos ajustes antes de cada gravação."),
            Space(Actions(Button("Abrir backups", () => Perform(() => FileActions.Open(store.Backups))),
                Button("Criar backup", () => Perform(() => { store.Backup(); Announce("Backup criado.", "Accent"); })),
                Button("Restaurar backup", () => Perform(() => ImportSettings(store.Backups)))), 6),
            Actions(Button("Importar configurações", () => Perform(() => ImportSettings())),
                Button("Exportar configurações", () => Perform(ExportSettings))));

        var acknowledger = Button("Reconhecer sessão interrompida", () => Perform(() =>
        {
            if (!Prompt.Confirm(this, "Sessão interrompida", "Confirme após verificar a causa da interrupção e encerrar o runtime.", "Reconhecer")) return;
            runtime.Acknowledge();
            Navigate("settings", animate: false);
            Announce("Interrupção reconhecida.", "Accent");
        }));
        acknowledger.IsEnabled = runtime.Interrupted && !runtime.Busy;
        string runtimeVersion = File.Exists(store.Runtime)
            ? System.Diagnostics.FileVersionInfo.GetVersionInfo(store.Runtime).ProductVersion ?? "Versão interna indisponível"
            : "Runtime ausente";
        var about = SettingsCard("home", "Sobre o Guará",
            Text("GUARÁ Launcher " + Program.Version, 15, bold: true),
            Small(".NET 8 · Windows x64 · Victory · " + runtimeVersion),
            Space(Actions(Button("Licenças e créditos", () => Perform(() => FileActions.Open(Path.Combine(store.Root, "licenses")))),
                acknowledger), 6));

        page.Children.Add(new AdaptiveGrid(2, 1, 707, data, prefs, backups, about));
        return Scroll(page);
    }

    static FrameworkElement SettingsCard(string icon, string title, params FrameworkElement[] rows)
    {
        var content = Stack(IconText(icon, title, "Accent"));
        foreach (var row in rows)
        {
            if (row.Margin == default) Space(row, 5);
            content.Children.Add(row);
        }
        return Card(content);
    }

    void ImportSettings(string? initialDirectory = null)
    {
        if (!AllowEditing()) return;
        var dialog = new OpenFileDialog { Title = "Selecionar configurações do Guará", Filter = "Configurações JSON (*.json)|*.json" };
        if (initialDirectory is not null) dialog.InitialDirectory = initialDirectory;
        if (dialog.ShowDialog(this) != true) return;
        var imported = Store.ReadSettings(dialog.FileName, strict: initialDirectory is null);
        if (!GameInstallation.IsValid(imported)) throw new InvalidOperationException("O arquivo indica uma instalação inválida ou indisponível.");
        settings = imported;
        computer = Hardware.Detect(settings.GameFolder);
        SetNavigation(ActualWidth);
        Changed();
        Navigate("settings", animate: false);
        Announce("Configurações carregadas. Salve para aplicar.", "Accent");
    }

    void ExportSettings()
    {
        var dialog = new SaveFileDialog { Title = "Exportar configurações", FileName = "guara-configuracoes.json",
            Filter = "Configurações JSON (*.json)|*.json", AddExtension = true };
        if (dialog.ShowDialog(this) != true) return;
        Store.Export(dialog.FileName, settings);
        Announce("Configurações exportadas.", "Accent");
    }

    async Task ClearCache()
    {
        if (cacheOperation || !AllowEditing()) return;
        if (!Perform(() =>
        {
            if (RuntimeSession.AnotherRuntime()) throw new InvalidOperationException("Encerre o runtime antes de limpar o cache.");
        })) return;
        if (!Prompt.Confirm(this, "Limpar cache?", "O conteúdo da pasta de cache do Guará será excluído.", "Excluir cache")) return;
        cacheOperation = true;
        Navigate("settings", animate: false);
        Announce("Limpando cache…");
        try
        {
            await Task.Run(() =>
            {
                if (RuntimeSession.AnotherRuntime()) throw new InvalidOperationException("Encerre o runtime antes de limpar o cache.");
                FileActions.ClearCache(store);
            });
            Announce("Cache limpo.", "Accent");
        }
        catch (Exception error) { Announce("Limpeza do cache · " + error.Message, "Earth"); }
        finally
        {
            cacheOperation = false;
            if (active == "settings") Navigate("settings", animate: false);
        }
    }

    internal void SetLogAutoScroll(bool enabled)
    {
        settings.LogAutoScroll = enabled;
        Changed();
    }
}
