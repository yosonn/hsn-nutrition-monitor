# 讓 HSN 在自己的電腦跑起來

[回首頁](../README.md) · [下載 ZIP](https://github.com/yosonn/hsn-nutrition-monitor/archive/refs/heads/main.zip) · [故障排除](#遇到問題怎麼辦)

## 第一次安裝

請使用 Windows 10/11 x64 電腦。建議有 16 GB 以上記憶體、15 GB 可用磁碟和 6 GB 以上顯示記憶體。這是依照開發環境給的建議。CPU 也能跑 Ollama，速度取決於記憶體和處理器。首次安裝會上網取得模型與開發套件。

1. [下載原始碼和範例照片](https://github.com/yosonn/hsn-nutrition-monitor/archive/refs/heads/main.zip)，用「解壓縮全部」放到可寫入的資料夾。盡量用短路徑，例如 C:\HSN。打開裡面有 README.md 和 Start-HSN.cmd 的那一層。
2. 請先準備 **[SQL Server Express 或 LocalDB](https://learn.microsoft.com/zh-tw/sql/database-engine/configure-windows/sql-server-express-localdb)**。已裝 SQL Express、預設執行個體或 LocalDB 的人可以直接繼續。使用 Windows 驗證，第一次需有建立資料庫的權限。若 SQL Server 服務停止，先在「服務」中啟動自己的執行個體。
3. 雙擊 **Start-HSN.cmd**。如果尚缺下表中的工具，啟動器會詢問是否使用 WinGet 安裝缺少的項目。輸入 Y 同意後，逐一查看安裝程式提示。遇到需要管理員或授權確認時，請自行閱讀。若電腦原本有舊版，請先更新到下列版本。
4. 保留視窗，等看到網站已啟動，再到 [登入頁](http://127.0.0.1:15905/login) 選擇註冊。帳號請用 3 到 50 個字元，密碼至少 8 碼並包含英文字母及數字。用虛構暱稱和測試餐點即可。

| 工具 | 用途 | 自行安裝 |
|---|---|---|
| PowerShell 7.2 以上 | 讀取設定、建測試庫和管理服務 | [PowerShell 7](https://learn.microsoft.com/zh-tw/powershell/scripting/install/installing-powershell-on-windows) |
| .NET 10 SDK | 建置 Blazor 和兩個 API | [下載 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) |
| Node.js 24 LTS，含 npm | 單張和兩張照片的推論介面 | [Node.js x64](https://nodejs.org/en/download) |
| Ollama | 在本機下載與執行 qwen3-vl:4b-instruct | [Windows 安裝程式](https://ollama.com/download/windows) |

若 WinGet 安裝完仍找不到 PowerShell 7，請重新開啟啟動器。安裝後重開終端機，讓工具路徑生效。**執行時請用一般使用者權限。** 第一次連線到模型庫會下載約 3.4 GB 的 Qwen 模型及約 89 MB 的 DINOv2，另有 NuGet 與 npm 套件。模型下載完，第一次辨識還需要時間載入權重。看到下載進度時請保留視窗，第二次會重用已通過檢查的檔案。

## 上傳照片、做剩食比對、查看分析

1. 打開「拍照上傳」。按「試試雞腿便當的餐前照」或用「相簿」選一張照片。試用照片可以在 [餐前照片](../WEB_HSN/src/WEB_HSN/wwwroot/samples/before.jpg) 和 [餐後照片](../WEB_HSN/src/WEB_HSN/wwwroot/samples/after.jpg) 找到。
2. 辨識期間可切換頁面。看到初步結果後，核對食材、餐別與重量，按「確認並儲存」。單餐分析會自動開始。餐點詳細頁會列出各項營養值。
3. 進入餐點詳情，接著按「上傳剩食照片」。若剛才操作雞腿便當範例，現在選「載入雞腿便當的餐後照」。自己的餐點請用同一份食物的餐後照。把整個容器拍進去，盡量保留餐前的方向和背景。
4. 看看每一項食材剩多少。若模型認錯食材或估錯比例，請在表格修正，再按「儲存剩食紀錄」。先看「原始熱量」「剩食扣除」「淨攝取」三列，確認加減相符。若兩張圖的餐點明顯不同，請重新挑選同一餐的照片。
5. 打開「飲食日誌」，點選當天日期，再按「建立整日分析工作」。本機規則會彙整當天資料。當天只記一份餐點時，整日值應等於那餐扣除剩食的攝取量。再修改剩食時，單餐會重算，當天分析請按「更新整日分析」。

## 隔天要再開

雙擊同一個 Start-HSN.cmd 就能接著用。請保留第一次解壓縮的資料夾。每次執行會產生新的暫時金鑰，舊帳號請重新登入。結束時在啟動視窗按 Ctrl+C，程式會關閉這次建立的服務。原本就在執行的 Ollama 由你自己管理。

## 想先確認環境能不能跑

在專案根目錄開啟 PowerShell 7，使用以下其中一條命令。執行自我檢查前請先關閉上一輪作品集視窗。

~~~powershell
# 安裝、啟動後自動用兩張照片推論，通過後結束
.\Start-HSN.cmd -Check

# 指定本機 SQL Server Express，另開一個測試資料庫
.\Start-HSN.cmd -Server '.\SQLEXPRESS' -Database HSN_PortfolioPractice

# 如果有自己在跑的本機 Ollama，可指定另一個連接埠
.\Start-HSN.cmd -OllamaUrl http://127.0.0.1:11435

# 更新原始碼後重新安裝影像相依套件並發布
.\Start-HSN.cmd -Rebuild
~~~

[自我檢查](../start/verify.ps1) 會測影像 API 授權、錯誤檔案、兩張範例照的真實推論，以及網站登入頁。測試只核對回傳欄位和有效範圍。要核對資料庫裡的餐點，請依上一節操作。

## 啟動器做了哪些事

- [本機啟動](../start/local.ps1) 依照 vision/package-lock.json 安裝套件，下載並核對影像編碼器，發布三個網站專案。初次使用從 Ollama 取得 qwen3-vl:4b-instruct。若已有模型會直接沿用，視窗會列出實際 digest。
- [資料表初始化](../start/database.ps1) 透過 Windows 整合驗證建立 HSN_PortfolioDemo，按 00、90、17、18、19、20、21、22、23、91 的順序執行資料表與參考資料腳本。再次啟動會檢查初始化標記。遇到同名但缺少標記的資料庫時，請用新的 -Database 名稱試跑。
- 網站只聽取 127.0.0.1。每次執行會自動產生登入、工作排程和影像服務的金鑰。影像由本機 Node.js 服務送往本機 Ollama。Blazor 會在資料庫裡保存你確認儲存的餐照和日誌。各專案的執行檔和記錄會放在 .local。
- 文字分析採本機規則。Dify 工作流、外部檢索與展場手機服務可自行配置。這些功能的伺服器、憑證、API 金鑰和資料庫需要另行準備。[展場程式](../Expo.HSN/Program.cs)

| 服務 | 本機位置 | 檢查方法 |
|---|---|---|
| Blazor | http://127.0.0.1:15905 | 登入頁、Blazor JS、MudBlazor JS 與兩張範例照片 |
| 應用 API | http://127.0.0.1:15222 | /healthz |
| 資料 API | http://127.0.0.1:15221 | /healthz |
| 照片比對 | http://127.0.0.1:18081 | /health |
| Ollama | http://127.0.0.1:11434 | /api/tags |

## 遇到問題怎麼辦

| 畫面或訊息 | 先試這一步 |
|---|---|
| 下載後按兩下就關閉 | 確認解壓縮完成。用 PowerShell 7 進入專案根目錄，執行 ./start/local.ps1，保留第一行錯誤訊息。 |
| Windows 擋下從網路下載的指令碼 | 先檢查下載來源和 start 裡的腳本。確認可信後，在檔案內容解除封鎖，或在 PowerShell 7 執行 Get-ChildItem ./start/*.ps1 \| Unblock-File。 |
| SQL Server 登入失敗 | 檢查執行個體名稱、服務狀態、Windows 驗證及建立資料庫權限。只有 LocalDB 時可指定 -Server '(localdb)\MSSQLLocalDB'。 |
| 模型下載中斷 | 確認磁碟空間和網路後重新開啟。可在終端機執行 ollama pull qwen3-vl:4b-instruct 查看訊息。 |
| npm 或 ONNX 載入失敗 | 確認使用 Windows x64 及 Node 24 LTS，查看 .local/vision.err.log。若訊息提到 VCRUNTIME，安裝 [Microsoft Visual C++ x64 執行環境](https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist)。再執行 -Rebuild。 |
| 連接埠被占用 | 先關閉自己啟動的舊作品集，確認上表的本機位置可用。 |
| 認不出照片或等很久 | 先看 .local/vision.err.log，再用 -Check 跑範例。請用清楚的 JPG、PNG 或 WebP，單張上限 12 MB。若記憶體不足，先關閉佔用記憶體的程式。 |
| 營養分析排隊中 | 到「AI 工作」查看狀態，再看 .local 裡核心 API 與應用 API 的記錄。 |
| 換了原始碼，頁面還是舊的 | 重新解壓縮新版 ZIP 到新目錄，或執行 -Rebuild。 |

## 給想看程式的人

在根目錄執行這些命令可分別驗證建置和試算。

~~~powershell
dotnet run --project demo -- 25
dotnet build API_HSN/src/API_HSN
dotnet build API_HSN_DDM/src/API_HSN_DDM
dotnet build WEB_HSN/src/WEB_HSN
dotnet build Expo.HSN
~~~

設定鍵和三個服務的啟動順序都放在 [local.ps1](../start/local.ps1)。如果在不同的終端機手動執行，核心與應用 API 要共用同一組 JWT 和背景工作金鑰。網站指向應用 API，應用 API 指向核心 API。開發時如使用 dotnet run，請帶入正確的靜態資源設定，並在瀏覽器確認相簿按鍵有反應。