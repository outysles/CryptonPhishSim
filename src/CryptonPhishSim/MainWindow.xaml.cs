using System.Windows;
using Crypton.PhishSim.App.ViewModels;

namespace Crypton.PhishSim.App;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    // SMTP parolası güvenlik gereği PasswordBox'tan koda okunur; kaydetmeden hemen önce aktarılır (DPAPI ile şifrelenir).
    private void SaveSettings_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm && SmtpPasswordBox.Password.Length > 0)
            vm.SmtpPasswordPlain = SmtpPasswordBox.Password;
    }
}
