using System.Net.Http;
using Crypton.PhishSim.Core;

namespace Crypton.PhishSim.Tests;

// ----- Yardımcılar -----
file static class Synth
{
    public static Recipient R(string name, string email, string company, string dept = "")
        => new() { Name = name, Email = email, Company = company, Department = dept, Token = Tokens.New() };

    public static AppSettings Settings(params string[] domains)
        => new() { CompanyDomains = domains.ToList(), BaseUrl = "https://sim.sirket.local" };
}

public class TokenTests
{
    [Fact]
    public void New_IsUrlSafe_AndUnique()
    {
        var set = new HashSet<string>();
        for (var i = 0; i < 1000; i++)
        {
            var t = Tokens.New();
            Assert.True(Tokens.IsValid(t));
            Assert.True(set.Add(t), "jetonlar benzersiz olmalı");
            Assert.DoesNotContain('+', t);
            Assert.DoesNotContain('/', t);
            Assert.DoesNotContain('=', t);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("kısa")]
    [InlineData("has space in it has space")]
    [InlineData("contains!invalid@chars#here")]
    public void IsValid_RejectsBad(string t) => Assert.False(Tokens.IsValid(t));
}

public class DomainAllowlistTests
{
    private readonly AppSettings _s = Synth.Settings("sirket.local", "orion.local");

    [Theory]
    [InlineData("ali@sirket.local", RecipientClass.Kurumsal)]
    [InlineData("ayse@alt.sirket.local", RecipientClass.Kurumsal)]
    [InlineData("v@orion.local", RecipientClass.Kurumsal)]
    [InlineData("biri@gmail.com", RecipientClass.Ucretsiz)]
    [InlineData("x@hotmail.com", RecipientClass.Ucretsiz)]
    [InlineData("partner@baskafirma.com", RecipientClass.Disaridan)]
    [InlineData("bozuk-adres", RecipientClass.Gecersiz)]
    [InlineData("@sirket.local", RecipientClass.Gecersiz)]
    public void Classify(string email, RecipientClass expected)
        => Assert.Equal(expected, DomainRules.Classify(email, _s.CompanyDomains));

    [Fact]
    public void Allowlist_BlocksExternalAndFreemail()
    {
        Assert.True(DomainRules.IsAllowed("ali@sirket.local", _s));
        Assert.False(DomainRules.IsAllowed("biri@gmail.com", _s));
        Assert.False(DomainRules.IsAllowed("partner@baskafirma.com", _s));
        Assert.Contains("engellendi", DomainRules.BlockReason("biri@gmail.com", _s));
    }

    [Fact]
    public void Allowlist_Disabled_StillBlocksInvalid()
    {
        _s.EnforceDomainAllowlist = false;
        Assert.True(DomainRules.IsAllowed("partner@baskafirma.com", _s));
        Assert.False(DomainRules.IsAllowed("bozuk", _s));
    }
}

public class CsvTests
{
    [Fact]
    public void Import_WithHeaders_MapsCompanyAndDept()
    {
        var csv = "Ad Soyad,E-posta,Şirket,Departman\nAli Veli,ali@sirket.local,Orion,Satış\n\"Ayşe, Y\",ayse@sirket.local,Denge,BT\n";
        var list = CsvImport.Parse(csv);
        Assert.Equal(2, list.Count);
        Assert.Equal("Orion", list[0].Company);
        Assert.Equal("Satış", list[0].Department);
        Assert.Equal("Ayşe, Y", list[1].Name); // gömülü virgül
        Assert.Equal("Denge", list[1].Company);
    }

    [Fact]
    public void Import_NoHeader_UsesPositionalOrder()
    {
        var list = CsvImport.Parse("Ali Veli,ali@sirket.local,Orion,Satış");
        Assert.Single(list);
        Assert.Equal("ali@sirket.local", list[0].Email);
        Assert.Equal("Orion", list[0].Company);
    }

