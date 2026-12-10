using System.Collections.ObjectModel;
using System.Windows.Data;
using Microsoft.Win32;

namespace Guara;

sealed class DiagnosticsPage
{
    readonly MainWindow owner;
    readonly Store store;
    readonly RuntimeSession runtime;
    readonly Telemetry telemetry;
    readonly Dictionary<string, TextBlock> metrics = new();
    readonly Dictionary<string, HistoryGraph> graphs = new();
    readonly ObservableCollection<LogEntry> visible = new();
    readonly TextBlock task = Text("", 14, bold: true);
    readonly TextBlock states = Small("");
    readonly TextBlock logLabel = Small("");
    readonly TextBlock count = Small("");
    readonly ContentControl status = new();
    readonly ListBox log = new();
    readonly List<Button> tasks = new();
    readonly Button stop;
    readonly FrameworkElement logContents;
    readonly string[] compatibilityNotices;
    readonly TextBox search = Input("", "Pesquisar nos logs");
    LogLevel? level;
    bool autoScroll;
    int revision = -1;
    LogEntry[]? opened;
    public FrameworkElement Root { get; }

    public DiagnosticsPage(MainWindow owner, Store store, RuntimeSession runtime, Settings settings, ComputerInfo computer)
    {
        this.owner = owner;
        this.store = store;
        this.runtime = runtime;
        telemetry = runtime.Telemetry;
        compatibilityNotices = computer.Notices().ToArray();
        autoScroll = settings.LogAutoScroll;
        var page = Page();
        page.Children.Add(PageTitle("Diagnóstico"));
        page.Children.Add(Space(Small("Telemetria do Victory e memória do Windows."), 3, 12));
        var toolbar = Actions(
            TaskButton("Validar config", "config"),
            TaskButton("Traduzir shaders", "shaders"),
            TaskButton("Preparar pipelines", "warm"),
            Button("Pasta de logs", () => owner.Perform(() => FileActions.Open(store.Logs)), "folder"));
        stop = Button("Encerrar tarefa", owner.StopTask, "stop");
        toolbar.Children.Add(stop);
        page.Children.Add(toolbar);

        var banner = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(status, Dock.Right);
        banner.Children.Add(status);
        banner.Children.Add(Stack(task, Space(states, 3)));
        page.Children.Add(Space(Card(banner, 12), 5, 9));

        page.Children.Add(new AdaptiveGrid(4, 2, 674,
            Metric("fps", "Taxa de quadros", "FPS"),
            Metric("frame", "Frametime", "Tempo por quadro"),
            Metric("gpu", "Uso de GPU", "Motor mais ocupado · por processo"),
            Metric("vram", "VRAM", "Uso / orçamento DXGI"),
            Metric("ram", "RAM", "Uso / total do sistema"),
            Metric("process", "Memória do processo", "Memória residente"),
            Metric("pipelines", "Pipelines pendentes", "Em preparação no Victory"),
            Metric("read", "Leitura do disco", "Taxa do DirectStorage")));

        page.Children.Add(Space(SectionTitle("Histórico"), 4, 7));
        var history = new AdaptiveGrid(3, 1, 665,
            Chart("fps", "FPS", "Accent"),
            Chart("frame", "Frametime · ms", "Earth"),
            Chart("ram", "RAM em uso · GB", "Accent"));
        page.Children.Add(history);
        var other = new AdaptiveGrid(2, 1, 622,
            Chart("process", "Memória residente · GB", "Accent"),
            Chart("vram", "VRAM em uso · GB", "Earth"));
        page.Children.Add(Space(Fold("Histórico de memória gráfica e do processo", other), 1, 8));
        logContents = BuildLog();
        page.Children.Add(Fold("Logs do runtime", logContents));
        Root = Scroll(page);
        logContents.IsVisibleChanged += (_, _) => { if (logContents.IsVisible) RefreshLogs(force: true); };
        Update();
    }

    Button TaskButton(string title, string name)
    {
        var button = Button(title, () => owner.StartTask(name));
        button.IsEnabled = !runtime.Busy;
        tasks.Add(button);
        return button;
    }

    FrameworkElement Metric(string key, string label, string hint)
    {
        var value = Text("—", 21, bold: true);
        metrics.Add(key, value);
        return Card(Stack(Text(label, bold: true), Space(value, 3), Space(Small(hint), 3)), 12);
    }

    FrameworkElement Chart(string key, string title, string color)
    {
        var graph = new HistoryGraph(color) { Height = 57, Margin = new Thickness(0, 7, 0, 0) };
        graphs.Add(key, graph);
        return Card(Stack(Text(title, 12, bold: true), graph), 11);
    }

