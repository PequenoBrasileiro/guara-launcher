using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Threading;

namespace Guara;

sealed partial class MainWindow : Window
{
    static readonly (string Id, string Title)[] Pages =
    [
        ("home", "Início"), ("graphics", "Gráficos"), ("advanced", "Avançado"),
        ("diagnostics", "Diagnóstico"), ("settings", "Configurações")
    ];

    readonly Store store;
    readonly RuntimeSession runtime;
    readonly Grid frame = new() { ClipToBounds = true };
    readonly ContentControl content = new();
    readonly ContentControl status = new();
    readonly TextBlock title = Text("Início", 13, "Text", true);
    readonly TextBlock notification = Small("");
    readonly Button save;
    readonly StackPanel navigation = Stack();
    readonly Dictionary<string, Button> links = new();
    readonly ColumnDefinition sidebarColumn = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly DateTime? legacySession;
    readonly Settings defaults;
    Settings settings;
    ComputerInfo computer;
    DiagnosticsPage? diagnosis;
    string active = "home";
    bool compact, dirty, previousBusy;
    Grid? hero;

    public MainWindow(Settings settings, Store store, RuntimeSession runtime)
    {
        this.settings = settings;
        this.store = store;
        this.runtime = runtime;
        defaults = store.ReadDefaults();
        computer = Hardware.Detect(settings.GameFolder);
        legacySession = store.LastRunLog();
        Style = (Style)FindResource(typeof(Window));
        frame.Background = Paint("Background");
        Icon = Asset("Guara.ico");

        Title = "GUARÁ Launcher " + Program.Version;
        MinWidth = 690;
        MinHeight = 420;
        Width = Math.Min(1280, SystemParameters.WorkArea.Width - 24);
        Height = Math.Min(780, SystemParameters.WorkArea.Height - 22);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.CanResize;
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 50, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0),
            UseAeroCaptionButtons = false
        });

        save = Button("Salvar", () => Perform(Save), "save");
        var header = BuildHeader();
        var rail = BuildSidebar();
        frame.ColumnDefinitions.Add(sidebarColumn);
        frame.ColumnDefinitions.Add(new());
        frame.RowDefinitions.Add(new() { Height = new GridLength(50) });
        frame.RowDefinitions.Add(new());
        frame.RowDefinitions.Add(new() { Height = new GridLength(29) });
        Add(frame, rail, 0, 0, rowSpan: 3);
        Add(frame, header, 1, 0);
        Add(frame, content, 1, 1);
        notification.VerticalAlignment = VerticalAlignment.Center;
        notification.TextWrapping = TextWrapping.NoWrap;
        notification.TextTrimming = TextTrimming.CharacterEllipsis;
        Add(frame, new Border
        {
            Child = notification, Padding = new Thickness(28, 0, 12, 0), BorderBrush = Paint("Border"),
            BorderThickness = new Thickness(0, 1, 0, 0), Background = Paint("Background")
        }, 1, 2);
        Content = frame;
        content.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        content.VerticalContentAlignment = VerticalAlignment.Stretch;
        Navigate("home");
        SetNavigation(Width);
        SizeChanged += (_, args) =>
        {
            SetNavigation(args.NewSize.Width);
            if (hero is not null) hero.MinHeight = HeroHeight(args.NewSize.Height);
        };
        Closing += (_, args) =>
        {
            if (runtime.Busy || cacheOperation)
            {
                args.Cancel = true;
                Announce(cacheOperation ? "Aguarde a limpeza do cache." : "Encerre a tarefa do runtime antes de fechar o Guará.", "Earth");
                return;
            }
            if (!dirty) return;
            var result = Prompt.SaveBeforeClosing(this);
            args.Cancel = result == MessageBoxResult.Cancel || (result == MessageBoxResult.Yes && !Perform(Save));
        };
        Closed += (_, _) => timer.Stop();
        timer.Tick += (_, _) => Tick();
        Loaded += (_, _) => timer.Start();
        InputBindings.Add(new KeyBinding(new SaveCommand(this), Key.S, ModifierKeys.Control));
        Announce(runtime.Interrupted ? "Sessão anterior interrompida. Revise o aviso em Configurações." : "Configuração carregada.",
            runtime.Interrupted ? "Earth" : "Muted");
    }

    sealed class SaveCommand(MainWindow window) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => !window.runtime.Busy;
        public void Execute(object? parameter) => window.Perform(window.Save);
    }

    internal static void Add(Grid grid, UIElement item, int column, int row, int rowSpan = 1)
    {
        Grid.SetColumn(item, column);
        Grid.SetRow(item, row);
        Grid.SetRowSpan(item, rowSpan);
        grid.Children.Add(item);
    }

    FrameworkElement BuildHeader()
    {
        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(Eyebrow("LAUNCHER", "Muted"));
        var slash = Small("/");
        slash.Margin = new Thickness(9, 0, 9, 0);
        left.Children.Add(slash);
        left.Children.Add(title);
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        status.Margin = new Thickness(0, 0, 12, 0);
        right.Children.Add(status);
        save.Margin = new Thickness(0, 0, 14, 0);
        save.MinHeight = 30;
        WindowChrome.SetIsHitTestVisibleInChrome(save, true);
        right.Children.Add(save);
        right.Children.Add(CaptionButton("Minimizar", "minimize", () => WindowState = WindowState.Minimized));
        var maximize = CaptionButton("Maximizar ou restaurar", "maximize", ToggleMaximize);
        StateChanged += (_, _) => maximize.Content = Glyph(WindowState == WindowState.Maximized ? "restore" : "maximize", 16);
        right.Children.Add(maximize);
        right.Children.Add(CaptionButton("Fechar", "close", Close));
        var header = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(right, Dock.Right);
        header.Children.Add(right);
        header.Children.Add(left);
        return new Border { Background = Paint("Background"), BorderBrush = Paint("Border"),
            BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(28, 0, 8, 0), Child = header };
    }

    void ToggleMaximize() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    Button CaptionButton(string name, string icon, Action click)
    {
        var button = Button(name, click);
        button.Background = Brushes.Transparent;
        button.BorderBrush = Brushes.Transparent;
        button.Content = Glyph(icon, 16);
        button.Padding = new Thickness(0);
        button.Width = 34;
        button.MinHeight = 28;
        WindowChrome.SetIsHitTestVisibleInChrome(button, true);
        return button;
    }

    FrameworkElement BuildSidebar()
    {
        var grid = new Grid();
        grid.RowDefinitions.Add(new() { Height = new GridLength(88) });
        grid.RowDefinitions.Add(new());
        grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
        var brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        brand.Margin = new Thickness(15, 0, 0, 0);
        var mark = Card(Logo(30), 4, "Card");
        mark.VerticalAlignment = VerticalAlignment.Center;
        brand.Children.Add(mark);
        var wordmark = Stack(Text("GUARÁ", 23, bold: true), Eyebrow("LAUNCHER", "Muted"));
        wordmark.Margin = new Thickness(8, 0, 0, 0);
        wordmark.VerticalAlignment = VerticalAlignment.Center;
        brand.Children.Add(wordmark);
        wideBrand = wordmark;
        Add(grid, brand, 0, 0);

        navigation.Margin = new Thickness(10, 12, 10, 0);
        foreach (var (id, label) in Pages)
        {
            var link = Button(label, () => Navigate(id));
            link.HorizontalContentAlignment = HorizontalAlignment.Left;
            link.Height = 43;
            link.Margin = new Thickness(0, 0, 0, 5);
            links.Add(id, link);
            navigation.Children.Add(link);
        }
        Add(grid, navigation, 0, 1);
        var footer = Small("v" + Program.Version);
        footer.Margin = new Thickness(16, 0, 8, 19);
        Add(grid, footer, 0, 2);

        return new Border { Child = grid, Background = Paint("Surface"), BorderBrush = Paint("Border"),
            BorderThickness = new Thickness(0, 0, 1, 0) };
    }

    FrameworkElement wideBrand = null!;
    void SetNavigation(double width)
    {
        compact = settings.CompactNavigation || width < 1100;
        sidebarColumn.Width = new GridLength(compact ? 68 : 188);
        wideBrand.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        RenderNavigation();
    }

    void RenderNavigation()
    {
        foreach (var (id, label) in Pages)
        {
            bool selected = id == active;
            var button = links[id];
            button.Content = compact ? Glyph(id, 19, selected ? "Accent" : "Muted") :
                IconText(id, label, selected ? "Accent" : "Muted");
            button.HorizontalContentAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            button.Padding = new Thickness(compact ? 0 : 11, 0, 0, 0);
            button.Background = selected ? Paint("Card") : Brushes.Transparent;
            button.BorderBrush = selected ? Paint("Border") : Brushes.Transparent;
            AutomationProperties.SetItemStatus(button, selected ? "Página atual" : "");
        }
    }

    internal void Navigate(string id, bool animate = true)
    {
        active = id;
        title.Text = Pages.First(page => page.Id == id).Title;
        diagnosis = null;
        hero = null;
        var page = id switch
        {
            "home" => HomePage(),
            "graphics" => GraphicsPage(),
            "advanced" => AdvancedPage(),
            "diagnostics" => (diagnosis = new DiagnosticsPage(this, store, runtime, settings, computer)).Root,
            "settings" => SettingsPage(),
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };
        content.Content = page;
        if (animate && IsLoaded && SystemParameters.ClientAreaAnimation)
            page.BeginAnimation(OpacityProperty, new DoubleAnimation(0.80, 1, TimeSpan.FromMilliseconds(130)));
        RenderNavigation();
        RefreshHeader();
    }

    internal void Announce(string message, string color = "Muted")
    {
        notification.Text = message;
        notification.ToolTip = message;
        notification.Foreground = Paint(color);
    }

    internal bool Perform(Action action)
    {
        try { action(); return true; }
        catch (Exception error)
        {
            Prompt.Inform(this, "Ação não concluída", error.Message);
            Announce(error.Message, "Earth");
            return false;
        }
    }

    bool AllowEditing()
    {
        if (runtime.Busy) Announce("Encerre a tarefa do runtime antes de editar.", "Earth");
        return !runtime.Busy;
    }

    void SetValue(string key, string value)
    {
        if (string.Equals(settings.Env.GetValueOrDefault(key, ""), value, StringComparison.Ordinal)) return;
        if (value.Length == 0) settings.Env.Remove(key);
        else settings.Env[key] = value;
        if (Profiles.AffectsProfile(key)) settings.GraphicsProfile = Profiles.Custom;
        Changed();
    }

    string Get(string key, string fallback = "") => settings.Env.GetValueOrDefault(key, fallback);
    void Changed()
    {
        dirty = true;
        RefreshHeader();
        Announce("Alterações pendentes. Salve para aplicar.");
    }

    internal void Save()
    {
        if (!AllowEditing()) return;
        store.Save(settings);
        dirty = false;
        RefreshHeader();
        Announce("Configurações salvas.", "Accent");
    }

    void RefreshHeader()
    {
        bool installed = File.Exists(store.Runtime);
        status.Content = runtime.Busy ? Badge("Runtime ativo", "Accent") :
            runtime.Interrupted ? Badge("Revisar sessão", "Earth") :
            installed ? Badge("Runtime pronto", "Accent") : Badge("Runtime ausente", "Earth");
        save.IsEnabled = dirty && !runtime.Busy;
    }

    internal void StartTask(string task) => Perform(() =>
    {
        if (cacheOperation) throw new InvalidOperationException("Aguarde a limpeza do cache.");
        runtime.EnsureCanStart(task);
        if (task != "config" && !Prompt.Confirm(this, RuntimeSession.FriendlyTask(task),
            "O runtime é experimental. Houve relatos de falhas graves neste perfil.", "Iniciar tarefa"))
            return;
        runtime.Start(settings, task);
        dirty = false;
        previousBusy = true;
        Navigate("diagnostics");
        Announce("Tarefa em execução · " + RuntimeSession.FriendlyTask(task), "Accent");
    });

    internal void StopTask() => Perform(() =>
    {
        if (runtime.RequestClose())
            Announce("Solicitação de fechamento enviada.");
        else if (Prompt.Confirm(this, "Encerrar runtime?", "Forçar o encerramento pode perder progresso.", "Encerrar"))
            runtime.ForceClose();
    });

    void Tick()
    {
        try
        {
            SessionResult? ended = runtime.Poll();
            if (runtime.Busy != previousBusy)
            {
                previousBusy = runtime.Busy;
                if (diagnosis is null) Navigate(active, animate: false);
                else RefreshHeader();
            }
            diagnosis?.Update();
            if (ended is not null)
                Announce($"{RuntimeSession.FriendlyTask(ended.Task)} encerrado · código {ended.ExitCode}.",
                    ended.ExitCode == 0 ? "Accent" : "Earth");
            else if (runtime.Busy && runtime.Telemetry.Ram is { Total: > 0, Free: < 1 })
                Announce("Pouca RAM disponível. Encerre o runtime normalmente.", "Earth");
        }
        catch (Exception error) { Announce("Monitor do runtime · " + error.Message, "Earth"); }
    }

    internal FrameworkElement ScreenContent => frame;
}
