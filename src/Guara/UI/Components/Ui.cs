using System.Globalization;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Shapes = System.Windows.Shapes;

namespace Guara;

static class Ui
{
    public static Brush Paint(string key) => (Brush)Application.Current.FindResource(key);
    public static Style StyleOf(string key) => (Style)Application.Current.FindResource(key);

    public static TextBlock Text(string value, double size = 13, string color = "Text", bool bold = false) =>
        new() { Text = value, FontSize = size, Foreground = Paint(color),
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };

    public static TextBlock Small(string text, string color = "Muted") => Text(text, 12, color);
    public static TextBlock SectionTitle(string text) => Text(text, 20, bold: true);
    public static TextBlock PageTitle(string text) => Text(text, 34, bold: true);
    public static TextBlock Eyebrow(string text, string color = "Accent") => Text(text, 11, color, bold: true);

    public static T Space<T>(T control, double top, double bottom = 0) where T : FrameworkElement
    {
        control.Margin = new Thickness(0, top, 0, bottom);
        return control;
    }

    public static StackPanel Stack(params UIElement[] children)
    {
        var panel = new StackPanel();
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }

    public static WrapPanel Actions(params UIElement[] children)
    {
        var panel = new WrapPanel();
        foreach (var child in children)
        {
            if (child is FrameworkElement item) item.Margin = new Thickness(0, 0, 8, 6);
            panel.Children.Add(child);
        }
        return panel;
    }

    public static Grid GridOf(int columns, params FrameworkElement[] items)
    {
        var grid = new Grid();
        for (int i = 0; i < columns; i++) grid.ColumnDefinitions.Add(new());
        for (int i = 0; i < items.Length; i++)
        {
            if (i % columns == 0) grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
            var item = items[i];
            item.Margin = new Thickness(0, 0, i % columns == columns - 1 ? 0 : 10, 10);
            Grid.SetColumn(item, i % columns);
            Grid.SetRow(item, i / columns);
            grid.Children.Add(item);
        }
        return grid;
    }

