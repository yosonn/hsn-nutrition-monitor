# HSN · 居家智慧營養監測系統

[![.NET 10 建置與剩食試算](https://github.com/yosonn/hsn-nutrition-monitor/actions/workflows/build.yml/badge.svg)](https://github.com/yosonn/hsn-nutrition-monitor/actions/workflows/build.yml)

國立東華大學資訊管理學系｜第十組｜畢業專題發表 第三名佳作

雞腿吃完了，飯還剩一些。這餐要記整份便當的熱量嗎？

我們做了一本可以拍兩次照片的飲食日誌。第一張拍剛拿到的便當，第二張拍吃完後的餐盒。系統把兩張照片放在一起比對，讓你逐項確認剩下多少飯、肉和菜，再計算這餐吃進去的營養。

**關於這份程式碼**　我們在團隊的 HSN 專案一起開發，發表後才把成果整理到這裡。這個公開版可以在自己的電腦上跑完拍照、記剩食和營養分析。這裡的提交紀錄從整理作品集開始，早期開發過程可以看[團隊開發紀錄](docs/team.md)。

[安裝與啟動](docs/setup.md)　·　[辨識評測](docs/evaluation.md)　·　[開發歷程](docs/team.md)　·　[驗收紀錄](docs/verification.md)

**想直接試？** [下載 ZIP](https://github.com/yosonn/hsn-nutrition-monitor/archive/refs/heads/main.zip)，解壓縮後雙擊 `Start-HSN.cmd`。[第一次安裝請先看這裡](docs/setup.md#第一次安裝)

## 先看一份便當的紀錄

| 餐前 | 餐後 |
| :---: | :---: |
| <img src="WEB_HSN/src/WEB_HSN/wwwroot/samples/before.jpg" width="325" alt="白飯、雞腿、蛋與配菜"> | <img src="WEB_HSN/src/WEB_HSN/wwwroot/samples/after.jpg" width="325" alt="餐盒裡還有幾口飯、一些菜和骨頭"> |

系統先認出雞腿、白飯、煎蛋和配菜。你可以改掉看錯的食材，也可以把估計重量換成實際秤重。儲存後，照片、份量和營養估算會一起寫進日誌。

![餐前便當的食材確認畫面](docs/images/chicken-preview.png)

餐後，把剩下的白飯和配菜分開算。如果只剩下白飯，系統會保留雞腿的蛋白質，單獨扣掉剩飯的營養。雞骨頭、醬汁或被遮住的配菜都容易看錯，所以每一項比例都能修改。

這張截圖是發表時留下的日誌。整份便當估計 **684 大卡**，剩下的食物估計有 **124.64 大卡**，最後記進日誌的是 **559.36 大卡**。你也能看到蛋白質、碳水、脂肪、鈉和膳食纖維怎麼跟著變。

![飲食日誌顯示便當照片、六項營養、剩食與淨攝取量](docs/images/meal-net.png)

另一筆用下載版跑的 [實測紀錄](docs/verification.md) 也保留了每一步的數字。只要把重量或剩飯比例改掉，日誌就會跟著變。每次試用時，請核對同一筆餐點儲存前後的差額。

## 在自己的電腦試一次

完整版使用 **Windows x64**。建議準備 16 GB 以上記憶體、至少 15 GB 可用空間，以及可用的 SQL Server Express 或 LocalDB。第一次啟動需要網路下載套件和模型。缺少 PowerShell 7、.NET 10 SDK、Node.js 或 Ollama 時，啟動器會先詢問你要不要用 WinGet 安裝。模型在本機處理照片，支援 NVIDIA GPU，只有 CPU 時會等得比較久。

1. [下載 ZIP](https://github.com/yosonn/hsn-nutrition-monitor/archive/refs/heads/main.zip)，完整解壓縮到可寫入的資料夾，例如 C:\HSN。先看 [首次安裝清單](docs/setup.md#第一次安裝)。
2. 雙擊 **Start-HSN.cmd**。視窗會顯示安裝進度。四個服務通過檢查後，瀏覽器會開啟[本機登入頁](http://127.0.0.1:15905/login)。
3. 用虛構帳號註冊，進入「拍照上傳」。按「試試雞腿便當的餐前照」，或從相簿選自己的餐照。等食材和重量出現，確認後儲存。
4. 點進剛存的那一餐，選「上傳剩食照片」。如果用的是範例，按「載入雞腿便當的餐後照」。核對各項比例後儲存。
5. 等本餐分析更新，回到「飲食日誌」點選當天日期，再按「建立整日分析工作」。如果那天只記了這一餐，兩邊的熱量應該相同。

想先看計算怎麼做，只要安裝 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)，在解壓縮後的專案目錄執行以下指令。

~~~sh
dotnet run --project demo -- 25
~~~

為了方便手算驗證，這個範例另用一份 500 大卡的合成便當，直接呼叫系統的 [剩食計算程式](Shared/LeftoverAmounts.cs)。雞腿全吃完、白飯剩 25%，攝取量為 **430 大卡、28.75 克蛋白質、46.5 克碳水、13.75 克脂肪、399 毫克鈉、0.75 克纖維**。把 25 改成 0 或 100，就能比較吃完整份或留下全部白飯時的差異。這段程式可獨立執行，免資料庫和 GPU。

## 從餐照到飲食提醒

| 選一份餐點 | 確認上傳 | 查看過敏提醒 |
|:---:|:---:|:---:|
| <img src="docs/images/m-start.png" width="215" alt="手機版選擇餐點"> | <img src="docs/images/m-ready.png" width="215" alt="上傳步驟與開始辨識按鈕"> | <img src="docs/images/egg-warning.png" width="310" alt="以模擬設定呈現雞蛋過敏警示"> |

網站會用個人檔案裡的過敏原、用藥和飲食限制比對食材。例如，兩個人選了同一份便當，登記雞蛋過敏的人就會多看到一則跟煎蛋有關的提醒。上面是手機來賓畫面，下載版預設啟動個人日誌網站。想試提醒，請在個人檔案裡選一項模擬設定，再傳照片。

```mermaid
flowchart LR
  web["Blazor 網站"] --> ddm["應用 API · 辨識與分析排程"]
  ddm --> core["核心 API · 身分與日誌"]
  core --> sql[("SQL Server")]
  ddm --> vision["影像服務 · Qwen3-VL + DINOv2"]
  ddm --> local["本機規則分析"]
  ddm -. 選配 .-> dify["Dify 工作流與知識檢索"]
  mobile["手機來賓網頁"] --> expo["Expo.HSN · 獨立工作階段"]
  expo --> vision
  expo --> rules["共用計算與飲食規則"]
  ddm --> rules
```

| 想了解的問題 | 對應程式 |
| --- | --- |
| 如何上傳、確認餐點和查看趨勢？ | [Blazor 與 MudBlazor 介面](WEB_HSN/src/WEB_HSN/Components/Pages) |
| 如何處理辨識回覆和排程分析？ | [應用服務與背景工作器](API_HSN_DDM/src/API_HSN_DDM/Services) |
| 如何保留分析歷史、管理帳號和儲存每餐？ | [核心服務](API_HSN/src/API_HSN/Services) · [SQL 結構](db) |
| 如何找出可能看錯的配菜？ | [視覺覆核程式](vision) |
| 如何處理剩食和食藥提醒？ | [共用邏輯](Shared) · [規則資料](db/91_seed_food_safety.sql) |
| 如何讓來賓在攤位區網體驗？ | [手機服務](Expo.HSN) |

## 我們怎麼決定要多做一次食材覆核

一盤水餃旁邊放了湯，模型有時只會說出湯名。這種錯誤會漏算整份主食。另一種情況是把蒜頭看成蛋，讓使用者收到多餘的過敏提醒。團隊把食材拆開評分，才能查出模型多說了什麼，又漏掉了什麼。

在同一批 122 張測試照片上，加上局部影像覆核後，食材 micro-F1 從 **61.81% 提升到 63.33%**。在另一批 800 張舊案例裡，23 張改善、23 張退步、754 張持平。完整紀錄列出測試方式與限制，方便對照不同版本的取捨。[看實驗紀錄](docs/evaluation.md)

## 這個版本包含什麼

- 影像辨識、餐前餐後比對、六項營養、個人飲食提醒和單餐、整日分析都能在本機操作。文字建議預設由本機規則產生。
- 視覺模型使用 Qwen3-VL 4B。DINOv2 負責擷取局部特徵，搭配團隊訓練的分類器覆核食材。[模型來源與下載方式](vision/README.md)
- Dify 工作流、知識庫和手機展場服務有額外的設定需求。[部署與常見問題](docs/setup.md) · [實測紀錄](docs/verification.md)

營養值為估算。影像可能漏掉過敏原與調味料，用藥及飲食建議請向醫師、藥師或營養師確認。示例使用模擬情境。

本專題由國立東華大學資管系第十組共同完成。Bootstrap 等第三方元件依各自授權使用。