    [Theory]
    [InlineData("=cmd|' /C calc'!A0", "\"'=cmd|' /C calc'!A0\"")]
    [InlineData("+1", "\"'+1\"")]
    [InlineData("-1", "\"'-1\"")]
    [InlineData("@SUM(A1)", "\"'@SUM(A1)\"")]
    [InlineData("a\"b", "\"a\"\"b\"")]
    [InlineData("normal", "\"normal\"")]
    [InlineData(null, "\"\"")]
    public void Export_InjectionSafe(string? input, string expected) => Assert.Equal(expected, CsvSafe.Field(input));
}

public class MailBuilderTests
{
    [Fact]
    public void Build_MergesName_And_UniquePerRecipientToken()
    {
        var t = new Template { Subject = "Merhaba {{ad}}", HtmlBody = "<a href=\"{{link}}\">tıkla</a>", FromName = "BT", FromAddress = "x@y.com" };
        var r1 = Synth.R("Ali Veli", "ali@sirket.local", "Orion");
        var r2 = Synth.R("Ayşe", "ayse@sirket.local", "Denge");
        var m1 = MailBuilder.Build(t, r1, "https://sim.local");
        var m2 = MailBuilder.Build(t, r2, "https://sim.local");

        Assert.Equal("Merhaba Ali Veli", m1.Subject);
        Assert.Contains(Links.Click("https://sim.local", r1.Token), m1.HtmlBody);
        Assert.Contains(Links.Pixel("https://sim.local", r1.Token), m1.HtmlBody); // piksel otomatik eklenir
        Assert.NotEqual(r1.Token, r2.Token);
        Assert.DoesNotContain(r2.Token, m1.HtmlBody); // jetonlar birbirine karışmaz
    }

    [Fact]
    public void Build_EmptyName_UsesFallback()
    {
        var t = new Template { Subject = "s", HtmlBody = "{{ad}}", FromAddress = "a@b.c" };
        var m = MailBuilder.Build(t, new Recipient { Email = "x@sirket.local", Token = Tokens.New() }, "http://h");
        Assert.Contains("Değerli kullanıcı", m.HtmlBody);
    }
}

public class MetricsTests
{
    // 3 şirketli sentetik kampanya
    private static Campaign MultiCompany()
    {
        var c = new Campaign { Name = "Test Kampanya", TemplateId = "tpl-m365" };
        void Add(string company, string dept, int count, int opened, int clicked, int data)
        {
            for (var i = 0; i < count; i++)
            {
                var r = Synth.R($"{company}-{dept}-{i}", $"{company}{dept}{i}@sirket.local", company, dept);
                c.Recipients.Add(r);
                var baseT = DateTime.UtcNow.AddHours(-2);
                c.Events.Add(new TrackEvent { Token = r.Token, Kind = EventKind.Gonderildi, Utc = baseT });
                if (i < opened) c.Events.Add(new TrackEvent { Token = r.Token, Kind = EventKind.Acildi, Utc = baseT.AddMinutes(5) });
                if (i < clicked) c.Events.Add(new TrackEvent { Token = r.Token, Kind = EventKind.Tiklandi, Utc = baseT.AddMinutes(10) });
                if (i < data) c.Events.Add(new TrackEvent { Token = r.Token, Kind = EventKind.VeriGirildi, Utc = baseT.AddMinutes(12) });
            }
        }
        Add("Orion", "Satış", 100, 80, 50, 40);
        Add("Orion", "BT", 20, 5, 2, 0);
        Add("Denge", "Finans", 50, 40, 30, 25);
        Add("Atlas", "İK", 30, 10, 3, 1);
        return c;
    }

    [Fact]
    public void Funnel_Overall_CountsAndPercentages()
    {
        var m = CampaignMetrics.Compute(MultiCompany());
        Assert.Equal(200, m.Total);
        Assert.Equal(200, m.Sent);
        Assert.Equal(135, m.Opened);
        Assert.Equal(85, m.Clicked);
        Assert.Equal(66, m.DataEntered);
        Assert.Equal(42.5, m.ClickRate, 1);
        Assert.Equal(33.0, m.DataRate, 1);
    }

    [Fact]
    public void PerCompany_Funnel_And_Percentages()
    {
        var m = CampaignMetrics.Compute(MultiCompany());
        var orion = m.Companies.Single(x => x.Company == "Orion");
        Assert.Equal(120, orion.Total);
        Assert.Equal(52, orion.Clicked);     // 50 + 2
        Assert.Equal(40, orion.DataEntered);  // 40 + 0
        Assert.Equal(85, orion.Opened);       // 80 + 5
        Assert.Equal(100.0 * 52 / 120, orion.ClickRate, 1);

        var denge = m.Companies.Single(x => x.Company == "Denge");
        Assert.Equal(60.0, denge.ClickRate, 1); // 30/50
        Assert.Equal(50.0, denge.DataRate, 1);  // 25/50

        // Şirket içinde departman kırılımı korunur
        Assert.Equal(2, orion.Departments.Count);
        Assert.Equal(50, orion.Departments.Single(d => d.Department == "Satış").Clicked);
    }

