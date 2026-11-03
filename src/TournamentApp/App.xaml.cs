using System.Windows;

namespace TournamentApp;

/// <summary>Точка входа приложения. Регистрация не требуется (п. 5.1.35 ТЗ).</summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        mainWindow.Show();
    }
}
