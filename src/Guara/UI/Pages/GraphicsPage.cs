using System.Globalization;
using System.Windows.Automation;

namespace Guara;

sealed partial class MainWindow
{
    FrameworkElement GraphicsPage()
    {
        var page = Page();
        page.Children.Add(PageTitle("Gráficos"));
        page.Children.Add(Space(Text("Ajuste a exibição, a qualidade de imagem e a preparação do jogo.", color: "Muted"), 3, 16));
        string current = Profiles.Current(settings);
        var selector = Select("Perfil gráfico", Profiles.Names.Select(x => new Choice(x, x)), current, next =>
        {
            Profiles.Apply(settings, next);
            Changed();
            Navigate("graphics", animate: false);
        });
        selector.Width = 174;
        var top = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(selector, Dock.Right);
        top.Children.Add(selector);
        top.Children.Add(Stack(Text("Perfil gráfico", 15, bold: true), Space(Small("Ajuste manual da imagem ativa o perfil Personalizado."), 2)));
        selector.IsEnabled = !runtime.Busy;
        page.Children.Add(Space(Card(top, 13), 0, 12));

        var display = GraphicsCategory("graphics", "Exibição",
            VideoChoice("Resolução de saída", "Resolução solicitada ao jogo.", "VICTORY_OUTPUT", "1280x720",
                Choices("1280x720", "1664x936", "1920x1080", "2560x1440", "3840x2160")),
            VideoChoice("Modo de janela", "Limite da janela inicial. Use F11 no jogo para alternar para tela cheia sem bordas.",
                "VICTORY_WINDOW_MAX", "", [new("", "Limite automático"), .. Choices("1280x720", "1600x900", "1920x1080")]),
            Labeled("Limite de FPS", "O limite interno do jogo pode ser menor.", Select("Limite de FPS",
                Choices("20", "30", "40", "60"), settings.FpsCap.ToString(CultureInfo.InvariantCulture),
                value => { settings.FpsCap = int.Parse(value, CultureInfo.InvariantCulture); Changed(); })));

        var image = GraphicsCategory("quality", "Qualidade de imagem",
            VideoChoice("Resolução interna", "Porcentagem da resolução de saída.", "VICTORY_RENDER_SCALE", "0.5",
                [new("0.5", "50%"), new("0.6", "60%"), new("0.67", "67%"), new("0.75", "75%"), new("0.85", "85%"), new("1.0", "100%")]),
            VideoChoice("Upscaling", "O FidelityFX é experimental e depende do perfil do jogo.", "VICTORY_UPSCALER", "",
                [new("", "Padrão do runtime"), new("6", "Método do jogo"), new("7", "AMD FidelityFX")]),
            VideoChoice("Filtragem de texturas", "Nitidez de texturas vistas em ângulo.", "VICTORY_ANISO", "1",
                [new("1", "Original"), new("2", "2×"), new("4", "4×"), new("8", "8×"), new("16", "16×")]),
            Sharpness());

        var compatibility = GraphicsCategory("chip", "Compatibilidade",
            Labeled("Perfil de hardware", "Series S tende a usar menos memória.", Select("Perfil de hardware",
                [new("series-s", "Series S"), new("series-x", "Series X")], settings.Console,
                value => { settings.Console = value; Changed(); })),
            VideoSwitch("Otimizar leitura para HDD", "Um leitor por vez. Pode reduzir a vazão em SSD.", "VICTORY_DSTORAGE_FILE_READS"),
            VideoSwitch("Preparar shaders", "Prepara pipelines na inicialização do runtime.", "VICTORY_BOOT_WARM"));

        var overlay = GraphicsCategory("diagnostics", "Interface no jogo",
            VideoSwitch("Painel de desempenho", "Mostra as métricas disponíveis na sobreposição do runtime.", "VICTORY_PANEL"),
            VideoSwitch("Áudio do jogo", "Habilita a reprodução de áudio no runtime.", "VICTORY_AUDIO", "on", "off", true));

        var cards = new AdaptiveGrid(2, 1, 767, display, image, compatibility, overlay);
        cards.IsEnabled = !runtime.Busy;
        page.Children.Add(cards);
        return Scroll(page);
    }

    static Choice[] Choices(params string[] values) => values.Select(value => new Choice(value, value)).ToArray();

    FrameworkElement GraphicsCategory(string icon, string name, params FrameworkElement[] rows)
    {
        var content = Stack(IconText(icon, name, "Accent"));
        foreach (var row in rows)
        {
            content.Children.Add(Space(Divider(), 4));
            content.Children.Add(row);
        }
        return Card(content, 14);
    }

    Grid VideoChoice(string name, string description, string key, string fallback, Choice[] items) =>
        Labeled(name, description, Select(name, items, Get(key, fallback), value => SetValue(key, value)));

    FrameworkElement VideoSwitch(string label, string hint, string key, string enabled = "1", string disabled = "0", bool fallback = false)
    {
        string prior = Get(key, fallback ? enabled : disabled);
        bool state = key == "VICTORY_AUDIO" ? prior != disabled : prior == enabled;
        var check = Switch(label, state, value => SetValue(key, value ? enabled : disabled));
        check.ToolTip = hint;
        return Stack(check, Space(Small(hint), 0, 7));
    }

    Grid Sharpness()
    {
        string source = Get("VICTORY_SHARPEN", "0");
        _ = double.TryParse(source, NumberStyles.Float, CultureInfo.InvariantCulture, out double value);
        var label = Small(DecimalText(value, "0.##", ""));
        var slider = new Slider { Minimum = 0, Maximum = 3, Value = double.IsFinite(value) ? Math.Clamp(value, 0, 3) : 0,
            TickFrequency = 0.05, IsSnapToTickEnabled = true, SmallChange = 0.05, LargeChange = 0.25 };
        AutomationProperties.SetName(slider, "Nitidez");
        slider.ValueChanged += (_, args) =>
        {
            label.Text = DecimalText(args.NewValue, "0.##", "");
            SetValue("VICTORY_SHARPEN", args.NewValue.ToString("0.##", CultureInfo.InvariantCulture));
        };
        return Labeled("Nitidez", "Filtro CAS. Um ajuste ativo no arquivo técnico tem precedência.", Stack(slider, label));
    }
}
