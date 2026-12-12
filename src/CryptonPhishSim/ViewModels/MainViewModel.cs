using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Input;
using System.Windows.Threading;
using Crypton.PhishSim.App.Mvvm;
using Crypton.PhishSim.App.Services;
using Crypton.PhishSim.Core;
using Microsoft.Win32;

namespace Crypton.PhishSim.App.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly CampaignService _svc;
    private readonly Store _store;
    private AppSettings _settings;
    private PhishWebServer? _server;
    private CancellationTokenSource? _sendCts;
    private readonly DispatcherTimer _reportTimer;

    public MainViewModel(CampaignService svc)
    {
        _svc = svc;
        _store = svc.Store;
        _settings = _store.LoadSettings();
        LoadSettingsToFields();

        Campaigns = new ObservableCollection<Campaign>(_svc.All());
        Templates = new ObservableCollection<Template>(_store.LoadTemplates());
        Recipients = [];
        CompanyRows = [];
        DeptRows = [];
        ClickedList = [];
        DataList = [];
        RepeatList = [];
        CompanyFilter = ["(tümü)"];

        SelectedTemplate = Templates.FirstOrDefault();
        Selected = Campaigns.FirstOrDefault();

        // Komutlar
        NewCampaignCommand = new RelayCommand(NewCampaign);
        DeleteCampaignCommand = new RelayCommand(DeleteCampaign, () => Selected != null);
        ImportCsvCommand = new RelayCommand(ImportCsv, () => Selected != null);
        RemoveRecipientCommand = new RelayCommand(RemoveRecipient, () => SelectedRecipient != null && Selected != null);
        NewTemplateCommand = new RelayCommand(NewTemplate);
        SaveTemplateCommand = new RelayCommand(SaveTemplate, () => SelectedTemplate != null);
        PreviewEmailCommand = new RelayCommand(PreviewEmail, () => SelectedTemplate != null);
        PreviewFakePageCommand = new RelayCommand(PreviewFakePage, () => SelectedTemplate != null);
        RestoreDefaultsCommand = new RelayCommand(RestoreDefaults);
        SaveAuthorizationCommand = new RelayCommand(SaveAuthorization);
        TestSendCommand = new AsyncCommand(TestSendAsync, () => SelectedTemplate != null);
        StartCampaignCommand = new AsyncCommand(StartCampaignAsync, () => Selected != null && _sendCts == null);
        PauseCampaignCommand = new RelayCommand(() => _sendCts?.Cancel(), () => _sendCts != null);
        SaveSettingsCommand = new RelayCommand(SaveSettings);
        StartServerCommand = new AsyncCommand(StartServerAsync, () => _server is not { IsRunning: true });
        StopServerCommand = new AsyncCommand(StopServerAsync, () => _server is { IsRunning: true });
        RefreshReportCommand = new RelayCommand(RefreshReport, () => Selected != null);
        ExportReportCommand = new RelayCommand(o => ExportReport((string)o!), _ => Selected != null);
        ExportListCommand = new RelayCommand(o => ExportList((string)o!), _ => Selected != null);
        FollowUpCommand = new AsyncCommand(o => FollowUpAsync((string)o!), _ => Selected != null);
        OpenDataDirCommand = new RelayCommand(() => TryOpen(_store.DataDir));
        RefreshAuditCommand = new RelayCommand(RefreshAudit);

        // Raporlar sekmesindeyken panoyu otomatik tazele (olaylar sunucu tarafından gelir)
        _reportTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _reportTimer.Tick += (_, _) => { if (SelectedTab == 4) RefreshReport(); };

        RefreshAudit();
        RefreshReport();
    }

    // ---------- Genel ----------
    private int _selectedTab;
    public int SelectedTab
    {
        get => _selectedTab;
        set
        {
            if (!Set(ref _selectedTab, value)) return;
            if (value == 4) { RefreshReport(); _reportTimer?.Start(); } else _reportTimer?.Stop();
            if (value == 6) RefreshAudit();
        }
    }

    private string _status = "Hazır.";
    public string Status { get => _status; set => Set(ref _status, value); }

    public string DataDir => _store.DataDir;

    // ---------- Kampanyalar ----------
    public ObservableCollection<Campaign> Campaigns { get; }
    private Campaign? _selected;
    public Campaign? Selected
    {
        get => _selected;
        set { if (Set(ref _selected, value)) OnCampaignChanged(); }
    }

    public ICommand NewCampaignCommand { get; }
    public ICommand DeleteCampaignCommand { get; }

    private void OnCampaignChanged()
    {
        Recipients.Clear();
        if (Selected != null)
        {
            foreach (var r in Selected.Recipients) Recipients.Add(new RecipientRow(r, _settings));
            SelectedTemplate = Templates.FirstOrDefault(t => t.Id == Selected.TemplateId) ?? SelectedTemplate;
            ApproverName = Selected.Authorization?.Approver ?? "";
            AuthScope = Selected.Authorization?.Scope ?? "";
            AuthNote = Selected.Authorization?.Note ?? "";
        }
        Raise(nameof(SelectedTemplate));
        Raise(nameof(ApproverName));
        Raise(nameof(AuthScope));
        Raise(nameof(AuthNote));
        Raise(nameof(AuthSummary));
        Raise(nameof(HasCampaign));
        RefreshReport();
    }

    private void NewCampaign()
    {
        var name = Dialogs.Input("Yeni kampanya", "Kampanya adı:");
        if (name == null) return;
        var c = new Campaign { Name = name.Trim(), TemplateId = SelectedTemplate?.Id ?? Templates.FirstOrDefault()?.Id ?? "" };
        _svc.Upsert(c);
        _store.Audit("campaign-create", c.Id, c.Name);
        Campaigns.Insert(0, c);
        Selected = c;
        Status = $"Kampanya oluşturuldu: {c.Name}";
    }

    private void DeleteCampaign()
    {
        if (Selected is not { } c) return;
        if (!Dialogs.Confirm("Kampanyayı sil", $"'{c.Name}' kampanyası ve tüm olayları silinecek. Emin misiniz?", "Sil", danger: true)) return;
        _svc.Delete(c.Id);
        _store.Audit("campaign-delete", c.Id, c.Name);
        Campaigns.Remove(c);
        Selected = Campaigns.FirstOrDefault();
    }

    // ---------- Alıcılar ----------
    public ObservableCollection<RecipientRow> Recipients { get; }
    private RecipientRow? _selectedRecipient;
    public RecipientRow? SelectedRecipient { get => _selectedRecipient; set => Set(ref _selectedRecipient, value); }
    public ICommand ImportCsvCommand { get; }
    public ICommand RemoveRecipientCommand { get; }

    private void ImportCsv()
    {
        if (Selected is not { } c) return;
        var dlg = new OpenFileDialog { Filter = "CSV dosyaları (*.csv)|*.csv|Tüm dosyalar (*.*)|*.*", Title = "Alıcı listesi (CSV)" };
        if (dlg.ShowDialog() != true) return;
        var text = File.ReadAllText(dlg.FileName);
        var imported = CsvImport.Parse(text);
        var added = 0; var blocked = 0;
        foreach (var r in imported)
        {
            if (c.Recipients.Any(x => string.Equals(x.Email, r.Email, StringComparison.OrdinalIgnoreCase))) continue;
            if (DomainRules.Classify(r.Email, _settings.CompanyDomains) == RecipientClass.Gecersiz) { blocked++; continue; }
            r.Token = Tokens.New();
            c.Recipients.Add(r);
            added++;
        }
        _svc.Upsert(c);
        _store.Audit("recipients-import", c.Id, $"CSV: {added} eklendi, {blocked} geçersiz atlandı");
        OnCampaignChanged();
        Status = $"{added} alıcı içe aktarıldı ({blocked} geçersiz satır atlandı). Kurum dışı/ücretsiz adresler gönderimde engellenir.";
    }

    private void RemoveRecipient()
    {
        if (Selected is not { } c || SelectedRecipient is not { } row) return;
        c.Recipients.RemoveAll(x => x.Id == row.Recipient.Id);
        _svc.Upsert(c);
        OnCampaignChanged();
    }

    // ---------- Şablonlar ----------
    public ObservableCollection<Template> Templates { get; }
    private Template? _selectedTemplate;
    public Template? SelectedTemplate
    {
        get => _selectedTemplate;
        set { if (Set(ref _selectedTemplate, value)) { Raise(nameof(RedFlagsText)); if (Selected != null && value != null) { Selected.TemplateId = value.Id; _svc.Upsert(Selected); } } }
    }

    public string RedFlagsText
    {
        get => SelectedTemplate == null ? "" : string.Join("\n", SelectedTemplate.RedFlags);
        set { if (SelectedTemplate != null) SelectedTemplate.RedFlags = value.Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0).ToList(); }
    }

    public ICommand NewTemplateCommand { get; }
    public ICommand SaveTemplateCommand { get; }
    public ICommand PreviewEmailCommand { get; }
    public ICommand PreviewFakePageCommand { get; }
    public ICommand RestoreDefaultsCommand { get; }

    private void RestoreDefaults()
    {
        if (!Dialogs.Confirm("Varsayılan şablonlar",
            "Yerleşik şablonlar (kargo, BT parola, HRWEB bordro, Microsoft 365, bilgilendirme) en güncel profesyonel, resimli tasarımla yeniden yüklenecek. Kendi eklediğiniz özel şablonlar korunur. Devam edilsin mi?", "Yükle"))
            return;
        var custom = Templates.Where(t => !t.BuiltIn).ToList();
        Templates.Clear();
        foreach (var t in BuiltInTemplates.All()) Templates.Add(t);
        foreach (var t in custom) Templates.Add(t);
        _store.SaveTemplates(Templates);
        SelectedTemplate = Templates.FirstOrDefault();
        Raise(nameof(RedFlagsText));
        _store.Audit("templates-restore", "", "yerleşik şablonlar güncel tasarımla yeniden yüklendi");
        Status = "Varsayılan şablonlar en güncel profesyonel tasarımla yüklendi.";
    }

    private void NewTemplate()
    {
        var name = Dialogs.Input("Yeni şablon", "Şablon adı:");
        if (name == null) return;
        var t = new Template { Name = name.Trim(), Subject = "Konu", HtmlBody = "<p>Merhaba {{ad}},</p>\n<p><a href=\"{{link}}\">Bağlantı</a></p>", FromName = "Gönderen", FromAddress = "gonderen@ornek.com" };
        Templates.Add(t);
        SelectedTemplate = t;
        SaveTemplate();
    }

    private void SaveTemplate()
    {
        if (SelectedTemplate != null) RedFlagsText = RedFlagsText; // metni listeye uygula
        _store.SaveTemplates(Templates);
        _store.Audit("template-save", "", SelectedTemplate?.Name ?? "");
        Status = "Şablon kaydedildi.";
    }

    private Recipient DemoRecipient() => new() { Name = "Ayşe Yılmaz", Email = "ayse.yilmaz@sirket.local", Company = "Orion", Department = "Satış", Token = "ONIZLEME_JETONU_DEMO1234" };

    private void PreviewEmail()
    {
        if (SelectedTemplate is not { } t) return;
        var m = MailBuilder.Build(t, DemoRecipient(), _settings.BaseUrl);
        OpenHtml(m.HtmlBody, "onizleme-eposta");
    }

    private void PreviewFakePage()
    {
        if (SelectedTemplate is not { } t) return;
        OpenHtml(Pages.FakeLogin(t, DemoRecipient().Token, _settings.BaseUrl), "onizleme-form");
    }

    // ---------- Gönderim + Yetki ----------
    public string ApproverName { get; set; } = "";
    public string AuthScope { get; set; } = "";
    public string AuthNote { get; set; } = "";
    public ICommand SaveAuthorizationCommand { get; }
    public ICommand TestSendCommand { get; }
    public ICommand StartCampaignCommand { get; }
    public ICommand PauseCampaignCommand { get; }

    public bool HasCampaign => Selected != null;

    public string AuthSummary => Selected == null
        ? "Önce bir kampanya seçin/oluşturun — yetki kaydı kampanyaya bağlıdır."
        : Selected?.Authorization?.IsComplete == true
        ? $"Yetki kaydı var — onaylayan: {Selected.Authorization!.Approver} ({Selected.Authorization.DateUtc.ToLocalTime():yyyy-MM-dd})"
        : "Yetki kaydı YOK. Güvenlik önlemi açıkken kampanya başlatılamaz.";

    private string _testEmail = "";
    public string TestEmail { get => _testEmail; set => Set(ref _testEmail, value); }

    private double _progress;
    public double Progress { get => _progress; set => Set(ref _progress, value); }

    private void SaveAuthorization()
    {
        if (Selected is not { } c)
        {
            Dialogs.Info("Yetki kaydı", "Yetki kaydı bir kampanyaya bağlıdır. Önce 'Kampanyalar' sekmesinden bir kampanya seçin veya '+ Yeni kampanya' ile oluşturun.", error: true);
            return;
        }
        if (string.IsNullOrWhiteSpace(ApproverName) || string.IsNullOrWhiteSpace(AuthScope))
        {
            Dialogs.Info("Yetki kaydı", "Onaylayan ve Kapsam alanları zorunludur.", error: true);
            return;
        }
        c.Authorization = new Authorization { Approver = ApproverName.Trim(), Scope = AuthScope.Trim(), Note = AuthNote.Trim(), DateUtc = DateTime.UtcNow };
        _svc.Upsert(c);
        _store.Audit("authorization-save", c.Id, $"onaylayan {c.Authorization.Approver}, kapsam {c.Authorization.Scope}");
        Raise(nameof(AuthSummary));
        Status = "Yetki kaydı kaydedildi.";
    }

    private IMailSender NewSender()
    {
        var s = _settings.Smtp;
        if (string.IsNullOrWhiteSpace(s.Host))
            throw new UserException("SMTP sunucusu girilmemiş. Ayarlar > SMTP bölümünü doldurup 'Ayarları kaydet' deyin.");
        if (s.UseAuth)
        {
            if (string.IsNullOrWhiteSpace(s.Username))
                throw new UserException("SMTP kullanıcı adı boş. Ayarlar > SMTP'de girip 'Ayarları kaydet' deyin.");
            var pwd = OperatingSystem.IsWindows() ? Dpapi.Unprotect(s.EncryptedPassword) : "";
            if (string.IsNullOrEmpty(pwd))
                throw new UserException("SMTP parolası kayıtlı değil. Ayarlar > SMTP'de parolayı yazıp 'Ayarları kaydet' düğmesine basın (parola DPAPI ile şifrelenir). Sunucunuz modern kimlik doğrulama/OAuth zorunlu kılıyorsa, SMTP AUTH (temel kimlik doğrulama) iznini açtırmanız gerekebilir.");
        }
        return new SmtpMailSender(s);
    }

    private async Task TestSendAsync()
    {
        if (SelectedTemplate is not { } t) return;
        if (string.IsNullOrWhiteSpace(TestEmail)) { Dialogs.Info("Test gönderimi", "Lütfen bir test e-posta adresi girin.", error: true); return; }
        Status = "Test e-postası gönderiliyor…";
        var sender = new CampaignSender(_svc, _settings, NewSender());
        await sender.TestSendAsync(t, TestEmail.Trim(), CancellationToken.None);
        _store.Audit("test-send", Selected?.Id ?? "", TestEmail);
        Status = $"Test e-postası gönderildi: {TestEmail}";
    }

    private async Task StartCampaignAsync()
    {
        if (Selected is not { } c) return;
        if (SelectedTemplate is not { } t) { Dialogs.Info("Gönderim", "Önce bir şablon seçin.", error: true); return; }
        if (c.Recipients.Count == 0) { Dialogs.Info("Gönderim", "Kampanyada alıcı yok.", error: true); return; }
        if (_server is not { IsRunning: true } && !Dialogs.Confirm("Sunucu çalışmıyor",
            "Yerleşik takip sunucusu çalışmıyor; açılan/tıklanan olayları kaydedilemeyebilir. Yine de gönderilsin mi?", "Gönder"))
            return;

        var sender = new CampaignSender(_svc, _settings, NewSender());
        sender.EnsureAuthorized(c); // yetki kapısı

        if (!Dialogs.Confirm("Kampanyayı başlat",
            $"'{c.Name}' kampanyası {c.Recipients.Count} alıcıya gönderilecek. Yalnızca yetkili iç farkındalık testi için kullanın. Devam?", "Başlat"))
            return;

        _sendCts = new CancellationTokenSource();
        CommandManager.InvalidateRequerySuggested();
        var total = c.Recipients.Count; var done = 0;
        var progress = new Progress<SendResult>(r => { done++; Progress = 100.0 * done / total; Status = $"{done}/{total} — {r.Recipient.Email}{(r.Ok ? "" : " (atlandı: " + r.Error + ")")}"; });
        try
        {
            var results = await sender.SendCampaignAsync(c, t, progress, _sendCts.Token);
            var ok = results.Count(r => r.Ok);
            Status = $"Tamamlandı: {ok} gönderildi, {results.Count - ok} atlandı/başarısız.";
            Dialogs.Info("Gönderim tamamlandı", $"{ok} e-posta gönderildi. {results.Count - ok} alıcı atlandı/başarısız (kurum dışı adresler engellenir).");
        }
        finally
        {
            _sendCts = null;
            Progress = 0;
            RefreshReport();
            CommandManager.InvalidateRequerySuggested();
        }
    }

    // ---------- Raporlar ----------
    public CampaignMetrics? Metrics { get; private set; }
    public ObservableCollection<CompanyMetric> CompanyRows { get; }
    public ObservableCollection<DepartmentMetric> DeptRows { get; }
    public ObservableCollection<RecipientMetric> ClickedList { get; }
    public ObservableCollection<RecipientMetric> DataList { get; }
    public ObservableCollection<RepeatOffender> RepeatList { get; }
    public ObservableCollection<string> CompanyFilter { get; }

    private string _selectedCompany = "(tümü)";
    public string SelectedCompany { get => _selectedCompany; set { if (Set(ref _selectedCompany, value)) RefreshReport(); } }

    public ICommand RefreshReportCommand { get; }
    public ICommand ExportReportCommand { get; }
    public ICommand ExportListCommand { get; }
    public ICommand FollowUpCommand { get; }

    // Huni gösterim özellikleri
    public int FunnelTotal => Metrics?.Total ?? 0;
    public int FunnelSent => Metrics?.Sent ?? 0;
    public int FunnelOpened => Metrics?.Opened ?? 0;
    public int FunnelClicked => Metrics?.Clicked ?? 0;
    public int FunnelData => Metrics?.DataEntered ?? 0;
    public int FunnelReported => Metrics?.Reported ?? 0;
    public double OpenPct => Metrics?.OpenRate ?? 0;
    public double ClickPct => Metrics?.ClickRate ?? 0;
    public double DataPct => Metrics?.DataRate ?? 0;
    public double SentPct => Metrics == null ? 0 : Metrics.Pct(Metrics.Sent);
    public double ReportPct => Metrics?.ReportRate ?? 0;
    public string TtcText => Metrics?.AvgTimeToClick == null ? "—" : $"{(int)Metrics.AvgTimeToClick!.Value.TotalMinutes} dk (medyan {(int?)Metrics.MedianTimeToClick?.TotalMinutes} dk)";

    private bool _refreshing;
    private void RefreshReport()
    {
        if (_refreshing) return; // CompanyFilter yeniden kurulurken SelectedCompany'nin tetiklediği yeniden girişi engelle
        _refreshing = true;
        try { RefreshReportCore(); } finally { _refreshing = false; }
    }

    private void RefreshReportCore()
    {
        CompanyRows.Clear(); DeptRows.Clear(); ClickedList.Clear(); DataList.Clear(); RepeatList.Clear();
        if (Selected is not { } sel) { Metrics = null; RaiseReport(); return; }
        // Olaylar başka bir süreç (ayrı --serve sunucusu) tarafından yazılmış olabilir; en güncel hali diskten oku.
        var c = _svc.ReloadFromDisk(sel.Id) ?? sel;
        var m = CampaignMetrics.Compute(c);
        Metrics = m;

        // Şirket filtresi listesi
        var filters = new List<string> { "(tümü)" };
        filters.AddRange(m.Companies.Select(x => x.Company));
        var cur = SelectedCompany;
        CompanyFilter.Clear();
        foreach (var f in filters) CompanyFilter.Add(f);
        if (!filters.Contains(cur)) { _selectedCompany = "(tümü)"; Raise(nameof(SelectedCompany)); }

        foreach (var co in m.Companies) CompanyRows.Add(co);

        var company = SelectedCompany == "(tümü)" ? null : SelectedCompany;
        var depts = company == null ? m.Departments : m.Companies.FirstOrDefault(x => x.Company == company)?.Departments ?? [];
        foreach (var d in depts) DeptRows.Add(d);
        foreach (var r in m.With(EventKind.Tiklandi, company)) ClickedList.Add(r);
        foreach (var r in m.With(EventKind.VeriGirildi, company)) DataList.Add(r);
        foreach (var o in RepeatOffenders.Across(_store.LoadCampaigns())) RepeatList.Add(o);

        RaiseReport();
    }

    private void RaiseReport()
    {
        foreach (var n in new[] { nameof(FunnelTotal), nameof(FunnelSent), nameof(FunnelOpened), nameof(FunnelClicked), nameof(FunnelData), nameof(FunnelReported),
            nameof(OpenPct), nameof(ClickPct), nameof(DataPct), nameof(SentPct), nameof(ReportPct), nameof(TtcText), nameof(Metrics) })
            Raise(n);
    }

    private void ExportReport(string fmt)
    {
        if (Selected is not { } c) return;
        var t = Templates.FirstOrDefault(x => x.Id == c.TemplateId) ?? new Template { Name = "(şablon)" };
        var m = CampaignMetrics.Compute(c);
        var ext = fmt == "html" ? "html" : "md";
        var dlg = new SaveFileDialog { FileName = $"rapor-{c.Name}.{ext}", Filter = fmt == "html" ? "HTML (*.html)|*.html" : "Markdown (*.md)|*.md" };
        if (dlg.ShowDialog() != true) return;
        var content = ReportWriter.Render(fmt == "html" ? ReportFormat.Html : ReportFormat.Markdown, c, t, m);
        File.WriteAllText(dlg.FileName, content, new System.Text.UTF8Encoding(true));
        _store.Audit("report-export", c.Id, dlg.FileName);
        Status = $"Rapor dışa aktarıldı: {dlg.FileName}";
        TryOpen(dlg.FileName);
    }

    private void ExportList(string which)
    {
        if (Selected is not { } c) return;
        var m = CampaignMetrics.Compute(c);
        var company = SelectedCompany == "(tümü)" ? null : SelectedCompany;
        var kind = which == "data" ? EventKind.VeriGirildi : EventKind.Tiklandi;
        var list = m.With(kind, company);
        var dlg = new SaveFileDialog { FileName = $"{(which == "data" ? "veri-girenler" : "tiklayanlar")}-{c.Name}.csv", Filter = "CSV (*.csv)|*.csv" };
        if (dlg.ShowDialog() != true) return;
        File.WriteAllText(dlg.FileName, RecipientListCsv.Export(list, kind), new System.Text.UTF8Encoding(true));
        _store.Audit("list-export", c.Id, $"{which}: {list.Count} kişi -> {dlg.FileName}");
        Status = $"{list.Count} kişilik liste dışa aktarıldı.";
        TryOpen(dlg.FileName);
    }

    private async Task FollowUpAsync(string which)
    {
        if (Selected is not { } c) return;
        var m = CampaignMetrics.Compute(c);
        var company = SelectedCompany == "(tümü)" ? null : SelectedCompany;
        var kind = which == "data" ? EventKind.VeriGirildi : EventKind.Tiklandi;
        var targets = m.With(kind, company).Select(x => x.Recipient).ToList();
        if (targets.Count == 0) { Dialogs.Info("Bilgilendirme", "Seçili ölçüte uyan alıcı yok.", error: true); return; }
        var followUp = Templates.FirstOrDefault(t => t.Id == _settings.FollowUpTemplateId)
            ?? Templates.FirstOrDefault(t => t.Id == "tpl-bilgilendirme");
        if (followUp == null) { Dialogs.Info("Bilgilendirme", "Bilgilendirme şablonu bulunamadı.", error: true); return; }
        if (!Dialogs.Confirm("Bilgilendirme e-postası", $"{targets.Count} kişiye '{followUp.Name}' şablonuyla bilgilendirme/eğitim e-postası gönderilecek. Devam?", "Gönder")) return;

        var sender = new CampaignSender(_svc, _settings, NewSender());
        var res = await sender.SendFollowUpAsync(c, targets, followUp, null, CancellationToken.None);
        Status = $"Bilgilendirme gönderildi: {res.Count(r => r.Ok)}/{targets.Count}.";
        Dialogs.Info("Bilgilendirme", $"{res.Count(r => r.Ok)} kişiye bilgilendirme e-postası gönderildi.");
    }

    // ---------- Ayarlar ----------
    public string SmtpHost { get; set; } = "";
    public string SmtpPort { get; set; } = "587";
    public bool SmtpStartTls { get; set; } = true;
    public bool SmtpSsl { get; set; }
    public bool SmtpAuth { get; set; } = true;
    public string SmtpUser { get; set; } = "";
    public string? SmtpPasswordPlain { get; set; } // koddan PasswordBox ile ayarlanır
    public string BaseUrl { get; set; } = "";
    public string ListenHost { get; set; } = "";
    public string ListenPort { get; set; } = "";
    public string CompanyDomainsText { get; set; } = "";
    public string CompaniesText { get; set; } = "";
    public bool RequireAuthorization { get; set; } = true;
    public bool EnforceDomainAllowlist { get; set; } = true;
    public string MaxPerMinute { get; set; } = "30";
    public string ItContact { get; set; } = "";
    public string HrContact { get; set; } = "";
    public string AdCompanyAttribute { get; set; } = "company";
    public ICommand SaveSettingsCommand { get; }

    private void LoadSettingsToFields()
    {
        var s = _settings;
        SmtpHost = s.Smtp.Host; SmtpPort = s.Smtp.Port.ToString(); SmtpStartTls = s.Smtp.UseStartTls; SmtpSsl = s.Smtp.UseSsl;
        SmtpAuth = s.Smtp.UseAuth; SmtpUser = s.Smtp.Username;
        BaseUrl = s.BaseUrl; ListenHost = s.ListenHost; ListenPort = s.ListenPort.ToString();
        CompanyDomainsText = string.Join("\n", s.CompanyDomains);
        CompaniesText = string.Join("\n", s.Companies);
        RequireAuthorization = s.RequireAuthorization; EnforceDomainAllowlist = s.EnforceDomainAllowlist;
        MaxPerMinute = s.MaxPerMinute.ToString(); ItContact = s.ItContact; HrContact = s.HrContact;
        AdCompanyAttribute = s.AdCompanyAttribute;
    }

    private void SaveSettings()
    {
        var s = _settings;
        s.Smtp.Host = SmtpHost.Trim();
        s.Smtp.Port = int.TryParse(SmtpPort, out var p) ? p : 587;
        s.Smtp.UseStartTls = SmtpStartTls; s.Smtp.UseSsl = SmtpSsl; s.Smtp.UseAuth = SmtpAuth; s.Smtp.Username = SmtpUser.Trim();
        if (!string.IsNullOrEmpty(SmtpPasswordPlain))
        {
            s.Smtp.EncryptedPassword = OperatingSystem.IsWindows() ? Dpapi.Protect(SmtpPasswordPlain) : "";
            SmtpPasswordPlain = null;
        }
        s.BaseUrl = BaseUrl.Trim().TrimEnd('/');
        s.ListenHost = ListenHost.Trim();
        s.ListenPort = int.TryParse(ListenPort, out var lp) ? lp : 8080;
        s.CompanyDomains = CompanyDomainsText.Split('\n', ',').Select(x => x.Trim().TrimStart('@')).Where(x => x.Length > 0).Distinct().ToList();
        s.Companies = CompaniesText.Split('\n', ',').Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().ToList();
        s.RequireAuthorization = RequireAuthorization; s.EnforceDomainAllowlist = EnforceDomainAllowlist;
        s.MaxPerMinute = int.TryParse(MaxPerMinute, out var mp) && mp > 0 ? mp : 30;
        s.ItContact = ItContact.Trim(); s.HrContact = HrContact.Trim();
        s.AdCompanyAttribute = string.IsNullOrWhiteSpace(AdCompanyAttribute) ? "company" : AdCompanyAttribute.Trim();
        _store.SaveSettings(s);
        _store.Audit("settings-save", "", $"baseUrl {s.BaseUrl}, {s.CompanyDomains.Count} alan adı");
        Status = "Ayarlar kaydedildi.";
        Raise(nameof(ServerStatus));
    }

    // ---------- Web sunucusu ----------
    public ICommand StartServerCommand { get; }
    public ICommand StopServerCommand { get; }
    public bool ServerRunning => _server is { IsRunning: true };
    public string ServerStatus => ServerRunning ? $"Sunucu çalışıyor: {_server!.BoundAddress}" : "Sunucu durdu";

    private async Task StartServerAsync()
    {
        _server ??= new PhishWebServer(_svc);
        var addr = await _server.StartAsync(_settings.ListenHost, _settings.ListenPort);
        _store.Audit("serve-start", "", addr);
        Status = $"Yerleşik takip sunucusu başlatıldı: {addr}";
        Raise(nameof(ServerRunning)); Raise(nameof(ServerStatus));
        CommandManager.InvalidateRequerySuggested();
    }

    private async Task StopServerAsync()
    {
        if (_server != null) { await _server.StopAsync(); _store.Audit("serve-stop", "", ""); }
        Status = "Takip sunucusu durduruldu.";
        Raise(nameof(ServerRunning)); Raise(nameof(ServerStatus));
        CommandManager.InvalidateRequerySuggested();
    }

    // ---------- Denetim ----------
    public ObservableCollection<AuditEntry> AuditEntries { get; } = [];
    private List<AuditEntry> _allAudit = [];
    public ICommand RefreshAuditCommand { get; }
    public ICommand OpenDataDirCommand { get; }

    private string _auditFilter = "";
    public string AuditFilter { get => _auditFilter; set { if (Set(ref _auditFilter, value)) ApplyAuditFilter(); } }
    public int AuditCount => AuditEntries.Count;

    private void RefreshAudit()
    {
        _allAudit = _store.ReadAuditTail(1000).Select(AuditEntry.Parse).Where(e => e != null).Select(e => e!).ToList();
        ApplyAuditFilter();
    }

    private void ApplyAuditFilter()
    {
        AuditEntries.Clear();
        var q = _auditFilter.Trim();
        foreach (var e in _allAudit)
            if (q.Length == 0 || e.Matches(q)) AuditEntries.Add(e);
        Raise(nameof(AuditCount));
    }

    // ---------- Yardımcılar ----------
    private void OpenHtml(string html, string name)
    {
        var path = Path.Combine(Path.GetTempPath(), $"crypton-phish-{name}-{Guid.NewGuid():N}.html");
        File.WriteAllText(path, html, new System.Text.UTF8Encoding(true));
        TryOpen(path);
    }

    private static void TryOpen(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { }
    }

    public void Shutdown()
    {
        try { _reportTimer?.Stop(); } catch { }
        try { _sendCts?.Cancel(); } catch { }
        try { _server?.StopAsync().GetAwaiter().GetResult(); } catch { }
    }
}

