using System.Runtime.InteropServices;
using System.Windows;
using Crypton.PhishSim.App.Mvvm;
using Crypton.PhishSim.App.Services;
using Crypton.PhishSim.App.ViewModels;
using Crypton.PhishSim.Core;

namespace Crypton.PhishSim.App;

public partial class App : Application
{
    private Mutex? _single;
    private MainViewModel? _vm;
    private bool _exiting;

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int pid);

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Length > 0)
        {
            Shutdown(RunCli(e.Args));
            return;
        }

        _single = new Mutex(true, @"Local\CryptonPhishSim.SingleInstance", out var first);
        if (!first)
        {
            MessageBox.Show("Crypton Phish Sim zaten çalışıyor.", "Crypton Phish Sim", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            Dialogs.Info("Hata", ErrorText(args.Exception), error: true);
        };
        AsyncCommand.ErrorHandler = ex => Dialogs.Info("Hata", ErrorText(ex), error: true);

        try
        {
            _vm = new MainViewModel(new CampaignService(new Store()));
            var w = new MainWindow { DataContext = _vm };
            MainWindow = w;
            w.Closing += OnClosing;
            SessionEnding += (_, _) => ExitApp();
            w.Show();
        }
        catch (Exception ex)
        {
            try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "phishsim-crash.log"), ex.ToString()); } catch { }
            throw;
        }
    }

    public static string ErrorText(Exception ex) => ex switch
    {
        UserException or NotAuthorizedException or DomainBlockedException => ex.Message,
        System.Net.Mail.SmtpException se => SmtpHint(se),
        UnauthorizedAccessException => "Dosyaya erişim reddedildi.",
        IOException io => "Dosya işlemi başarısız: " + io.Message,
        _ => "Beklenmeyen hata: " + ex.Message,
    };

    /// <summary>SMTP hatalarını Türkçe, eyleme dönük mesaja çevirir.</summary>
    private static string SmtpHint(System.Net.Mail.SmtpException se)
    {
        var raw = (se.InnerException?.Message ?? se.Message).ToLowerInvariant();
        if (raw.Contains("not authenticated") || raw.Contains("5.7.57") || raw.Contains("authentication required") || raw.Contains("must issue a starttls"))
            return "SMTP kimlik doğrulaması başarısız. Ayarlar > SMTP'de kullanıcı adı/parolayı girip 'Ayarları kaydet' deyin ve 'Kimlik doğrulama' ile 'STARTTLS' seçili olsun. Office 365/Exchange kullanıyorsanız ilgili posta kutusunda 'Authenticated SMTP (SMTP AUTH)' iznini açtırın; port genelde 587'dir.";
        if (raw.Contains("5.7.60") || raw.Contains("send as") || raw.Contains("not allowed") || raw.Contains("denied"))
            return "SMTP sunucusu bu 'Gönderen' adresiyle göndermeyi reddetti. Simülasyon için gönderen adresini, kimlik doğrulayan hesabın göndermesine izin verilen bir adresle değiştirin (veya sunucuda 'Send As' izni tanımlayın).";
        if (raw.Contains("timed out") || raw.Contains("timeout") || raw.Contains("no such host") || raw.Contains("unable to connect") || raw.Contains("connection"))
            return "SMTP sunucusuna bağlanılamadı. Sunucu adı/port ve TLS (STARTTLS/SSL) ayarlarını ve ağ erişimini kontrol edin.";
        return "E-posta gönderilemedi: " + se.Message;
    }

    /// <summary>Başsız mod: yerleşik takip sunucusunu başlatır (--serve).</summary>
    private static int RunCli(string[] args)
    {
        AttachConsole(-1);
        try
        {
            var o = CliParser.Parse(args)!;
            if (o.Help) { Console.WriteLine(CliParser.Usage); return CliExitCodes.Ok; }
            if (o.Serve)
            {
                var store = new Store();
                var settings = store.LoadSettings();
                var svc = new CampaignService(store);
                var server = new PhishWebServer(svc);
                var host = o.Host ?? settings.ListenHost;
                var port = o.Port ?? settings.ListenPort;
                using var cts = new CancellationTokenSource();
                Console.CancelKeyPress += (_, a) => { a.Cancel = true; cts.Cancel(); };
                var addr = server.StartAsync(host, port, cts.Token).GetAwaiter().GetResult();
                store.Audit("serve-start", "", $"{addr}");
                Console.WriteLine($"Crypton Phish Sim takip sunucusu çalışıyor: {addr}");
                Console.WriteLine("Durdurmak için Ctrl+C.");
                try { Task.Delay(Timeout.Infinite, cts.Token).GetAwaiter().GetResult(); } catch (OperationCanceledException) { }
                server.StopAsync().GetAwaiter().GetResult();
                store.Audit("serve-stop", "", addr);
                return CliExitCodes.Ok;
            }
            return CliExitCodes.Ok;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ErrorText(ex));
            return CliExitCodes.Error;
        }
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_exiting) return;
        e.Cancel = true;
        Dispatcher.BeginInvoke(ExitApp);
    }

    private void ExitApp()
    {
        if (_exiting) return;
        _exiting = true;
        try { _vm?.Shutdown(); } catch { }
        try { MainWindow?.Close(); } catch { }
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { _single?.ReleaseMutex(); } catch { }
        base.OnExit(e);
        Environment.Exit(e.ApplicationExitCode);
    }
}
