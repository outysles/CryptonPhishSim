# Bir şablonun gerçek e-posta görünümünü üretir: markalı başlık görseli canlı sunucudan alınıp gömülür.
param([string]$TemplateId = 'tpl-kargo')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $root 'dist\CryptonPhishSim.exe'
$shots = Join-Path $root 'dist\shots'
New-Item -ItemType Directory -Force -Path $shots | Out-Null

$data = Join-Path $env:TEMP ("phish-prev-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path (Join-Path $data 'campaigns') | Out-Null
$env:CRYPTON_PHISH_DATA_DIR = $data
$port = 8097
$T = 'ONIZLEMEJETONU1234567890'

# Şablonu kullanan bir kampanya tohumla
$camp = [pscustomobject]@{
    Id = 'prev01'; Name = 'Önizleme'; TemplateId = $TemplateId; Status = 0
    CreatedUtc = (Get-Date).ToUniversalTime().ToString('o')
    Recipients = @([pscustomobject]@{ Id = 'r1'; Name = 'Ayşe Yılmaz'; Email = 'ayse.yilmaz@orion.local'; Company = 'Orion'; Department = 'BT'; Token = $T })
    Events = @()
}
$camp | ConvertTo-Json -Depth 8 | Set-Content (Join-Path $data 'campaigns\prev01.json') -Encoding utf8

$proc = Start-Process -FilePath $exe -ArgumentList '--serve', '--port', "$port" -PassThru
try {
    for ($i = 0; $i -lt 40; $i++) { try { Invoke-WebRequest "http://127.0.0.1:$port/health" -UseBasicParsing -TimeoutSec 2 | Out-Null; break } catch { Start-Sleep -Milliseconds 300 } }
    # templates.json'un yazılmasını tetikle
    Invoke-WebRequest "http://127.0.0.1:$port/c/$T" -UseBasicParsing | Out-Null
    # markalı başlık görselini (tam C# çıktısı) al ve gömülü data-uri yap
    $img = Invoke-WebRequest "http://127.0.0.1:$port/img/$T/l.png" -UseBasicParsing
    $dataUri = 'data:image/png;base64,' + [Convert]::ToBase64String($img.Content)

    $templates = Get-Content (Join-Path $data 'templates.json') -Raw | ConvertFrom-Json
    $tpl = $templates | Where-Object { $_.Id -eq $TemplateId } | Select-Object -First 1
    $html = $tpl.HtmlBody
    $html = $html.Replace('{{ad}}', 'Ayşe Yılmaz').Replace('{{link}}', '#').Replace('{{logo}}', $dataUri)
    $wrap = '<!DOCTYPE html><html lang="tr"><head><meta charset="utf-8"></head><body style="margin:0;padding:0;background:#f2f4f7">' + $html + '</body></html>'
    $out = Join-Path $shots "mail-$TemplateId.html"
    Set-Content -Path $out -Value $wrap -Encoding utf8
    Write-Host $out
}
finally {
    if ($proc -and -not $proc.HasExited) { Stop-Process -Id $proc.Id -Force }
    Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
}