    public void Update()
    {
        foreach (var button in tasks) button.IsEnabled = !runtime.Busy;
        stop.Visibility = runtime.Busy ? Visibility.Visible : Visibility.Collapsed;
        task.Text = runtime.Busy ? RuntimeSession.FriendlyTask(runtime.TaskName) : "Nenhuma tarefa ativa";
        string badge = runtime.Busy ? "Em execução" : runtime.Interrupted ? "Sessão interrompida" : "Em espera";
        string tone = runtime.Busy ? "Accent" : runtime.Interrupted ? "Earth" : "Muted";
        if (status.ToolTip as string != badge)
        {
            status.ToolTip = badge;
            status.Content = Badge(badge, tone);
        }
        var evidence = new List<string>();
        if (runtime.TaskName == "run" && telemetry.Disk is > 0.1) evidence.Add("Leituras de recursos em andamento");
        if (runtime.TaskName is "warm" or "shaders" || (runtime.Busy && telemetry.Pipelines is > 0))
            evidence.Add("Preparando shaders");
        if (telemetry.Ram is { Total: > 0, Free: < 2 } || (runtime.Busy && telemetry.OverVideoBudget))
            evidence.Add("Pressão de memória");
        if (telemetry.Warnings > 0 || telemetry.Errors > 0)
            evidence.Add($"{telemetry.Warnings} avisos · {telemetry.Errors} erros no log");
        if (compatibilityNotices.Length > 0) evidence.Add($"{compatibilityNotices.Length} avisos de compatibilidade");
        states.ToolTip = compatibilityNotices.Length > 0 ? string.Join(Environment.NewLine, compatibilityNotices) : null;
        states.Text = evidence.Count == 0 ? (runtime.Busy ? "Monitorando o runtime" : "Métricas de sessão aparecem durante a execução") :
            string.Join("  ·  ", evidence);
        bool busy = runtime.Busy;
        var ram = telemetry.Ram;
        metrics["fps"].Text = DecimalText(busy ? telemetry.Fps : null, "0.0", "");
        metrics["frame"].Text = DecimalText(busy ? telemetry.Frame : null, "0.0", " ms");
        metrics["gpu"].Text = DecimalText(busy ? runtime.GpuUsage : null, "0.0", "%");
        metrics["gpu"].ToolTip = telemetry.GpuMs is double gpuMs
            ? "Tempo de GPU por quadro no Victory: " + DecimalText(gpuMs, "0.0", " ms")
            : "Aguardando o contador de GPU do Windows.";
        metrics["vram"].Text = busy && telemetry.Vram is double vram
            ? DecimalText(vram / 1024, "0.00", "") + " / " + DecimalText(telemetry.VramBudget / 1024, "0.0", " GB") : "—";
        metrics["ram"].Text = ram.Total > 0
            ? DecimalText(ram.Total - ram.Free, "0.0", "") + " / " + DecimalText(ram.Total, "0.0", " GB") : "—";
        metrics["ram"].ToolTip = $"Disponível: {ram.Free:F1} GB · Commit disponível: {ram.CommitFree:F1} GB";
        metrics["process"].Text = DecimalText(telemetry.ProcessGiB, "0.00", " GB");
        metrics["pipelines"].Text = busy ? telemetry.Pipelines?.ToString() ?? "—" : "—";
        metrics["read"].Text = DecimalText(busy ? telemetry.Disk : null, "0.0", " MB/s");
        foreach (var (key, graph) in graphs) graph.Update(telemetry.History(key));
        if (logContents.IsVisible) RefreshLogs();
    }

