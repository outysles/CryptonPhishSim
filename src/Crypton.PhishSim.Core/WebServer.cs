using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Crypton.PhishSim.Core;

/// <summary>
/// Yerleşik hafif web sunucusu (Kestrel): takip pikseli, tıklama bağlantısı, sahte form ve eğitim sayfası.
/// Sahte formda girilen değerler OKUNUR ve ANINDA atılır; yalnızca jeton + zaman damgası kaydedilir.
/// </summary>
public sealed class PhishWebServer(CampaignService service)
{
    private WebApplication? _app;
    public string? BoundAddress { get; private set; }
    public bool IsRunning => _app != null;

    private Template? TemplateFor(Campaign c) =>
        service.Store.LoadTemplates().FirstOrDefault(t => t.Id == c.TemplateId)
        ?? BuiltInTemplates.All().FirstOrDefault(t => t.Id == c.TemplateId);

    public async Task<string> StartAsync(string host, int port, CancellationToken ct = default)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        var app = builder.Build();
        app.Urls.Add($"http://{host}:{port}");
        MapEndpoints(app);
        await app.StartAsync(ct);

        var addr = app.Urls.FirstOrDefault() ?? $"http://{host}:{port}";
        _app = app;
        BoundAddress = addr;
        return addr;
    }

    public async Task StopAsync()
    {
        if (_app == null) return;
        await _app.StopAsync();
        await _app.DisposeAsync();
        _app = null;
        BoundAddress = null;
    }

    public void MapEndpoints(WebApplication app)
    {
        var settings = service.Store.LoadSettings();

        app.MapGet("/", () => Results.Content(
            "Crypton Phish Sim — yerleşik farkındalık sunucusu çalışıyor.", "text/plain; charset=utf-8"));
        app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

        // Takip pikseli: açıldı olayı
        app.MapGet("/p/{file}", (string file) =>
        {
            var token = file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? file[..^4] : file;
            service.Record(token, EventKind.Acildi);
            return Results.Bytes(Pages.PixelPng, "image/png");
        });

        // Markalı başlık/logo görseli: yüklenmesi de "açıldı" sayılır
        app.MapGet("/img/{token}/{file}", (string token, string file) =>
        {
            service.Record(token, EventKind.Acildi);
            var res = service.Resolve(token);
            var tpl = res != null ? TemplateFor(res.Value.Campaign) : null;
            if (tpl != null && OperatingSystem.IsWindows())
            {
                var brand = string.IsNullOrWhiteSpace(tpl.FromName) ? (string.IsNullOrWhiteSpace(tpl.FakePageBrand) ? "Bildirim" : tpl.FakePageBrand) : tpl.FromName;
                try { return Results.Bytes(Pages.BrandBanner(brand, tpl.BrandColor), "image/png"); }
                catch { /* görsel üretilemezse piksele düş */ }
            }
            return Results.Bytes(Pages.PixelPng, "image/png");
        });

        // Tıklama bağlantısı: tıklandı olayı + sahte giriş formu
        app.MapGet("/c/{token}", (string token) =>
        {
            service.Record(token, EventKind.Tiklandi);
            var res = service.Resolve(token);
            var tpl = res != null ? TemplateFor(res.Value.Campaign) : null;
            tpl ??= new Template { FakePageBrand = "Kurumsal Giriş" };
            return Results.Content(Pages.FakeLogin(tpl, token, settings.BaseUrl), "text/html; charset=utf-8");
        });

        // Form gönderimi: girilen değerler atılır, yalnızca "veri girildi" olayı kaydedilir, eğitime yönlendirilir
        app.MapPost("/s/{token}", async (string token, HttpRequest request) =>
        {
            // Formu oku ama DEĞERLERİ KULLANMA/SAKLAMA — anında at.
            if (request.HasFormContentType) _ = await request.ReadFormAsync();
            service.HandleFormSubmit(token);
            return Results.Redirect(Links.Education(settings.BaseUrl, token));
        });

        // E-posta önizleme: bir alıcının alacağı tam HTML e-postayı tarayıcıda gösterir (takip kaydı yapmaz)
        app.MapGet("/preview/{token}", (string token, HttpRequest request) =>
        {
            var res = service.Resolve(token);
            if (res == null) return Results.NotFound();
            var tpl = TemplateFor(res.Value.Campaign) ?? new Template();
            var self = $"{request.Scheme}://{request.Host}";
            var msg = MailBuilder.Build(tpl, res.Value.Recipient, self);
            return Results.Content(msg.HtmlBody, "text/html; charset=utf-8");
        });

        // Eğitim sayfası
        app.MapGet("/e/{token}", (string token) =>
        {
            var res = service.Resolve(token);
            var tpl = res != null ? TemplateFor(res.Value.Campaign) : null;
            tpl ??= new Template();
            return Results.Content(Pages.Education(tpl, settings), "text/html; charset=utf-8");
        });
    }
}
