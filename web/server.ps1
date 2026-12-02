param(
    [int]$Port = 8765
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Net.Http

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$prefix = "http://127.0.0.1:$Port/"

$listener = New-Object System.Net.HttpListener
$listener.Prefixes.Add($prefix)
$listener.Start()

$httpClient = New-Object System.Net.Http.HttpClient
$httpClient.Timeout = [TimeSpan]::FromMinutes(3)

Write-Host "==================================================" -ForegroundColor Cyan
Write-Host " Fish Audio Studio Web + Proxy CORS actif !" -ForegroundColor Green
Write-Host " URL : ${prefix}index.html" -ForegroundColor Yellow
Write-Host " Fermez cette fenetre pour arreter le serveur." -ForegroundColor Gray
Write-Host "==================================================" -ForegroundColor Cyan

Start-Process "${prefix}index.html"

$mimeTypes = @{
    ".html" = "text/html; charset=utf-8"
    ".css"  = "text/css; charset=utf-8"
    ".js"   = "application/javascript; charset=utf-8"
    ".json" = "application/json; charset=utf-8"
    ".svg"  = "image/svg+xml"
    ".png"  = "image/png"
}

try {
    while ($listener.IsListening) {
        $context = $listener.GetContext()
        $req = $context.Request
        $res = $context.Response

        $res.Headers.Add("Access-Control-Allow-Origin", "*")
        $res.Headers.Add("Access-Control-Allow-Methods", "GET, POST, OPTIONS")
        $res.Headers.Add("Access-Control-Allow-Headers", "Authorization, Content-Type, model")

        try {
            if ($req.HttpMethod -eq "OPTIONS") {
                $res.StatusCode = 204
                $res.Close()
                continue
            }

            $path = $req.Url.AbsolutePath.TrimStart("/")
            if ([string]::IsNullOrWhiteSpace($path)) { $path = "index.html" }

            if ($path -eq "api/tts" -and $req.HttpMethod -eq "POST") {
                $reader = New-Object System.IO.StreamReader($req.InputStream, [System.Text.Encoding]::UTF8)
                try {
                    $bodyText = $reader.ReadToEnd()
                } finally {
                    $reader.Dispose()
                }

                $forward = New-Object System.Net.Http.HttpRequestMessage([System.Net.Http.HttpMethod]::Post, "https://api.fish.audio/v1/tts")
                try {
                    $authHeader = $req.Headers["Authorization"]
                    if (-not [string]::IsNullOrWhiteSpace($authHeader)) {
                        $forward.Headers.TryAddWithoutValidation("Authorization", $authHeader) | Out-Null
                    }
                    $modelHeader = $req.Headers["model"]
                    if (-not [string]::IsNullOrWhiteSpace($modelHeader)) {
                        $forward.Headers.TryAddWithoutValidation("model", $modelHeader) | Out-Null
                    }
                    $forward.Content = New-Object System.Net.Http.StringContent($bodyText, [System.Text.Encoding]::UTF8, "application/json")

                    $upstream = $httpClient.SendAsync($forward).GetAwaiter().GetResult()
                    try {
                        $bytes = $upstream.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()

                        $res.StatusCode = [int]$upstream.StatusCode
                        if ($upstream.Content.Headers.ContentType) {
                            $res.ContentType = $upstream.Content.Headers.ContentType.ToString()
                        } else {
                            $res.ContentType = "application/octet-stream"
                        }
                        $res.ContentLength64 = $bytes.Length
                        $res.OutputStream.Write($bytes, 0, $bytes.Length)
                        $res.Close()
                    } finally {
                        $upstream.Dispose()
                    }
                } finally {
                    $forward.Dispose()
                }
                continue
            }

            $safeRelative = $path -replace "/", "\"
            $fullPath = [System.IO.Path]::GetFullPath((Join-Path $root $safeRelative))
            if (-not $fullPath.StartsWith($root, [System.StringComparison]::OrdinalIgnoreCase) -or -not (Test-Path $fullPath -PathType Leaf)) {
                $res.StatusCode = 404
                $res.Close()
                continue
            }

            $ext = [System.IO.Path]::GetExtension($fullPath).ToLowerInvariant()
            $res.ContentType = if ($mimeTypes.ContainsKey($ext)) { $mimeTypes[$ext] } else { "application/octet-stream" }
            $fileBytes = [System.IO.File]::ReadAllBytes($fullPath)
            $res.StatusCode = 200
            $res.ContentLength64 = $fileBytes.Length
            $res.OutputStream.Write($fileBytes, 0, $fileBytes.Length)
            $res.Close()
        }
        catch {
            try {
                $errBytes = [System.Text.Encoding]::UTF8.GetBytes($_.Exception.Message)
                $res.StatusCode = 502
                $res.ContentType = "text/plain; charset=utf-8"
                $res.ContentLength64 = $errBytes.Length
                $res.OutputStream.Write($errBytes, 0, $errBytes.Length)
                $res.Close()
            } catch {}
        }
    }
}
finally {
    $httpClient.Dispose()
    $listener.Stop()
    $listener.Close()
}