    public static Border Card(UIElement content, double padding = 16, string fill = "Surface") =>
        new() { Background = Paint(fill), BorderBrush = Paint("Border"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(padding), Child = content };

    public static Border Divider() => new() { Height = 1, Background = Paint("Border") };
    public static ScrollViewer Scroll(UIElement child) =>
        new() { Content = child, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, PanningMode = PanningMode.VerticalOnly };

    public static StackPanel Page()
    {
        var panel = Stack();
        panel.Margin = new Thickness(32, 22, 28, 22);
        panel.MaxWidth = 1500;
        return panel;
    }

    public static Button Button(string label, Action action, string? glyph = null, bool primary = false)
    {
        var button = new Button
        {
            Style = StyleOf(primary ? "Primary" : "Action"),
            Content = glyph is null ? label : IconText(glyph, label, primary ? "Background" : "Text"),
            ToolTip = label
        };
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => action();
        return button;
    }

    public static TextBox Input(string text, string name)
    {
        var box = new TextBox { Text = text };
        AutomationProperties.SetName(box, name);
        return box;
    }

    public static ComboBox Select(string name, IEnumerable<Choice> values, string selected, Action<string> changed)
    {
        var box = new ComboBox();
        AutomationProperties.SetName(box, name);
        foreach (var value in values) box.Items.Add(new ComboBoxItem { Content = value.Label, Tag = value.Key });
        var items = box.Items.Cast<ComboBoxItem>();
        box.SelectedItem = items.FirstOrDefault(item => string.Equals((string)item.Tag, selected, StringComparison.Ordinal));
        if (box.SelectedItem is null)
        {
            var previous = new ComboBoxItem { Content = selected, Tag = selected };
            box.Items.Add(previous);
            box.SelectedItem = previous;
        }
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedItem is ComboBoxItem item) changed((string)item.Tag);
        };
        return box;
    }

    public static CheckBox Switch(string label, bool enabled, Action<bool> changed)
    {
        var check = new CheckBox { Content = label, Style = StyleOf("Switch"), IsChecked = enabled };
        check.Checked += (_, _) => changed(true);
        check.Unchecked += (_, _) => changed(false);
        return check;
    }

    public static Grid Labeled(string title, string description, FrameworkElement control)
    {
        var grid = new Grid { Margin = new Thickness(0, 9, 0, 9) };
        grid.ColumnDefinitions.Add(new() { Width = new GridLength(3, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new() { Width = new GridLength(2, GridUnitType.Star) });
        var words = Stack(Text(title, bold: true), Space(Small(description), 3));
        words.Margin = new Thickness(0, 0, 12, 0);
        words.VerticalAlignment = VerticalAlignment.Center;
        control.VerticalAlignment = VerticalAlignment.Center;
        control.ToolTip ??= description;
        Grid.SetColumn(control, 1);
        grid.Children.Add(words);
        grid.Children.Add(control);
        return grid;
    }

    public static FrameworkElement Fold(string title, UIElement contents, bool open = false)
    {
        var label = IconText(open ? "down" : "chevron", title, "Text");
        var button = Button(title, () =>
        {
            contents.Visibility = contents.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            label.Children.RemoveAt(0);
            label.Children.Insert(0, Glyph(contents.Visibility == Visibility.Visible ? "down" : "chevron", 16, "Text"));
        });
        button.HorizontalContentAlignment = HorizontalAlignment.Left;
        button.Content = label;
        button.MinHeight = 40;
        contents.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        return Stack(button, contents);
    }

    public static Border Badge(string label, string color)
    {
        var dot = new Shapes.Ellipse { Fill = Paint(color), Width = 6, Height = 6, Margin = new Thickness(0, 0, 7, 0),
            VerticalAlignment = VerticalAlignment.Center };
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(dot);
        row.Children.Add(Text(label, 11, color, bold: true));
        return new Border { Child = row, Background = Paint("Card"), CornerRadius = new CornerRadius(12),
            BorderBrush = Paint("Border"), BorderThickness = new Thickness(1), Padding = new Thickness(9, 4, 9, 4),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
    }

    public static StackPanel IconText(string icon, string text, string color)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(Glyph(icon, 16, color));
        var caption = Text(text, 13, color, bold: true);
        caption.Margin = new Thickness(8, 0, 0, 0);
        row.Children.Add(caption);
        return row;
    }

    public static FrameworkElement Glyph(string name, double size = 18, string color = "Muted")
    {
        string data = name switch
        {
            "home" => "M2,11 L12,3 22,11 M5,10 V21 H10 V15 H14 V21 H19 V10",
            "graphics" => "M3,5 H21 V17 H3 Z M8,21 H16 M12,17 V21",
            "advanced" => "M3,6 H21 M3,12 H21 M3,18 H21 M8,3 V9 M16,9 V15 M11,15 V21",
            "diagnostics" => "M3,12 H7 L10,5 14,19 17,12 H21",
            "settings" => "M10,3 H14 L15,6 18,7 21,9 19,12 21,15 18,17 15,18 14,21 H10 L9,18 6,17 3,15 5,12 3,9 6,7 9,6 Z M15,12 A3,3 0 1 1 9,12 A3,3 0 1 1 15,12",
            "play" => "M7,4 L20,12 7,20 Z",
            "stop" => "M6,6 H18 V18 H6 Z",
            "save" => "M4,4 H17 L20,7 V20 H4 Z M8,4 V9 H16 V4 M8,20 V14 H16 V20",
            "speed" => "M14,2 L5,13 H11 L10,22 19,10 H13 Z",
            "balance" => "M4,7 H20 M12,4 V20 M8,20 H16 M6,7 L3,14 H9 Z M18,7 L15,14 H21 Z",
            "quality" => "M3,8 L7,3 H17 L21,8 12,21 Z M3,8 H21 M9,8 L12,21 15,8",
            "chip" => "M6,6 H18 V18 H6 Z M9,9 H15 V15 H9 Z M9,2 V6 M15,2 V6 M9,18 V22 M15,18 V22 M2,9 H6 M2,15 H6 M18,9 H22 M18,15 H22",
            "folder" => "M3,5 H9 L12,8 H21 V20 H3 Z",
            "clock" => "M21,12 A9,9 0 1 1 3,12 A9,9 0 1 1 21,12 M12,7 V12 L16,14",
            "chevron" => "M9,5 L16,12 9,19",
            "down" => "M5,9 L12,16 19,9",
            "arrow" => "M4,12 H20 M14,6 L20,12 14,18",
            "check" => "M4,12 L9,17 20,6",
            "minimize" => "M5,15 H19",
            "maximize" => "M6,6 H18 V18 H6 Z",
            "restore" => "M8,8 H18 V18 H8 Z M15,8 V5 H5 V15 H8",
            "close" => "M6,6 L18,18 M18,6 L6,18",
            _ => throw new ArgumentException("Ícone desconhecido.", nameof(name))
        };
        var path = new Shapes.Path { Data = Geometry.Parse(data), Stroke = Paint(color), StrokeThickness = 1.65,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(path);
        return new Viewbox { Width = size, Height = size, Child = canvas, VerticalAlignment = VerticalAlignment.Center };
    }

    public static FrameworkElement Logo(double size)
    {
        var canvas = new Canvas { Width = 64, Height = 64 };
        (string Color, string Path)[] marks =
        [
            ("Earth", "M8,6 25,19 32,16 39,19 56,6 54,31 48,44 32,57 16,44 10,31 Z"),
            ("Background", "M13,14 22,23 15,27 Z M51,14 42,23 49,27 Z"),
            ("Text", "M16,32 27,38 32,48 37,38 48,32 43,44 32,54 21,44 Z"),
            ("Background", "M18,30 26,32 27,36 21,34 Z M46,30 38,32 37,36 43,34 Z M27,44 37,44 32,49 Z")
        ];
        foreach (var mark in marks)
            canvas.Children.Add(new Shapes.Path { Data = Geometry.Parse(mark.Path), Fill = Paint(mark.Color) });
        return new Viewbox { Width = size, Height = size, Child = canvas };
    }

    public static BitmapImage Asset(string file) =>
        new(new Uri("pack://application:,,,/Guara;component/Assets/" + file, UriKind.Absolute));

    public static string DecimalText(double? number, string format, string suffix) =>
        number is double value ? value.ToString(format, CultureInfo.GetCultureInfo("pt-BR")) + suffix : "—";
}

sealed record Choice(string Key, string Label);
