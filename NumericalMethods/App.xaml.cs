using System.Windows;
using SlauLab.Data;
using SlauLab.Data.GoogleAuth;

using SlauLab.App;
namespace NumericalMethods;

public partial class App : Application
{
    private readonly Lazy<GoogleAuthorization> google = new(GoogleAuthorization.ForCurrentUser);
    internal GoogleAuthorization Google => google.Value;

    private GoogleSheetsApi? sheets;
    internal GoogleSheetsApi Sheets => sheets ??= new GoogleSheetsApi(() => Google);

    protected override void OnStartup(StartupEventArgs e)
    {
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("ru-RU");
        base.OnStartup(e);
        if (e.Args is ["--google-auth-check" or "--google-auth-relogin" or "--google-auth-clear"])
            new GoogleAuthCheckWindow(e.Args[0]).Show();
        else
        {
            var window = new MainWindow();
            window.Show();
#if UI_CHECK
            if (e.Args is ["--ui-check", var folder]) window.CheckUi(folder);
#endif
        }
    }
}