    [Fact]
    public void PerDepartment_Overall()
    {
        var m = CampaignMetrics.Compute(MultiCompany());
        Assert.Equal(4, m.Departments.Count);
        Assert.Equal(50, m.Departments.Single(d => d.Department == "Satış").Clicked);
    }

    [Fact]
    public void TimeToClick_Computed()
    {
        var m = CampaignMetrics.Compute(MultiCompany());
        Assert.NotNull(m.AvgTimeToClick);
        Assert.Equal(10, m.AvgTimeToClick!.Value.TotalMinutes, 0);
    }

    [Fact]
    public void ClickedAndDataEntered_Lists_IdentityFromToken()
    {
        var c = MultiCompany();
        var m = CampaignMetrics.Compute(c);
        var clicked = m.With(EventKind.Tiklandi);
        var data = m.With(EventKind.VeriGirildi);
        Assert.Equal(85, clicked.Count);
        Assert.Equal(66, data.Count);
        // Kimlikler içe aktarılan listeden (jeton eşlemesi) gelir
        Assert.All(clicked, r => Assert.False(string.IsNullOrEmpty(r.Recipient.Email)));
        Assert.All(data, r => Assert.Contains(r.Recipient.Company, new[] { "Orion", "Denge", "Atlas" }));

        // Şirket filtresi
        var orionData = m.With(EventKind.VeriGirildi, "Orion");
        Assert.Equal(40, orionData.Count);
        Assert.All(orionData, r => Assert.Equal("Orion", r.Recipient.Company));
    }

    [Fact]
    public void RecipientListCsv_InjectionSafe_WithIdentities()
    {
        var c = new Campaign { Name = "X" };
        var r = Synth.R("=Zararlı", "ali@sirket.local", "Orion", "Satış");
        c.Recipients.Add(r);
        c.Events.Add(new TrackEvent { Token = r.Token, Kind = EventKind.VeriGirildi, Utc = DateTime.UtcNow });
        var m = CampaignMetrics.Compute(c);
        var csv = RecipientListCsv.Export(m.With(EventKind.VeriGirildi), EventKind.VeriGirildi);
        Assert.Contains("ali@sirket.local", csv);
        Assert.Contains("\"'=Zararlı\"", csv); // formül enjeksiyonu nötrlendi
    }

    [Fact]
    public void RepeatOffenders_AcrossCampaigns()
    {
        Campaign One(string id, bool aliData, bool veliClick)
        {
            var c = new Campaign { Id = id, Name = "K" + id };
            var ali = Synth.R("Ali", "ali@sirket.local", "Orion");
            var veli = Synth.R("Veli", "veli@sirket.local", "Denge");
            c.Recipients.AddRange([ali, veli]);
            c.Events.Add(new TrackEvent { Token = ali.Token, Kind = EventKind.Tiklandi });
            if (aliData) c.Events.Add(new TrackEvent { Token = ali.Token, Kind = EventKind.VeriGirildi });
            if (veliClick) c.Events.Add(new TrackEvent { Token = veli.Token, Kind = EventKind.Tiklandi });
            return c;
        }
        var offenders = RepeatOffenders.Across([One("a1b2", true, true), One("c3d4", false, true)]);
        // Ali: 1 kampanyada veri girdi -> listede; Veli: 2 kampanyada tıkladı -> listede
        Assert.Contains(offenders, o => o.Email == "ali@sirket.local" && o.CampaignsDataEntered == 1);
        Assert.Contains(offenders, o => o.Email == "veli@sirket.local" && o.CampaignsClicked == 2);
    }
}

public class CampaignServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cps-test-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private (CampaignService Svc, Campaign C, Recipient R) Setup()
    {
        var store = new Store(_dir);
        var svc = new CampaignService(store);
        var r = Synth.R("Ali Veli", "ali@sirket.local", "Orion", "Satış");
        var c = new Campaign { Id = "camp0001", Name = "Kampanya", TemplateId = "tpl-m365", Recipients = [r] };
        svc.Upsert(c);
        return (svc, c, r);
    }

