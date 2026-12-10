namespace Guara;

static class Prompt
{
    public static void Inform(Window owner, string title, string detail) =>
        Show(owner, title, detail, ("OK", MessageBoxResult.OK), []);

    public static bool Confirm(Window owner, string title, string detail, string action) =>
        Show(owner, title, detail, ("Cancelar", MessageBoxResult.Cancel), [(action, MessageBoxResult.Yes)]) == MessageBoxResult.Yes;

    public static MessageBoxResult SaveBeforeClosing(Window owner) => Show(owner, "Salvar alterações?",
        "Há configurações pendentes nesta sessão.", ("Cancelar", MessageBoxResult.Cancel),
        [("Descartar", MessageBoxResult.No), ("Salvar e fechar", MessageBoxResult.Yes)]);

    static MessageBoxResult Show(Window owner, string title, string detail,
        (string Text, MessageBoxResult Result) cancel, (string Text, MessageBoxResult Result)[] extra)
    {
        var dialog = new Window
        {
            Owner = owner, Title = title, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = Math.Min(460, owner.ActualWidth - 24), ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.Height,
            WindowStyle = WindowStyle.None, ShowInTaskbar = false, Icon = owner.Icon, Background = Paint("Surface")
        };
        dialog.Style = (Style)dialog.FindResource(typeof(Window));
        MessageBoxResult result = cancel.Result;
        Button Action((string Title, MessageBoxResult Code) item, bool primary = false)
        {
            return Button(item.Title, () => { result = item.Code; dialog.DialogResult = true; }, primary: primary);
        }
        var dismiss = Action(cancel, extra.Length == 0);
        dismiss.IsCancel = true;
        dismiss.IsDefault = true;
        var footer = Actions([dismiss, .. extra.Select((entry, index) => (UIElement)Action(entry, index == extra.Length - 1))]);
        footer.HorizontalAlignment = HorizontalAlignment.Right;
        dialog.Content = Card(Stack(SectionTitle(title), Space(Text(detail, 14, "Muted"), 9), Space(footer, 19)), 19);
        dialog.Loaded += (_, _) => dismiss.Focus();
        dialog.ShowDialog();
        return result;
    }
}
