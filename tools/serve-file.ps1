# Tek bir HTML dosyasını kısa süreliğine http ile yayınlar (önizleme ekran görüntüsü için).
param([string]$File, [int]$Port = 8096, [int]$Seconds = 40)
$ErrorActionPreference = 'Stop'
$html = Get-Content $File -Raw
$listener = New-Object System.Net.HttpListener
$listener.Prefixes.Add("http://localhost:$Port/")
$listener.Start()
$deadline = (Get-Date).AddSeconds($Seconds)
while ((Get-Date) -lt $deadline) {
    if (-not $listener.IsListening) { break }
    $ctx = $null
    try {
        $task = $listener.GetContextAsync()
        if (-not $task.Wait(1000)) { continue }
        $ctx = $task.Result
    } catch { continue }
    $bytes = [Text.Encoding]::UTF8.GetBytes($html)
    $ctx.Response.ContentType = 'text/html; charset=utf-8'
    $ctx.Response.OutputStream.Write($bytes, 0, $bytes.Length)
    $ctx.Response.Close()
}
$listener.Stop()
