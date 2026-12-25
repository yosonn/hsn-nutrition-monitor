#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$Server,
    [ValidatePattern('^HSN_Portfolio[A-Za-z0-9_]{0,32}$')][string]$Database = 'HSN_PortfolioDemo',
    [ValidatePattern('^http://127\.0\.0\.1:\d{2,5}$')][string]$OllamaUrl='http://127.0.0.1:11434',
    [switch]$NoBrowser,
    [switch]$Check,
    [switch]$Rebuild
)
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
Set-Location (Split-Path $PSScriptRoot)
$root=$PWD.Path
if (-not $IsWindows -or [Runtime.InteropServices.RuntimeInformation]::OSArchitecture -ne 'X64') {
    throw 'This launcher requires Windows x64.'
}
. "$PSScriptRoot/database.ps1"
$state=Join-Path $root '.local'
New-Item -ItemType Directory $state -Force | Out-Null
$processes = [System.Collections.Generic.List[System.Diagnostics.Process]]::new()
$webUrl='http://127.0.0.1:15905'
$visionPort=18081
$model='qwen3-vl:4b-instruct'
$projects=@('API_HSN','API_HSN_DDM','WEB_HSN')
function Run-Tool($File,[string[]]$Arguments) {
    & $File @Arguments | Out-Host
    if ($LASTEXITCODE -ne 0) {throw "執行失敗 $File $($Arguments[0])，代碼 $LASTEXITCODE"}
}
function Start-Component($name,$program,$params,$cwd) {
    $running=Start-Process -FilePath $program -ArgumentList $params -WorkingDirectory $cwd -PassThru -NoNewWindow -RedirectStandardOutput "$state/$name.out.log" -RedirectStandardError "$state/$name.err.log"
    $processes.Add($running)
    return $running
}
function Wait-Ready($process,$url,$seconds=65) {
    $watch=[Diagnostics.Stopwatch]::StartNew()
    do {
        if ($process -and $process.HasExited) {throw "服務提前結束，請檢查 .local 記錄 $url"}
        try {
            $response=Invoke-WebRequest $url -TimeoutSec 4 -NoProxy -SkipHttpErrorCheck
            if ($response.StatusCode -eq 200 -and $response.RawContentLength -gt 0) {return}
        } catch [System.Net.Http.HttpRequestException] { }
        catch [System.OperationCanceledException] { }
        catch [System.TimeoutException] { }
        Start-Sleep -Milliseconds 550
    } while ($watch.Elapsed.TotalSeconds -lt $seconds)
    throw "啟動逾時 $url，請檢查 .local 記錄與可用記憶體"
}
function Save-Encoder {
    $out=Join-Path $root 'vision/encoder.onnx'
    $expected=(Get-Content vision/model.json -Raw |ConvertFrom-Json).encoder
    if ((Test-Path $out) -and (Get-FileHash $out).Hash -eq $expected) {return}
    Write-Host '下載 DINOv2 影像編碼器（約 89 MB）'
    $url='https://huggingface.co/onnx-community/dinov2-with-registers-small/resolve/main/onnx/model.onnx'
    Run-Tool curl.exe @('-fLSs','--retry','3','--proto','=https','--proto-redir','=https','-o',"$out.partial",$url)
    if ((Get-FileHash "$out.partial").Hash -ne $expected) {throw 'DINOv2 檔案校驗失敗，請檢查網路及模型版本'}
    [IO.File]::Move("$out.partial",$out,$true)
}
function Ensure-Model {
    $env:OLLAMA_HOST=$OllamaUrl.Replace('http://','')
    $env:OLLAMA_NO_CLOUD='1'
    $env:OLLAMA_NUM_PARALLEL='1'
    $env:OLLAMA_MAX_LOADED_MODELS='1'
    try { $models=Invoke-RestMethod "$OllamaUrl/api/tags" -NoProxy -TimeoutSec 4 }
    catch {
        Write-Host '啟動本機 Ollama'
        $ollamaProcess=Start-Component ollama ollama.exe @('serve') $root
        Wait-Ready $ollamaProcess "$OllamaUrl/api/tags" 150
        $models=Invoke-RestMethod "$OllamaUrl/api/tags" -NoProxy -TimeoutSec 5
    }
    if ($model -notin $models.models.name) {
        Write-Host "初次下載 $model，請保留此視窗"
        Run-Tool ollama.exe @('pull',$model)
        $models=Invoke-RestMethod "$OllamaUrl/api/tags" -NoProxy -TimeoutSec 5
        if ($model -notin $models.models.name){throw "找不到 $model"}
    }
    $tag=$models.models | Where-Object name -eq $model |Select-Object -First 1
    Write-Host "使用 $model   $($tag.digest)"
}
function Build-Portfolio {
    $signature=Get-FileHash vision/package-lock.json |Select-Object -ExpandProperty Hash
    $stamp="$state/npm.txt"
    if ($Rebuild -or !(Test-Path vision/node_modules/sharp) -or !(Test-Path vision/node_modules/onnxruntime-node) -or !(Test-Path $stamp) -or (Get-Content $stamp -Raw).Trim() -ne $signature) {
        Run-Tool npm.cmd @('ci','--prefix','vision','--ignore-scripts','--no-audit','--no-fund','--include=optional')
        Set-Content $stamp $signature
    }
    Save-Encoder
    foreach ($entry in Get-Content vision/weights.json -Raw | ConvertFrom-Json) {
        $file=Join-Path 'vision' $entry.name
        if (!(Test-Path -LiteralPath $file) -or (Get-FileHash -LiteralPath $file).Hash -ne $entry.sha256) {
            throw "缺少或損毀的分類器 $file，請從 GitHub 重新解壓縮完整 ZIP。"
        }
    }
    $inputs=Get-ChildItem -Path ($projects+@('Shared','workflows','db','Directory.Build.targets','NuGet.Config')) -Recurse -File |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj|logs|uploads)[\\/]' } | Sort-Object FullName
    $fingerprints=$inputs | ForEach-Object { $_.FullName.Substring($root.Length) + ':' + (Get-FileHash -LiteralPath $_.FullName).Hash }
    $sourceHash=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes(($fingerprints -join '|'))))
    foreach ($project in $projects) {
        $dest="$state/$project"
        if ($Rebuild -or !(Test-Path "$dest/$project.dll") -or !(Test-Path "$dest/.ready") -or (Get-Content "$dest/.ready" -Raw).Trim() -ne $sourceHash) {
            Write-Host "發布 $project"
            Run-Tool dotnet @('publish',"$project/src/$project",'-c','Release','-o',$dest,'--nologo','-v:minimal')
            Set-Content "$dest/.ready" $sourceHash
        }
    }
}
function Start-Site($project,$port,$probe) {
    $url="http://127.0.0.1:$port"
    $svc=Start-Component $project dotnet @("$project.dll",'--urls',$url) "$state/$project"
    Wait-Ready $svc "$url/$probe"
    Write-Host "已啟動 $project $url"
    return $url
}
$lock=[IO.File]::Open("$state/launch.lock",'OpenOrCreate','ReadWrite','None')
try {
    $missing=@('dotnet','node','npm.cmd','ollama.exe','curl.exe')|Where-Object {!(Get-Command $_ -ErrorAction SilentlyContinue)}
    if ($missing) {throw "請先安裝 $missing，再重開視窗。詳見 docs/setup.md"}
    if (!((dotnet --list-sdks) -match '^10\.')){throw '需要 .NET 10 SDK'}
    if ([version](node -p 'process.versions.node') -lt [version]'22.12.0'){throw '請安裝 Node.js 24 LTS'}
    if (!$Server) {
        if (Get-Service 'MSSQL$SQLEXPRESS' -ErrorAction SilentlyContinue) {$Server='.\SQLEXPRESS'}
        elseif (Get-Command sqllocaldb -ErrorAction SilentlyContinue) {$Server='(localdb)\MSSQLLocalDB'}
        elseif (Get-Service 'MSSQLSERVER' -ErrorAction SilentlyContinue) {$Server='localhost'}
        else {throw '請先安裝 SQL Server Express 或 LocalDB，詳見 docs/setup.md'}
    }
    foreach($port in 15221,15222,15905,$visionPort) {
        $listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,$port)
        try {$listener.Start()}catch{throw "連接埠 $port 使用中，請先關閉舊的啟動視窗。"}finally{$listener.Stop()}
    }
    $env:OLLAMA_HOST=$OllamaUrl.Replace('http://','')
    $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
    Write-Host '[1/4] 準備影像套件、權重和三個網站專案'
    Build-Portfolio
    Write-Host '[2/4] 確認本機模型'
    Ensure-Model
    Write-Host '[3/4] 初始化測試資料庫'
    Initialize-Portfolio
    Write-Host '[4/4] 啟動本機服務'
    $db=$Database
    $env:ASPNETCORE_ENVIRONMENT='Production'
    $env:ASPNETCORE_URLS=$null
    $env:ASPNETCORE_HTTP_PORTS=$null
    $env:DOTNET_ENVIRONMENT='Production'
    $env:HSN_BOOTSTRAP_ADMIN_USERNAME=$null
    $env:HSN_EXPO_DESK='0'
    $env:Portfolio__Samples='true'
    $env:HSN_OLLAMA_URL=$OllamaUrl
    $env:HSN_FOOD_POINTS='0'
    $env:HSN_INGREDIENT_MODEL=(Resolve-Path vision).Path
    $env:HSN_INGREDIENT_STRICT='1'
    $env:HSN_VISION_PORT="$visionPort"
    $env:QWENVLM_API_KEY=[Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
    $env:ConnectionStrings__DefaultConnection = "Server=$server;Database=$db;Integrated Security=True;TrustServerCertificate=True"
    $env:JwtSettings__SecretKey = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
    $env:JwtSettings__Issuer = 'HSN-Local'
    $env:JwtSettings__Audience = 'HSN-Client'
    $env:JwtSettings__ExpirationHours = '8'
    $env:HSN_WORKER_KEY = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
    $env:AiJobs__EnableLocalWorker = 'true'
    $env:AiJobs__LocalRulesOnly = 'true'
    $env:QwenVlm__BaseUrl="http://127.0.0.1:$visionPort"
    $env:QwenVlm__ApiKeyHeader='x-api-key'
    $env:QwenVlm__Mode='legacy_predict'
    $env:QwenVlm__TimeoutSeconds='260'
    $vision=Start-Component vision node.exe @('vision/server.cjs') $root
    Wait-Ready $vision "http://127.0.0.1:$visionPort/health" 120
    $env:HSN_SERVICE_DOMAIN=Start-Site 'API_HSN' 15221 'healthz'
    $env:HSN_SERVICE_DOMAIN=Start-Site 'API_HSN_DDM' 15222 'healthz'
    $null=Start-Site 'WEB_HSN' 15905 'login'
    foreach ($file in '_framework/blazor.web.js','_content/MudBlazor/MudBlazor.min.js','samples/before.jpg','samples/after.jpg') {
        Wait-Ready $null "$webUrl/$file" 6
    }
    if (!$Check) { Write-Host "請開啟 $webUrl/login，使用虛構帳號。按 Ctrl+C 結束本次執行。" }
    if ($Check) {
        & "$PSScriptRoot/verify.ps1" -WebUrl $webUrl -VisionPort $visionPort
    } else {
        if (!$NoBrowser) { Start-Process "$webUrl/login" }
        while ($true) {
            foreach($child in $processes){ if ($child.HasExited){throw "服務中斷，請查看 .local 記錄"} }
            Start-Sleep 2
        }
    }
} finally {
    for ($i=$processes.Count-1;$i -ge 0;$i--){
        $child=$processes[$i]
        if (!$child.HasExited){$child.Kill($true);[void]$child.WaitForExit(5000)}
        $child.Dispose()
    }
    $lock.Dispose()
}
