namespace Guara;

sealed partial class MainWindow
{
    FrameworkElement HomePage()
    {
        var page = Page();
        page.Children.Add(HomeHero());
        var profilesHeader = new DockPanel { Margin = new Thickness(0, 20, 0, 10), LastChildFill = true };
        var edit = Button("Ajustar gráficos", () => Navigate("graphics"), "advanced");
        edit.MinHeight = 30;
        DockPanel.SetDock(edit, Dock.Right);
        profilesHeader.Children.Add(edit);
        profilesHeader.Children.Add(SectionTitle("Perfis gráficos"));
        page.Children.Add(profilesHeader);

        var profileNames = new[] { "speed", "balance", "quality", "advanced" };
        string[] descriptions = [ "Prioriza FPS e reduz a carga na GPU.", "Equilibra qualidade visual e fluidez.",
            "Prioriza resolução e fidelidade visual.", "Usa seus ajustes de renderização." ];
        string current = Profiles.Current(settings);
        var cards = Profiles.Names.Select((name, index) =>
            ProfileCard(name, profileNames[index], descriptions[index], current == name)).ToArray();
        page.Children.Add(new AdaptiveGrid(4, 2, 696, cards));

        string date = runtime.LastSession is { } last
            ? last.EndedAt.ToLocalTime().ToString("dd/MM/yyyy · HH:mm") + $" · saída {last.ExitCode}"
            : legacySession is DateTime logged ? logged.ToString("dd/MM/yyyy · HH:mm") : "Nenhuma sessão registrada";
        string target = settings.Console == "series-x" ? "Series X" : "Series S";
        var summary = new AdaptiveGrid(3, 1, 666,
            Summary("chip", "Seu computador", computer.Cpu, computer.GpuSummary + $" · {computer.RamGiB:F1} GB RAM"),
            Summary("clock", "Última sessão", date, "Perfil de console · " + target),
            Summary("folder", "Instalação", Path.GetFileName(settings.GameExe), File.Exists(store.Runtime)
                ? $"Guará {Program.Version} · {computer.Storage}" : $"Guará {Program.Version} · Runtime ausente"));
        page.Children.Add(Space(summary, 7));
        return Scroll(page);
    }

    static double HeroHeight(double windowHeight) => windowHeight < 670 ? 248 : 300;

    FrameworkElement HomeHero()
    {
        var hero = new Grid { ClipToBounds = true, MinHeight = HeroHeight(IsLoaded ? ActualHeight : Height), Background = Paint("Surface") };
        this.hero = hero;
        hero.ColumnDefinitions.Add(new() { Width = new GridLength(3, GridUnitType.Star) });
        hero.ColumnDefinitions.Add(new() { Width = new GridLength(7, GridUnitType.Star) });
        var image = new Border { Background = new ImageBrush(Asset("Cerrado.jpg"))
        {
            Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Right, AlignmentY = AlignmentY.Top
        } };
        Add(hero, image, 1, 0);
        var veil = new Border { Background = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Color.FromRgb(25, 34, 29), 0), new(Color.FromRgb(25, 34, 29), 0.22),
                new(Color.FromArgb(244, 25, 34, 29), 0.34), new(Color.FromArgb(190, 21, 28, 24), 0.50),
                new(Color.FromArgb(0, 16, 21, 18), 0.81)
            }, new Point(0, 0), new Point(1, 0)) };
        Grid.SetColumnSpan(veil, 2);
        hero.Children.Add(veil);

        var introduction = Stack();
        introduction.VerticalAlignment = VerticalAlignment.Center;
        introduction.HorizontalAlignment = HorizontalAlignment.Left;
        introduction.MaxWidth = 465;
        introduction.Margin = new Thickness(27, 24, 35, 24);
        introduction.Children.Add(Eyebrow("JOGO SELECIONADO", "Accent"));
        introduction.Children.Add(Space(Text(GameInstallation.DisplayName(settings), 42, bold: true), 8));
        introduction.Children.Add(Space(Text(Profiles.Current(settings) + "  ·  " + "limite de " + settings.FpsCap + " FPS",
            15, "Muted"), 4));
        var start = Button("JOGAR", () => StartTask("run"), "play", primary: true);
        start.MinHeight = 43;
        start.MinWidth = 118;
        start.IsEnabled = !runtime.Busy && !runtime.Interrupted && File.Exists(store.Runtime);
        if (runtime.Interrupted) start.ToolTip = "Revise a sessão interrompida em Configurações.";
        var detail = runtime.Busy
            ? Button("Encerrar tarefa", StopTask, "stop")
            : Button("Pasta do jogo", () => Navigate("settings"), "folder");
        detail.MinHeight = 43;
        introduction.Children.Add(Space(Actions(start, detail), 19));
        Grid.SetColumnSpan(introduction, 2);
        hero.Children.Add(introduction);

        var holder = Card(hero, 0);
        holder.ClipToBounds = true;
        holder.SizeChanged += (_, args) =>
        {
            if (args.NewSize.Width > 2 && args.NewSize.Height > 2)
                hero.Clip = new RectangleGeometry(new Rect(0, 0, args.NewSize.Width - 2, args.NewSize.Height - 2), 9, 9);
        };
        return holder;
    }

    Button ProfileCard(string name, string icon, string description, bool selected)
    {
        var button = Button(name, () =>
        {
            Profiles.Apply(settings, name);
            Changed();
            Navigate("home", animate: false);
        });
        button.IsEnabled = !runtime.Busy;
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.VerticalContentAlignment = VerticalAlignment.Top;
        button.Padding = new Thickness(13, 11, 13, 11);
        button.MinHeight = 105;
        button.Background = Paint(selected ? "Card" : "Surface");
        button.BorderBrush = Paint(selected ? "Accent" : "Border");
        var badge = new DockPanel { LastChildFill = false };
        badge.Children.Add(Glyph(icon, 18, selected ? "Accent" : "Earth"));
        if (selected)
        {
            var tick = Glyph("check", 15, "Accent");
            DockPanel.SetDock(tick, Dock.Right);
            badge.Children.Add(tick);
        }
        button.Content = Stack(badge, Space(Text(name, 14, bold: true), 7), Space(Small(description), 2));
        System.Windows.Automation.AutomationProperties.SetItemStatus(button, selected ? "Perfil atual" : "");
        return button;
    }

    static Border Summary(string icon, string label, string value, string detail) =>
        Card(Stack(IconText(icon, label, "Muted"), Space(Text(value, 14, bold: true), 7), Space(Small(detail), 3)), 13);
}
