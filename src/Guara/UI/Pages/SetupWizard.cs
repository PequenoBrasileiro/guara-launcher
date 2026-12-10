using System.Windows.Shell;

namespace Guara;

sealed class SetupWizard : Window
{
    static readonly string[] Steps = ["Boas-vindas", "Localização do jogo", "Seu computador", "Perfil gráfico"];
    readonly Settings settings;
    readonly Store store;
    readonly Grid frame = new();
    readonly ContentControl body = new();
    readonly Grid stepBar = new();
    readonly Button back, next;
    readonly InstallationFields fields;
    ComputerInfo? computer;
    string? profile;
    int step;

    public SetupWizard(Settings settings, Store store)
    {
        this.settings = settings;
        this.store = store;
        Style = (Style)FindResource(typeof(Window));
        frame.Background = Paint("Background");
        Icon = Asset("Guara.ico");
        Title = "Configuração inicial · GUARÁ";
        Width = Math.Min(740, SystemParameters.WorkArea.Width - 30);
        Height = Math.Min(620, SystemParameters.WorkArea.Height - 26);
        MinWidth = 555;
        MinHeight = 390;
        ResizeMode = ResizeMode.CanResize;
        WindowStyle = WindowStyle.None;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 48, ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(0), UseAeroCaptionButtons = false
        });

        fields = new InstallationFields(this, settings.GameFolder, settings.GameExe);
        fields.Validated += () => { if (step == 1) next!.IsEnabled = fields.Installation is not null; };

        frame.RowDefinitions.Add(new() { Height = new GridLength(48) });
        frame.RowDefinitions.Add(new() { Height = GridLength.Auto });
        frame.RowDefinitions.Add(new());
        frame.RowDefinitions.Add(new() { Height = new GridLength(68) });
        var header = new DockPanel { LastChildFill = true, Margin = new Thickness(20, 0, 9, 0) };
        var close = Button("Fechar", Close);
        close.Content = Glyph("close", 16);
        close.Width = 35;
        close.Padding = new Thickness(0);
        close.BorderBrush = Brushes.Transparent;
        close.Background = Brushes.Transparent;
        close.VerticalAlignment = VerticalAlignment.Center;
        WindowChrome.SetIsHitTestVisibleInChrome(close, true);
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        var caption = Text("GUARÁ  /  CONFIGURAÇÃO INICIAL", 12, "Muted", true);
        caption.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(caption);
        MainWindow.Add(frame, new Border { Child = header, Background = Paint("Surface"),
            BorderBrush = Paint("Border"), BorderThickness = new Thickness(0, 0, 0, 1) }, 0, 0);
        stepBar.Margin = new Thickness(25, 16, 25, 4);
        for (int i = 0; i < Steps.Length; i++) stepBar.ColumnDefinitions.Add(new());
        MainWindow.Add(frame, stepBar, 0, 1);

        body.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        body.VerticalContentAlignment = VerticalAlignment.Stretch;
        MainWindow.Add(frame, Scroll(body), 0, 2);
        back = Button("Voltar", () => ShowStep(step - 1));
        next = Button("Continuar", Next, "arrow", primary: true);
        next.IsDefault = true;
        next.MinWidth = 114;
        var footer = new DockPanel { LastChildFill = false, Margin = new Thickness(25, 0, 25, 0) };
        back.VerticalAlignment = next.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(next, Dock.Right);
        footer.Children.Add(back);
        footer.Children.Add(next);
        MainWindow.Add(frame, new Border { Child = footer, Background = Paint("Surface"),
            BorderBrush = Paint("Border"), BorderThickness = new Thickness(0, 1, 0, 0) }, 0, 3);
        Content = frame;
        ShowStep(0);
    }

    void ShowStep(int index)
    {
        step = index;
        stepBar.Children.Clear();
        for (int i = 0; i < Steps.Length; i++)
        {
            var line = new Border { Height = 3, CornerRadius = new CornerRadius(2),
                Background = Paint(i <= index ? "Accent" : "Border") };
            var item = Stack(line, Space(Text(Steps[i], 11, i == index ? "Text" : "Muted", i == index), 6));
            item.Margin = new Thickness(0, 0, i == Steps.Length - 1 ? 0 : 8, 0);
            MainWindow.Add(stepBar, item, i, 0);
        }
        var view = Stack();
        view.Margin = new Thickness(25, 19, 25, 20);
        if (index == 0)
        {
            view.MaxWidth = 480;
            view.Margin = new Thickness(25, 43, 25, 20);
            view.HorizontalAlignment = HorizontalAlignment.Center;
            var logo = Card(Logo(64), 12, "Card");
            logo.HorizontalAlignment = HorizontalAlignment.Center;
            view.Children.Add(Space(logo, 6));
            view.Children.Add(Space(Center(PageTitle("Bem-vindo ao Guará")), 12));
            view.Children.Add(Space(Center(Text("Configure sua instalação e escolha como jogar com o runtime Victory.", 15, "Muted")), 7));
        }
        else
        {
            string[] titles = ["", "Localize seu jogo", "Seu computador", "Tudo pronto"];
            view.Children.Add(PageTitle(titles[index]));
            if (index == 1)
            {
                view.Children.Add(Space(Small("O Guará verifica o executável e os arquivos essenciais para a instalação."), 4, 12));
                view.Children.Add(Card(fields.Content));
            }
            else if (index == 2)
            {
                ComputerInfo detected = computer!;
                view.Children.Add(Space(Small("O perfil recomendado considera a memória do computador e da GPU."), 4, 12));
                view.Children.Add(AdaptiveHardware(detected));
                foreach (string notice in detected.Notices()) view.Children.Add(Space(Small(notice, "Earth"), 4));
            }
            else
            {
                string suggested = computer!.SuggestedProfile;
                profile ??= suggested;
                view.Children.Add(Space(Small("Salve a instalação e o perfil para abrir o launcher."), 4, 12));
                var choice = Select("Perfil gráfico inicial", Profiles.Names.Select(name =>
                    new Choice(name, name == suggested ? name + " · recomendado" : name)), profile, value => profile = value);
                view.Children.Add(Card(Stack(Text("Perfil gráfico inicial", 15, bold: true),
                    Space(choice, 8), Space(Small(fields.Installation?.Folder ?? ""), 9))));
            }
        }
        if (fields.Content.Parent is Border previous && index != 1) previous.Child = null;
        body.Content = view;
        back.Visibility = index == 0 ? Visibility.Hidden : Visibility.Visible;
        next.Content = IconText("arrow", index == 3 ? "Salvar e abrir" : "Continuar", "Background");
        next.IsEnabled = index != 1 || fields.Installation is not null;
    }

    static TextBlock Center(TextBlock element)
    {
        element.TextAlignment = TextAlignment.Center;
        return element;
    }

    static FrameworkElement AdaptiveHardware(ComputerInfo info) =>
        new AdaptiveGrid(2, 1, 457, Cell("Processador", info.Cpu), Cell("Placa de vídeo e VRAM", info.GpuSummary),
            Cell("Memória RAM", DecimalText(info.RamGiB > 0 ? info.RamGiB : null, "0.0", " GB")),
            Cell("Sistema e armazenamento", $"{info.Os} · {info.Storage}"));

    static Border Cell(string label, string value) =>
        Card(Stack(Small(label, "Accent"), Space(Text(value, 14, bold: true), 3)), 12);

    void Next()
    {
        if (step == 1)
        {
            fields.Validate();
            if (fields.Installation is not { } installation) return;
            computer = Hardware.Detect(installation.Folder);
            profile = null;
        }
        if (step < 3)
        {
            ShowStep(step + 1);
            return;
        }
        try
        {
            fields.Installation!.Apply(settings);
            Profiles.Apply(settings, profile!);
            store.Save(settings);
            DialogResult = true;
        }
        catch (Exception error)
        {
            Prompt.Inform(this, "Não foi possível salvar", error.Message);
        }
    }

#if DEBUG
    internal void VerifyStep(int index, string folder)
    {
        if (index >= 1) fields.SetPath(folder);
        if (index >= 2) computer = Hardware.Detect(folder);
        ShowStep(index);
    }
    internal FrameworkElement ScreenContent => frame;
#endif
}