    [Fact]
    public void Record_Idempotent_FirstOccurrenceWins()
    {
        var (svc, c, r) = Setup();
        Assert.True(svc.Record(r.Token, EventKind.Acildi));
        Assert.False(svc.Record(r.Token, EventKind.Acildi)); // tekrar sayılmaz
        var m = CampaignMetrics.Compute(svc.Get(c.Id)!);
        Assert.Equal(1, m.Opened);
    }

    [Fact]
    public void Record_UnknownToken_Ignored()
        => Assert.False(Setup().Svc.Record("bu-jeton-gecersizdir-xx", EventKind.Tiklandi));

    [Fact]
    public void FormSubmit_DoesNotRetainTypedValues()
    {
        var (svc, c, r) = Setup();
        // Kullanıcı sahte forma gerçekçi (ama uydurma) değerler girer
        const string secret = "CokGizliParola!123";
        var result = svc.HandleFormSubmit(r.Token);

        // 1) Dönen sonuçta parola/ad/e-posta ALANI YOK — yalnızca jeton + zaman
        Assert.Equal(r.Token, result.Token);
        Assert.DoesNotContain(result.GetType().GetProperties(), p =>
            p.Name.Contains("Password", StringComparison.OrdinalIgnoreCase) ||
            p.Name.Contains("Parola", StringComparison.OrdinalIgnoreCase));

        // 2) Diske yazılan kampanya dosyasında girilen parola HİÇBİR yerde geçmez
        var raw = File.ReadAllText(Path.Combine(_dir, "campaigns", c.Id + ".json"));
        Assert.DoesNotContain(secret, raw);

        // 3) Olay yine de kaydedildi (veri girildi) — kimlik jetondan gelir
        var m = CampaignMetrics.Compute(svc.Get(c.Id)!);
        Assert.Equal(1, m.DataEntered);
        Assert.Equal("ali@sirket.local", m.With(EventKind.VeriGirildi).Single().Recipient.Email);
    }
}

public class SenderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "snd-test-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private CampaignService NewSvc() => new(new Store(_dir));

    [Fact]
    public async Task AuthorizationGate_BlocksWithoutRecord()
    {
        var svc = NewSvc();
        var settings = Synth.Settings("sirket.local");
        var tpl = BuiltInTemplates.All()[0];
        var c = new Campaign { Id = "campgate1", Name = "K", TemplateId = tpl.Id, Recipients = [Synth.R("A", "a@sirket.local", "Orion")] };
        svc.Upsert(c);
        var sender = new CampaignSender(svc, settings, new FakeMailSender());
        await Assert.ThrowsAsync<NotAuthorizedException>(() => sender.SendCampaignAsync(c, tpl, null, default));

        // Yetki kaydı eklenince gönderebilir
        c.Authorization = new Authorization { Approver = "CISO", Scope = "Tüm holding" };
        svc.Upsert(c);
        var res = await sender.SendCampaignAsync(c, tpl, null, default);
        Assert.Single(res);
        Assert.True(res[0].Ok);
    }

    [Fact]
    public async Task Send_BlocksExternalDomains_AndRecordsSentForAllowed()
    {
        var svc = NewSvc();
        var settings = Synth.Settings("sirket.local");
        var tpl = BuiltInTemplates.All()[0];
        var fake = new FakeMailSender();
        var c = new Campaign
        {
            Id = "campsend1", Name = "K", TemplateId = tpl.Id,
            Authorization = new Authorization { Approver = "CISO", Scope = "X" },
            Recipients =
            [
                Synth.R("İç", "ic@sirket.local", "Orion"),
                Synth.R("Dış", "biri@gmail.com", "Orion"),
            ],
        };
        svc.Upsert(c);
        var sender = new CampaignSender(svc, settings, fake);
        var res = await sender.SendCampaignAsync(c, tpl, null, default);

        Assert.Single(fake.Sent); // yalnızca kurumsal adrese gönderildi
        Assert.Equal("ic@sirket.local", fake.Sent[0].ToAddress);
        Assert.Contains(res, r => !r.Ok && r.Recipient.Email == "biri@gmail.com"); // dış adres engellendi
        var m = CampaignMetrics.Compute(svc.Get(c.Id)!);
        Assert.Equal(1, m.Sent);
    }

    [Fact]
    public async Task FollowUp_TargetsExactlyClickedOrDataEnteredSet()
    {
        var svc = NewSvc();
        var settings = Synth.Settings("sirket.local");
        var tpl = BuiltInTemplates.All()[0];
        var followUp = BuiltInTemplates.All().Single(t => t.Id == "tpl-bilgilendirme");

        var clicked = Synth.R("Tıklayan", "tik@sirket.local", "Orion");
        var data = Synth.R("VeriGiren", "veri@sirket.local", "Denge");
        var nothing = Synth.R("Temiz", "temiz@sirket.local", "Atlas");
        var c = new Campaign { Id = "campfu1", Name = "K", TemplateId = tpl.Id, Recipients = [clicked, data, nothing] };
        svc.Upsert(c);
        svc.Record(clicked.Token, EventKind.Tiklandi);
        svc.HandleFormSubmit(data.Token);

        var m = CampaignMetrics.Compute(svc.Get(c.Id)!);
        var targets = m.With(EventKind.Tiklandi).Concat(m.With(EventKind.VeriGirildi))
            .Select(x => x.Recipient).DistinctBy(x => x.Email).ToList();

        var fake = new FakeMailSender();
        var sender = new CampaignSender(svc, settings, fake);
        await sender.SendFollowUpAsync(c, targets, followUp, null, default);

        var sentTo = fake.Sent.Select(x => x.ToAddress).OrderBy(x => x).ToArray();
        Assert.Equal(new[] { "tik@sirket.local", "veri@sirket.local" }, sentTo); // tam olarak tıklayan + veri giren
    }
}

