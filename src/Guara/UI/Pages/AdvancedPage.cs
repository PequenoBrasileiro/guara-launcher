using System.Globalization;
using System.Windows.Input;

namespace Guara;

sealed partial class MainWindow
{
    static readonly RuntimeOption[] PolarisOptions =
    [
        new("VICTORY_LASTING_PIPEWAIT", "Espera por pipelines", Options.Polaris,
            "Controla a espera estendida por pipelines em placas que emulam mesh shaders.", Experimental: true),
        new("VICTORY_WINDOW_TAILS", "Tratamento das regiões finais", Options.Polaris,
            "Controla o tratamento de blocos finais no caminho de memória usado por placas RX 580.", Experimental: true)
    ];

    FrameworkElement AdvancedPage()
    {
        var page = Page();
        page.Children.Add(PageTitle("Avançado"));
        page.Children.Add(Space(Text("Edite os parâmetros técnicos do Victory. Ajustes experimentais podem afetar a estabilidade.", color: "Muted"), 3, 13));
        var openSkip = Button("Abrir skip.txt", () => Perform(() => FileActions.Open(store.Skip)));
        openSkip.IsEnabled = !runtime.Busy;
        var tools = Actions(
            Button("Importar perfil", () => Perform(ImportProfile)),
            Button("Exportar perfil", () => Perform(ExportProfile)),
            openSkip);
        page.Children.Add(tools);

        var filters = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 8, 0, 12) };
        var search = Input("", "Pesquisar variáveis");
        search.Tag = "Pesquisar nome, identificador ou descrição";
        search.Margin = new Thickness(8, 0, 0, 0);
        var sections = Stack();
        string category = "Todas";
        bool configured = false, experimental = false;
        var categories = Select("Categoria", new[] { category }.Concat(Options.Categories).Select(name => new Choice(name, name)),
            category, value => { category = value; Refresh(); });
        categories.Width = 172;
        DockPanel.SetDock(categories, Dock.Left);
        filters.Children.Add(categories);
        filters.Children.Add(search);

        var configuredBox = Switch("Só configuradas", false, value => { configured = value; Refresh(); });
        var experimentalBox = Switch("Só experimentais", false, value => { experimental = value; Refresh(); });
        page.Children.Add(filters);
        page.Children.Add(Actions(configuredBox, experimentalBox));
        page.Children.Add(Space(sections, 4));

        var newKey = Input("", "Identificador da variável");
        newKey.ToolTip = "Formato VICTORY_NOME_DA_OPÇÃO.";
        var newValue = Input("", "Valor da variável");
        var add = Button("Adicionar variável", () => Perform(() =>
        {
            if (!AllowEditing()) return;
            string key = newKey.Text.Trim().ToUpperInvariant(), value = newValue.Text.Trim();
            Store.ValidateOption(key, value);
            if (value.Length == 0) throw new FormatException("Informe o valor da variável.");
            if (settings.Env.ContainsKey(key)) throw new InvalidOperationException("A variável já existe. Edite o valor na categoria correspondente.");
            SetValue(key, value);
            newKey.Clear();
            newValue.Clear();
            Refresh();
        }), primary: true);
        add.HorizontalAlignment = HorizontalAlignment.Left;
        var custom = Stack(
            Labeled("Identificador técnico", "Use uma variável documentada pelo runtime.", newKey),
            Labeled("Valor", "Uma linha por variável. Variáveis internas são gerenciadas pelo Guará.", newValue), add);
        custom.IsEnabled = !runtime.Busy;
        page.Children.Add(Space(Fold("Variável personalizada", Card(custom)), 7));
        search.TextChanged += (_, _) => Refresh();
        Refresh();
        return Scroll(page);

        void Refresh()
        {
            sections.Children.Clear();
            RuntimeOption[] choices = [.. Options.Catalog, .. PolarisOptions];
            var known = choices.Select(item => item.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var options = choices.Concat(settings.Env.Keys.Where(key => !known.Contains(key)).Select(key =>
                new RuntimeOption(key, "Variável personalizada", Options.Other, "Parâmetro adicionado à configuração pelo usuário.")));
            var query = search.Text.Trim();
            foreach (string group in Options.Categories)
            {
                if (category != "Todas" && group != category) continue;
                var matches = options.Where(option => option.Category == group &&
                    (!configured || settings.Env.ContainsKey(option.Key)) &&
                    (!experimental || option.Experimental) &&
                    (query.Length == 0 || CultureInfo.CurrentCulture.CompareInfo.IndexOf(
                        option.Name + " " + option.Key + " " + option.Description, query,
                        CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0))
                    .OrderBy(option => option.Name).ToArray();
                if (matches.Length == 0) continue;

                var rows = Stack();
                for (int i = 0; i < matches.Length; i++)
                {
                    if (i > 0) rows.Children.Add(Space(Divider(), 8, 8));
                    rows.Children.Add(AdvancedRow(matches[i]));
                }
                rows.IsEnabled = !runtime.Busy;
                sections.Children.Add(Space(Fold($"{group}  ·  {matches.Length}", Card(rows),
                    category != "Todas" || query.Length > 0), 0, 7));
            }

            if (sections.Children.Count == 0) sections.Children.Add(Card(Small("Nenhuma opção corresponde aos filtros.")));
        }
    }

    FrameworkElement AdvancedRow(RuntimeOption option)
    {
        string current = Get(option.Key);
        string? package = defaults.Env.GetValueOrDefault(option.Key);
        string? fallback = package ?? option.Default;
        var title = Text(option.Name + (option.Experimental ? "  ·  Experimental" : ""), 14, option.Experimental ? "Earth" : "Text", true);
        var origin = package is not null ? $"Padrão do pacote: {package}" :
            option.Default is not null ? $"Padrão do runtime: {option.Default}" : "Padrão do runtime não confirmado";
        var details = Stack(title, Space(Small(option.Key, "Accent"), 2), Space(Small(option.Description), 3), Space(Small(origin), 2));
        details.Margin = new Thickness(0, 0, 16, 4);
        var value = Input(current, option.Key);
        var feedback = Small(current.Length == 0 ? "Automático" : "Valor atual");
        void Validate()
        {
            try
            {
                string next = value.Text.Trim();
                Store.ValidateOption(option.Key, next);
                SetValue(option.Key, next);
                feedback.Text = next.Length == 0 ? "Automático" : "Valor atual";
                feedback.Foreground = Paint("Muted");
            }
            catch (FormatException error)
            {
                feedback.Text = error.Message;
                feedback.Foreground = Paint("Earth");
                value.Text = Get(option.Key);
                Announce(error.Message, "Earth");
            }
        }

        value.TextChanged += (_, _) =>
        {
            string currentValue = value.Text.Trim();
            try { Store.ValidateOption(option.Key, currentValue); }
            catch (FormatException)
            {
                feedback.Text = "Valor inválido";
                feedback.Foreground = Paint("Earth");
                return;
            }
            SetValue(option.Key, currentValue);
            feedback.Text = currentValue.Length == 0 ? "Automático" : "Valor atual";
            feedback.Foreground = Paint("Muted");
        };
        value.LostKeyboardFocus += (_, _) => { if (value.Text.Trim() != Get(option.Key)) Validate(); };
        value.KeyDown += (_, args) =>
        {
            if (args.Key != Key.Enter) return;
            Validate();
            args.Handled = true;
        };
        var reset = Button("Restaurar", () =>
        {
            string restored = fallback ?? "";
            SetValue(option.Key, restored);
            value.Text = restored;
            feedback.Text = restored.Length == 0 ? "Automático" : "Valor restaurado";
            feedback.Foreground = Paint("Muted");
        });
        reset.MinHeight = 29;
        var actions = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(reset, Dock.Right);
        reset.Margin = new Thickness(6, 0, 0, 0);
        actions.Children.Add(reset);
        actions.Children.Add(value);
        var row = new Grid();
        row.ColumnDefinitions.Add(new() { Width = new GridLength(3, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new() { Width = new GridLength(2, GridUnitType.Star) });
        Add(row, details, 0, 0);
        Add(row, Stack(actions, Space(feedback, 3)), 1, 0);
        return row;
    }

    void ImportProfile()
    {
        if (!AllowEditing()) return;
        var file = new Microsoft.Win32.OpenFileDialog { Title = "Importar perfil personalizado", Filter = "Perfis JSON (*.json)|*.json" };
        if (file.ShowDialog(this) != true) return;
        var imported = Store.ReadProfile(file.FileName);
        settings.Env = imported.Env;
        settings.Console = imported.Console;
        settings.FpsCap = imported.FpsCap;
        settings.GraphicsProfile = Profiles.Custom;
        Changed();
        Navigate("advanced", animate: false);
        Announce("Perfil importado. Salve para aplicar.", "Accent");
    }

    void ExportProfile()
    {
        var file = new Microsoft.Win32.SaveFileDialog { Title = "Exportar perfil personalizado",
            FileName = "guara-perfil.json", Filter = "Perfis JSON (*.json)|*.json", AddExtension = true };
        if (file.ShowDialog(this) != true) return;
        Store.Export(file.FileName, new Store.ProfileFile(settings.Env, settings.Console, settings.FpsCap));
        Announce("Perfil exportado.", "Accent");
    }
}