/// <summary>Denetim günlüğü satırı (JSON) — arayüzde sütunlu, renk kodlu gösterim için çözümlenir.</summary>
public sealed class AuditEntry
{
    public DateTime Utc { get; init; }
    public string Time { get; init; } = "";
    public string User { get; init; } = "";
    public string Action { get; init; } = "";
    public string ActionLabel { get; init; } = "";
    public string Icon { get; init; } = "\uE9F9";
    public string Category { get; init; } = "normal"; // normal | accent | warning | danger
    public string Campaign { get; init; } = "";
    public string Detail { get; init; } = "";

    public bool Matches(string q) =>
        ActionLabel.Contains(q, StringComparison.OrdinalIgnoreCase) ||
        Action.Contains(q, StringComparison.OrdinalIgnoreCase) ||
        Campaign.Contains(q, StringComparison.OrdinalIgnoreCase) ||
        Detail.Contains(q, StringComparison.OrdinalIgnoreCase) ||
        User.Contains(q, StringComparison.OrdinalIgnoreCase);

    public static AuditEntry? Parse(string line)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(line);
            var r = doc.RootElement;
            string Get(string k) => r.TryGetProperty(k, out var v) ? v.GetString() ?? "" : "";
            var action = Get("action");
            var (label, icon, cat) = Describe(action);
            var utc = DateTime.TryParse(Get("utc"), null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt) ? dt : DateTime.MinValue;
            var user = Get("user");
            var shortUser = user.Contains('\\') ? user[(user.IndexOf('\\') + 1)..] : user;
            return new AuditEntry
            {
                Utc = utc,
                Time = utc == DateTime.MinValue ? "" : utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"),
                User = shortUser,
                Action = action,
                ActionLabel = label,
                Icon = icon,
                Category = cat,
                Campaign = Get("campaign"),
                Detail = Get("detail"),
            };
        }
        catch { return null; }
    }

    private static (string Label, string Icon, string Category) Describe(string action) => action switch
    {
        "campaign-create" => ("Kampanya oluşturuldu", "\uE710", "accent"),
        "campaign-start" => ("Gönderim başladı", "\uE724", "accent"),
        "campaign-finish" => ("Gönderim tamamlandı", "\uE73E", "normal"),
        "campaign-delete" => ("Kampanya silindi", "\uE74D", "danger"),
        "authorization-save" => ("Yetki kaydı", "\uE72E", "accent"),
        "recipients-import" => ("Alıcı içe aktarıldı", "\uE8FA", "normal"),
        "template-save" => ("Şablon kaydedildi", "\uE70F", "normal"),
        "settings-save" => ("Ayarlar kaydedildi", "\uE713", "normal"),
        "event" => ("Takip olayı", "\uE7C3", "accent"),
        "blocked" => ("Engellendi", "\uE733", "warning"),
        "send-error" => ("Gönderim hatası", "\uEA39", "danger"),
        "test-send" => ("Test gönderimi", "\uE724", "normal"),
        "followup-start" => ("Bilgilendirme başladı", "\uE8F2", "accent"),
        "followup-finish" => ("Bilgilendirme bitti", "\uE8F2", "normal"),
        "serve-start" => ("Sunucu başlatıldı", "\uE756", "accent"),
        "serve-stop" => ("Sunucu durduruldu", "\uE71A", "warning"),
        "report-export" => ("Rapor dışa aktarıldı", "\uEDE1", "normal"),
        "list-export" => ("Liste dışa aktarıldı", "\uEDE1", "normal"),
        _ => (action, "\uE9F9", "normal"),
    };
}

/// <summary>Alıcı satırı + allowlist durumu (arayüz tablosu için).</summary>
public sealed class RecipientRow(Recipient recipient, AppSettings settings)
{
    public Recipient Recipient { get; } = recipient;
    public string Name => Recipient.Name;
    public string Email => Recipient.Email;
    public string Company => Recipient.Company;
    public string Department => Recipient.Department;
    public string AllowStatus => DomainRules.Classify(Recipient.Email, settings.CompanyDomains) switch
    {
        RecipientClass.Kurumsal => "İzinli",
        RecipientClass.Ucretsiz => "ENGELLİ (ücretsiz)",
        RecipientClass.Disaridan => "ENGELLİ (dış)",
        _ => "GEÇERSİZ",
    };
}
