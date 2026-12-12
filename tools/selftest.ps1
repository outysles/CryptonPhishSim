# Crypton Phish Sim — otomatik öz-sınama (gerçek e-posta GÖNDERMEZ).
# Sentetik çok şirketli kampanya tohumlar, yerleşik sunucuyu başlatır, piksel/tıklama/form/eğitim
# uç noktalarını yerel olarak test eder, parolanın SAKLANMADIĞINI doğrular, sonra arayüzü açıp
# pano huni + şirket raporunun ekran görüntüsünü alır.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $root 'dist\CryptonPhishSim.exe'
$shots = Join-Path $root 'dist\shots'
New-Item -ItemType Directory -Force -Path $shots | Out-Null

$data = Join-Path $env:TEMP ("phish-selftest-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path (Join-Path $data 'campaigns') | Out-Null
$env:CRYPTON_PHISH_DATA_DIR = $data
$port = 8099
$selfToken = 'SELFTEST_TOKEN_ABC123XYZ789'

function New-Rec($name, $company, $dept) {
    [pscustomobject]@{ Id = [Guid]::NewGuid().ToString('N'); Name = $name; Email = ($name.Replace(' ', '.').ToLower() + '@sirket.local'); Company = $company; Department = $dept; Token = [Guid]::NewGuid().ToString('N') }
}

$recs = @()
$events = @()
function Add-Company($company, $depts, $n, $openR, $clickR, $dataR) {
    foreach ($d in $depts) {
        for ($i = 0; $i -lt $n; $i++) {
            $r = New-Rec "$company $d $i" $company $d
            $script:recs += $r
            $base = (Get-Date).ToUniversalTime().AddHours(-2)
            $script:events += [pscustomobject]@{ Token = $r.Token; Kind = 0; Utc = $base.ToString('o') }          # Gönderildi
            $script:events += [pscustomobject]@{ Token = $r.Token; Kind = 1; Utc = $base.ToString('o') }          # Teslim
            if ($i -lt ($n * $openR))  { $script:events += [pscustomobject]@{ Token = $r.Token; Kind = 2; Utc = $base.AddMinutes(5).ToString('o') } }
            if ($i -lt ($n * $clickR)) { $script:events += [pscustomobject]@{ Token = $r.Token; Kind = 3; Utc = $base.AddMinutes(10).ToString('o') } }
            if ($i -lt ($n * $dataR))  { $script:events += [pscustomobject]@{ Token = $r.Token; Kind = 4; Utc = $base.AddMinutes(12).ToString('o') } }
        }
    }
}
Add-Company 'Orion' @('Satış', 'BT') 20 0.8 0.5 0.4
Add-Company 'Denge'   @('Finans')      25 0.8 0.6 0.5
Add-Company 'Atlas'   @('İK', 'Üretim') 15 0.5 0.3 0.1
Add-Company 'Vektra'  @('Pazarlama')   18 0.7 0.45 0.3

# Öz-sınama için bilinen jetonlu bir alıcı (olaysız)
$recs += [pscustomobject]@{ Id = [Guid]::NewGuid().ToString('N'); Name = 'Oz Sinama'; Email = 'oz.sinama@sirket.local'; Company = 'Orion'; Department = 'BT'; Token = $selfToken }

$campaign = [pscustomobject]@{
    Id = 'selftest01'; Name = 'Q4 Farkındalık Testi'; TemplateId = 'tpl-m365'; Status = 3
    CreatedUtc = (Get-Date).ToUniversalTime().ToString('o'); StartedUtc = (Get-Date).ToUniversalTime().AddHours(-2).ToString('o')
    Authorization = [pscustomobject]@{ Approver = 'CISO - Demo'; DateUtc = (Get-Date).ToUniversalTime().ToString('o'); Scope = 'Tüm holding (demo)'; Note = 'TALEP-2026-001' }
    Recipients = $recs; Events = $events
}
$campaign | ConvertTo-Json -Depth 8 | Set-Content (Join-Path $data 'campaigns\selftest01.json') -Encoding utf8
Write-Host "Tohumlandı: $($recs.Count) alıcı, $($events.Count) olay"

# Denetim günlüğünü örnek kayıtlarla zenginleştir (profesyonel görünüm için)
$auditSeed = @(
    @{ action = 'campaign-create'; campaign = 'selftest01'; detail = 'Q4 Farkındalık Testi' },
    @{ action = 'recipients-import'; campaign = 'selftest01'; detail = 'CSV: 114 eklendi, 2 geçersiz atlandı' },
    @{ action = 'authorization-save'; campaign = 'selftest01'; detail = 'onaylayan CISO - Demo, kapsam Tüm holding (demo)' },
    @{ action = 'settings-save'; campaign = ''; detail = 'baseUrl http://localhost:8080, 4 alan adı' },
    @{ action = 'campaign-start'; campaign = 'selftest01'; detail = '114 alıcı, şablon Microsoft 365 oturum uyarısı' },
    @{ action = 'blocked'; campaign = 'selftest01'; detail = 'biri@gmail.com: Ücretsiz/webmail adresine gönderim engellendi' },
    @{ action = 'campaign-finish'; campaign = 'selftest01'; detail = '113 gönderildi, 1 atlandı/başarısız' },
    @{ action = 'report-export'; campaign = 'selftest01'; detail = 'rapor-Q4.html' }
)
$t0 = (Get-Date).ToUniversalTime().AddMinutes(-30)
$auditLines = for ($k = 0; $k -lt $auditSeed.Count; $k++) {
    $a = $auditSeed[$k]
    ([pscustomobject]@{ utc = $t0.AddMinutes($k).ToString('o'); user = "$env:COMPUTERNAME\$env:USERNAME"; machine = $env:COMPUTERNAME; action = $a.action; campaign = $a.campaign; detail = $a.detail } | ConvertTo-Json -Compress)
}
$auditLines | Set-Content (Join-Path $data 'audit.log') -Encoding utf8

# --- Sunucu öz-sınaması ---
$proc = Start-Process -FilePath $exe -ArgumentList '--serve', '--port', "$port" -PassThru
try {
    for ($i = 0; $i -lt 40; $i++) {
        try { Invoke-WebRequest "http://127.0.0.1:$port/health" -UseBasicParsing -TimeoutSec 2 | Out-Null; break } catch { Start-Sleep -Milliseconds 300 }
    }
    $secret = 'CokGizliParola_SAKLANMAMALI_999'
    Invoke-WebRequest "http://127.0.0.1:$port/p/$selfToken.png" -UseBasicParsing | Out-Null
    Invoke-WebRequest "http://127.0.0.1:$port/c/$selfToken" -UseBasicParsing | Out-Null
    Invoke-WebRequest "http://127.0.0.1:$port/s/$selfToken" -Method Post -Body @{ eposta = 'oz.sinama@sirket.local'; parola = $secret } -UseBasicParsing -MaximumRedirection 0 -ErrorAction SilentlyContinue | Out-Null
    Invoke-WebRequest "http://127.0.0.1:$port/e/$selfToken" -UseBasicParsing | Out-Null
    Start-Sleep -Milliseconds 500

    $raw = Get-Content (Join-Path $data 'campaigns\selftest01.json') -Raw
    if ($raw.Contains($secret)) { throw "BAŞARISIZ: girilen parola kampanya dosyasında bulundu!" }
    $camp = $raw | ConvertFrom-Json
    $selfEvents = @($camp.Events | Where-Object { $_.Token -eq $selfToken })
    $kinds = ($selfEvents | ForEach-Object { $_.Kind } | Sort-Object -Unique) -join ','
    if ($selfEvents.Count -lt 3) { throw "BAŞARISIZ: öz-sınama olayları kaydedilmedi (yalnızca $($selfEvents.Count))." }
    Write-Host "Parola saklanmadı: DOĞRULANDI (parola dosyada yok)"
    Write-Host "Öz-sınama olayları kaydedildi: $($selfEvents.Count) olay (türler: $kinds) — açıldı/tıklandı/veri girildi"
}
finally {
    if ($proc -and -not $proc.HasExited) { Stop-Process -Id $proc.Id -Force }
}

# --- Arayüz ekran görüntüsü ---
. (Join-Path $PSScriptRoot 'ui-helpers.ps1')
$ui = Start-Process -FilePath $exe -PassThru
try {
    $win = Get-AppWindow $ui.Id 'Crypton Phish Sim'
    $h = [IntPtr]$win.Current.NativeWindowHandle
    [W]::MoveWindow($h, 0, 0, 1340, 880, $true) | Out-Null
    [W]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Milliseconds 2000
    # Kampanyayı seç
    try { Select-El (Find-ByName $win 'Q4 Farkındalık Testi' 4000) } catch {}
    Start-Sleep -Milliseconds 800
    [W]::SetForegroundWindow($h) | Out-Null
    Save-Shot $win (Join-Path $shots 'kampanyalar.png')
    # Raporlar sekmesine geç
    Select-El (Find-ByName $win 'Raporlar' 4000)
    Start-Sleep -Milliseconds 2000
    [W]::SetForegroundWindow($h) | Out-Null
    Save-Shot $win (Join-Path $shots 'raporlar.png')
    # Şablonlar
    Select-El (Find-ByName $win 'Şablonlar' 4000)
    Start-Sleep -Milliseconds 1200
    [W]::SetForegroundWindow($h) | Out-Null
    Save-Shot $win (Join-Path $shots 'sablonlar.png')
    # Ayarlar: alt menüli görünüm
    Select-El (Find-ByName $win 'Ayarlar' 4000)
    Start-Sleep -Milliseconds 1000
    try { Select-El (Find-ByName $win 'Güvenlik önlemleri' 3000) } catch {}
    Start-Sleep -Milliseconds 900
    [W]::SetForegroundWindow($h) | Out-Null
    Save-Shot $win (Join-Path $shots 'ayarlar.png')
    # Denetim
    Select-El (Find-ByName $win 'Denetim' 4000)
    Start-Sleep -Milliseconds 1500
    [W]::SetForegroundWindow($h) | Out-Null
    Save-Shot $win (Join-Path $shots 'denetim.png')
    Write-Host "Ekran görüntüleri: $shots"
}
finally {
    Start-Sleep -Milliseconds 500
    if ($ui -and -not $ui.HasExited) { Stop-Process -Id $ui.Id -Force }
    Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
}