    FrameworkElement BuildLog()
    {
        var severity = Select("Severidade", [new("", "Todos os níveis"), new("INFO", "INFO"),
            new("WARN", "WARN"), new("ERROR", "ERROR")], "", value =>
        {
            level = value switch { "INFO" => LogLevel.Info, "WARN" => LogLevel.Warn, "ERROR" => LogLevel.Error, _ => null };
            RefreshLogs(force: true);
        });
        severity.Width = 145;
        search.Margin = new Thickness(7, 0, 0, 0);
        search.Tag = "Pesquisar nos logs";
        search.TextChanged += (_, _) => RefreshLogs(force: true);
        var filters = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(severity, Dock.Left);
        filters.Children.Add(severity);
        filters.Children.Add(search);

        log.Height = 232;
        log.Background = Paint("Background");
        log.Foreground = Paint("Text");
        log.BorderBrush = Paint("Border");
        log.FontFamily = new FontFamily("Consolas");
        log.FontSize = 11;
        log.ItemsSource = visible;
        log.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        ScrollViewer.SetHorizontalScrollBarVisibility(log, ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(log, ScrollBarVisibility.Auto);
        VirtualizingPanel.SetIsVirtualizing(log, true);
        VirtualizingPanel.SetVirtualizationMode(log, VirtualizationMode.Recycling);

        var line = new FrameworkElementFactory(typeof(TextBlock));
        line.SetBinding(TextBlock.TextProperty, new Binding(nameof(LogEntry.Text)));
        line.SetBinding(FrameworkElement.ToolTipProperty, new Binding(nameof(LogEntry.Text)));
        line.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        line.SetValue(TextBlock.ForegroundProperty, Paint("Muted"));
        var template = new DataTemplate { VisualTree = line };
        foreach (var entry in new[] { (LogLevel.Warn, "Earth"), (LogLevel.Error, "Danger") })
        {
            var trigger = new DataTrigger { Binding = new Binding(nameof(LogEntry.Level)), Value = entry.Item1 };
            trigger.Setters.Add(new Setter(TextBlock.ForegroundProperty, Paint(entry.Item2)));
            template.Triggers.Add(trigger);
        }
        log.ItemTemplate = template;
        var auto = Switch("Rolagem automática", autoScroll, enabled =>
        {
            autoScroll = enabled;
            owner.SetLogAutoScroll(enabled);
            if (enabled && visible.Count > 0) log.ScrollIntoView(visible[^1]);
        });
        return Card(Stack(filters, Space(Actions(auto,
                Button("Copiar", () => owner.Perform(Copy)),
                Button("Exportar", () => owner.Perform(Export)),
                Button("Abrir log", () => owner.Perform(OpenLog)),
                Button("Voltar ao atual", () => { opened = null; RefreshLogs(force: true); })), 8),
            log, Space(count, 6), Space(logLabel, 3)), 12);
    }

    void RefreshLogs(bool force = false)
    {
        if (!force && (opened is not null || revision == telemetry.Revision)) return;
        revision = telemetry.Revision;
        logLabel.Text = opened is null ? runtime.CurrentLog ?? "Aguardando a primeira tarefa." : "Arquivo anterior · visualização das últimas 1.000 linhas";
        var next = (opened is null ? telemetry.Filter(search.Text.Trim(), level) :
            opened.Where(entry => (!level.HasValue || entry.Level == level) &&
                entry.Text.Contains(search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase))).ToArray();
        int commonStart = force || visible.Count == 0 ? -1 : Array.FindIndex(next, item => ReferenceEquals(item, visible[^1]));
        if (commonStart < 0) visible.Clear();
        else
        {
            int remove = visible.Count - commonStart - 1;
            for (int index = 0; index < remove; index++) visible.RemoveAt(0);
        }
        for (int index = commonStart + 1; index < next.Length; index++) visible.Add(next[index]);
        count.Text = $"{next.Length} linhas · até 1.000 em memória";
        if (autoScroll && visible.Count != 0) log.ScrollIntoView(visible[^1]);
    }

    string FilteredText() => string.Join(Environment.NewLine, visible.Select(entry => entry.Text));
    void Copy()
    {
        if (visible.Count == 0) return;
        Clipboard.SetText(FilteredText());
        owner.Announce("Linhas filtradas copiadas.", "Accent");
    }

    void Export()
    {
        var dialog = new SaveFileDialog { Title = "Exportar as linhas filtradas", FileName = "guara-diagnostico.log", Filter = "Log (*.log)|*.log" };
        if (dialog.ShowDialog(owner) != true) return;
        Store.WriteAtomic(dialog.FileName, FilteredText());
        owner.Announce("Log exportado.", "Accent");
    }

    void OpenLog()
    {
        var dialog = new OpenFileDialog { Title = "Abrir log para consulta", InitialDirectory = store.Logs, Filter = "Log (*.log)|*.log" };
        if (dialog.ShowDialog(owner) != true) return;
        using var stream = new FileStream(dialog.FileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        bool partial = stream.Length > 1_000_000;
        if (partial) stream.Seek(-1_000_000, SeekOrigin.End);
        using var reader = new StreamReader(stream);
        if (partial) reader.ReadLine();
        var entries = new Telemetry();
        while (reader.ReadLine() is { } raw) entries.Accept(raw.Length > 4096 ? raw[..4096] + "…" : raw);
        opened = entries.Filter("", null).ToArray();
        RefreshLogs(force: true);
    }
}
