namespace Crypton.PhishSim.Core;

public static class CliExitCodes
{
    public const int Ok = 0;
    public const int Error = 1;
}

public sealed class CliOptions
{
    public bool Help { get; set; }
    public bool Serve { get; set; }
    public string? Host { get; set; }
    public int? Port { get; set; }
}

public static class CliParser
{
    public const string Usage =
        "Crypton Phish Sim — yetkili iç farkındalık simülasyonu\n\n" +
        "Arayüz:   CryptonPhishSim.exe\n" +
        "Sunucu:   CryptonPhishSim.exe --serve [--host <ad>] [--port <no>]\n" +
        "            Yerleşik takip sunucusunu başlatır (piksel, bağlantı, sahte form, eğitim).\n" +
        "Yardım:   CryptonPhishSim.exe --help";

    /// <summary>Arayüz modu için null döner (argüman yok).</summary>
    public static CliOptions? Parse(string[] args)
    {
        if (args.Length == 0) return null;
        var o = new CliOptions();
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--help" or "-h" or "/?": o.Help = true; break;
                case "--serve": o.Serve = true; break;
                case "--host":
                    if (++i >= args.Length) throw new UserException("--host için değer gerekli.");
                    o.Host = args[i];
                    break;
                case "--port":
                    if (++i >= args.Length || !int.TryParse(args[i], out var p) || p is < 0 or > 65535)
                        throw new UserException("--port için 0-65535 arası geçerli bir değer gerekli.");
                    o.Port = p;
                    break;
                default: throw new UserException($"Bilinmeyen argüman: {args[i]}");
            }
        }
        if (!o.Serve && !o.Help) throw new UserException("Geçersiz kullanım. --help ile seçenekleri görün.");
        return o;
    }
}
