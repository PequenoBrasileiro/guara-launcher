using Microsoft.Win32;

namespace Guara;

sealed class InstallationFields
{
    readonly Window owner;
    readonly TextBox folder, executable;
    readonly TextBlock result = Small("");
    public FrameworkElement Content { get; }
    public GameInstallation? Installation { get; private set; }
    public event Action? Validated;

    public InstallationFields(Window owner, string initialFolder, string initialExe)
    {
        this.owner = owner;
        folder = Input(initialFolder, "Pasta do jogo");
        executable = Input(initialExe, "Executável alternativo");
        Content = Stack(
            Text("Pasta do jogo", bold: true),
            Space(Field(folder, Button("Selecionar pasta", BrowseFolder, "folder")), 5, 12),
            Text("Executável alternativo", bold: true),
            Space(Small("Se estiver em branco, o Guará procura " + GameInstallation.DefaultExecutable + " na pasta."), 3),
            Space(Field(executable, Button("Selecionar arquivo", BrowseFile)), 5),
            Space(result, 8));
        folder.TextChanged += (_, _) => Validate();
        executable.TextChanged += (_, _) => Validate();
        Validate();
    }

    static DockPanel Field(TextBox box, Button browse)
    {
        var row = new DockPanel { LastChildFill = true };
        browse.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(browse, Dock.Right);
        row.Children.Add(browse);
        row.Children.Add(box);
        return row;
    }

    public void SetPath(string path, string exe = "")
    {
        executable.Text = exe;
        folder.Text = path;
        Validate();
    }

    public void Validate()
    {
        var check = GameInstallation.Validate(folder.Text, executable.Text);
        Installation = check.Installation;
        result.Text = Installation is null ? check.Error : "Instalação válida · " + Path.GetFileName(Installation.Executable);
        result.Foreground = Paint(Installation is not null ? "Accent" : string.IsNullOrWhiteSpace(folder.Text) ? "Muted" : "Earth");
        Validated?.Invoke();
    }

    void BrowseFolder()
    {
        var dialog = new OpenFolderDialog { Title = "Selecione a pasta do jogo" };
        if (Directory.Exists(folder.Text)) dialog.InitialDirectory = folder.Text;
        if (dialog.ShowDialog(owner) == true) SetPath(dialog.FolderName);
    }

    void BrowseFile()
    {
        var dialog = new OpenFileDialog { Title = "Selecione o executável do jogo", Filter = "Executáveis (*.exe)|*.exe" };
        if (Directory.Exists(folder.Text)) dialog.InitialDirectory = folder.Text;
        if (dialog.ShowDialog(owner) == true) executable.Text = dialog.FileName;
    }
}
