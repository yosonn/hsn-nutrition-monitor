# 在自己的電腦執行 HSN

從 GitHub 的 Code 選單下載 ZIP，解開後進入含有 Shared 和 WEB_HSN 的目錄。以下使用 Windows、PowerShell 7.2 以上、.NET 10 SDK、SQL Server Developer 或 Express，以及含 sqlcmd 的 SQL Server 命令列工具。初次還原需要連線到 NuGet。

| 想試什麼 | 需要的環境 |
| --- | --- |
| 便當剩食試算 | .NET 10 SDK |
| 個人資料、手動記餐及日誌 | SDK、SQL Server、核心 API、應用 API、Blazor 網站 |
| 單餐與整日規則分析 | 另啟用應用 API 內建的本機工作器 |
| 照片辨識 | 另備相容的影像推論服務 |
| 展場手機拍照、來賓操作 | 額外的展場網路、有效憑證、手機服務與影像端點 |

## 1. 先確認程式可以建置

在專案根目錄執行。範例內建檢查全吃完、剩下全部白飯、部分剩食及缺值的案例。

```powershell
dotnet --version
dotnet run --project demo -- 25
dotnet build API_HSN/src/API_HSN
dotnet build API_HSN_DDM/src/API_HSN_DDM
dotnet build WEB_HSN/src/WEB_HSN
dotnet build Expo.HSN
```

## 2. 準備空白資料庫

在本機 SQL Server 建立全新的練習資料庫。範例使用 Windows 驗證與 SQL Server Express。使用預設執行個體時，請將伺服器改成 localhost。僅在全新資料庫執行初始化，使用虛構帳號。

```powershell
$server = '.\SQLEXPRESS'
sqlcmd -S $server -E -C -b -Q 'CREATE DATABASE [HSN_Portfolio]'
if ($LASTEXITCODE -ne 0) { throw '請確認 SQL Server 可用且資料庫名稱尚未使用' }
$files = Get-ChildItem db/*.sql | Sort-Object Name
foreach ($prefix in @('00','90','17','18','19','20','21','22','23','91')) {
    $script = @($files | Where-Object { $_.Name.StartsWith($prefix + '_') })
    if ($script.Count -ne 1) { throw "請檢查 SQL 檔案 $prefix" }
    sqlcmd -S $server -E -C -d HSN_Portfolio -b -f 65001 -i $script[0].FullName
    if ($LASTEXITCODE -ne 0) { throw "初始化失敗 $prefix" }
}
```

00 已整合早期的表結構，90 匯入參考資料，17～23 補上校內功能，91 建立食材與用藥規則。第一次建置請依此順序。

## 3. 在同一個終端機啟動三層網站

以下指令使用上一段設定的 $server。每次執行會產生新的暫時金鑰，三個程序共用本輪設定。重新啟動整組後需重新登入。請將服務限於本機，使用測試帳號。

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__DefaultConnection = "Server=$server;Database=HSN_Portfolio;Integrated Security=True;TrustServerCertificate=True"
$env:JwtSettings__SecretKey = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
$env:JwtSettings__Issuer = 'HSN-Local'
$env:JwtSettings__Audience = 'HSN-Client'
$env:JwtSettings__ExpirationHours = '8'
$env:HSN_WORKER_KEY = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
$env:AiJobs__EnableLocalWorker = 'true'
$env:AiJobs__LocalRulesOnly = 'true'
$env:HSN_SERVICE_DOMAIN = 'http://127.0.0.1:15221'
$core = Start-Process dotnet -ArgumentList 'run --project API_HSN/src/API_HSN --no-build --no-launch-profile --urls http://127.0.0.1:15221' -PassThru
$ddm = Start-Process dotnet -ArgumentList 'run --project API_HSN_DDM/src/API_HSN_DDM --no-build --no-launch-profile --urls http://127.0.0.1:15222' -PassThru
$env:HSN_SERVICE_DOMAIN = 'http://127.0.0.1:15222'
dotnet run --project WEB_HSN/src/WEB_HSN --no-build --no-launch-profile --urls http://127.0.0.1:15905
```

PowerShell 7.2 以上支援這段指令使用的金鑰產生方法。看到三個視窗都顯示 Now listening 後，在瀏覽器開啟 [本機網站](http://127.0.0.1:15905/)。結束時到各自的視窗按 Ctrl+C。

按「註冊」並使用虛構帳號。第一次登入後開啟 [飲食日誌](http://127.0.0.1:15905/diet-log)，新帳號會從空白資料開始。設定每日目標後可查看個人檔案及趨勢。需要上傳照片時，請依下一節準備視覺服務。

若網站顯示連線失敗，在另一個 PowerShell 視窗執行以下命令。兩個 API 正常時都會回傳 200。若其中一個失敗，先看對應的終端機是否有資料庫或金鑰設定錯誤。重新啟動時要再次執行第 3 節的全部指令，讓兩個 API 使用相同金鑰。

~~~powershell
(Invoke-WebRequest http://127.0.0.1:15221/healthz).StatusCode
(Invoke-WebRequest http://127.0.0.1:15222/healthz).StatusCode
~~~

## 4. 接入影像模型

要試照片辨識，先在自己的機器備好支援圖片的模型服務。在啟動應用 API 之前加入以下環境變數。模型名稱要使用該服務實際提供的代號。只使用非敏感餐照。

```powershell
$env:QwenVlm__Mode = 'openai_compatible'
$env:QwenVlm__BaseUrl = 'http://127.0.0.1:11434'
$env:QwenVlm__Model = 'qwen3-vl:4b'
```

這條路徑使用 /v1/chat/completions。用一張光線清楚的照片檢查餐名、食材和估重，再修改與儲存。模型下載、可用的模型別名及影像格式由提供端決定。

發表版額外使用本機影像服務，選用 legacy_predict 模式。它需要單張 /predict 及雙張 /predict-leftover 兩個介面。雙張比對傳入 before、after 和 foods。請參考 [辨識介面實作](../API_HSN_DDM/src/API_HSN_DDM/Services/QwenVlmImageRecognitionProvider.cs) 和 [覆核模組](../vision)。此處提供辨識邏輯，重現發表版還需要推論主程式、相符的 ONNX 權重和執行環境。只有相容聊天 API 時，剩食可從手動比例範例開始。

## 5. 可選服務及驗證範圍

Dify 需要自行建立工作流、配置金鑰並準備可追溯的知識庫。發表設定採本機規則模式。手機服務另有展場網卡、HTTPS、網域與樣本準備條件，可從 [入口](../Expo.HSN/Program.cs) 閱讀。單機操作使用上面的網站即可。

作品集版已用 .NET 10、SQL Server Express 與虛構帳號驗證建置、初始化、兩個 API 的健康端點、註冊及登入首頁。影像推論、雙照片比較、Dify 及手機展場需要另外配置。