public class WebServerTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "web-test-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    [Fact]
    public async Task Endpoints_TrackOpenClickSubmit_AndDiscardPassword()
    {
        var store = new Store(_dir);
        var svc = new CampaignService(store);
        var r = Synth.R("Ali", "ali@sirket.local", "Orion", "Satış");
        var c = new Campaign { Id = "webcamp1", Name = "K", TemplateId = "tpl-m365", Recipients = [r] };
        svc.Upsert(c);

        var server = new PhishWebServer(svc);
        var addr = await server.StartAsync("127.0.0.1", 0);
        try
        {
            using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri(addr) };

            var pixel = await http.GetAsync($"/p/{r.Token}.png");
            Assert.Equal("image/png", pixel.Content.Headers.ContentType!.MediaType);

            var click = await http.GetStringAsync($"/c/{r.Token}");
            Assert.Contains("Giriş yap", click); // sahte form render edildi

            const string secret = "SuperSecret_999";
            var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["eposta"] = "ali@sirket.local", ["parola"] = secret,
            });
            var submit = await http.PostAsync($"/s/{r.Token}", form);
            Assert.Equal(System.Net.HttpStatusCode.Redirect, submit.StatusCode);
            Assert.Contains("/e/", submit.Headers.Location!.ToString());

            var edu = await http.GetStringAsync($"/e/{r.Token}");
            Assert.Contains("farkındalık testi", edu);

            var m = CampaignMetrics.Compute(svc.Get(c.Id)!);
            Assert.Equal(1, m.Opened);
            Assert.Equal(1, m.Clicked);
            Assert.Equal(1, m.DataEntered);

            // Girilen parola hiçbir yere yazılmadı
            var raw = File.ReadAllText(Path.Combine(_dir, "campaigns", c.Id + ".json"));
            Assert.DoesNotContain(secret, raw);
        }
        finally { await server.StopAsync(); }
    }
}

public class CliTests
{
    [Fact]
    public void NoArgs_IsUiMode() => Assert.Null(CliParser.Parse([]));

    [Fact]
    public void Serve_WithHostPort()
    {
        var o = CliParser.Parse(["--serve", "--host", "0.0.0.0", "--port", "8443"])!;
        Assert.True(o.Serve);
        Assert.Equal("0.0.0.0", o.Host);
        Assert.Equal(8443, o.Port);
    }

    [Theory]
    [InlineData("--port", "notanumber")]
    [InlineData("--port", "99999")]
    [InlineData("--bogus")]
    [InlineData("--host")]
    public void Invalid_Throws(params string[] args) => Assert.Throws<UserException>(() => CliParser.Parse(args));
}
