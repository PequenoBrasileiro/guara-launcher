global using System.IO;
global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using static Guara.Ui;

namespace Guara;

static class Program
{
    public const string Version = "0.3.0";

    [STAThread]
    static void Main(string[] args)
    {
        var app = CreateApplication();
        try
        {
#if DEBUG
            if (args is ["--verify", var evidence, var sandbox])
            {
                Verification.Run(evidence, sandbox);
                return;
            }
#endif
            using var mutex = new Mutex(true, @"Local\GuaraLauncher", out bool first);
            if (!first)
            {
                MessageBox.Show("O Guará já está aberto.", "Guará");
                return;
            }
            var store = new Store();
            store.Initialize();
            Settings settings = store.Load();
            if (!GameInstallation.IsValid(settings) && new SetupWizard(settings, store).ShowDialog() != true)
                return;
            using var runtime = new RuntimeSession(store);
            var window = new MainWindow(settings, store, runtime);
            window.Closed += (_, _) => app.Shutdown();
            app.Run(window);
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, "Guará", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    internal static Application CreateApplication()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/Guara;component/UI/Theme/Dark.xaml", UriKind.Relative)
        });
        return app;
    }
}
