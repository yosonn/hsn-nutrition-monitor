# HSN · 居家智慧營養監測系統

[![.NET 10 建置與剩食試算](https://github.com/yosonn/hsn-nutrition-monitor/actions/workflows/build.yml/badge.svg)](https://github.com/yosonn/hsn-nutrition-monitor/actions/workflows/build.yml)

**國立東華大學資訊管理學系｜第十組｜畢業專題發表 第三名佳作**

雞腿便當吃完了主菜，白飯還剩四分之一。飲食日誌該記多少熱量？

我們讓使用者先拍下整餐，修正 AI 辨識的食材與份量，餐後再拍一次。系統依各食材剩下的量計算攝取，並把結果帶回飲食日誌、單餐分析和每日統計。使用者也能依過敏原、用藥與飲食限制查看提醒。

[執行計算範例](#試算一份便當) · [開發環境安裝](docs/setup.md) · [辨識實驗與取捨](docs/evaluation.md) · [團隊開發歷程](docs/team.md)

| 選擇餐點 | 確認照片 | 比對個人設定 |
|:---:|:---:|:---:|
| <img src="docs/images/m-start.png" width="215" alt="手機版選擇餐點"> | <img src="docs/images/m-ready.png" width="215" alt="上傳步驟與開始辨識按鈕"> | <img src="docs/images/egg-warning.png" width="310" alt="以模擬設定呈現雞蛋過敏警示"> |

## 一份便當如何變成飲食紀錄

1. **看得見的食材**。影像模型先提出候選，系統再覆核容易混淆的食材。例如一碗湯裡的白色配料可能是蛋、蒜頭或豆腐。使用者可修改品名、食材、重量與六項營養。
2. **吃進去的量**。餐前與餐後影像一起比對。雞腿吃完、飯剩四分之一時，只扣掉剩下的飯。使用者可在日誌重新調整比例，系統依餐前值重算。
3. **跟自己有關的提醒**。把確認後的食材和個人檔案比對。單餐分析在背景執行，整日分析由使用者觸發。歷史日誌可搭配趨勢、目標、食譜與警示查看。

![餐前便當的食材確認畫面](docs/images/chicken-preview.png)

### 雞腿便當的實際操作畫面

在這筆測試紀錄中，系統估計整份便當有 **684 大卡**。餐後留下 114.5 克食物，估計剩下 124.64 大卡。日誌記下 **559.36 大卡**，同時更新蛋白質、碳水化合物、脂肪、鈉與膳食纖維。展開食材明細，就能追溯這次扣除了哪些食物。

![飲食日誌顯示便當照片、六項營養、剩食與淨攝取量](docs/images/meal-net.png)

## 試算一份便當

安裝 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)，從 GitHub 選 **Code → Download ZIP**，解壓縮後在含有 README.md 的目錄開啟終端機。

```sh
dotnet run --project demo -- 25
```

為了方便手算驗證，這個範例另用一份 500 大卡的合成便當，直接呼叫系統的 [剩食計算程式](Shared/LeftoverAmounts.cs)。雞腿全吃完、白飯剩 25%，攝取量為 **430 大卡、28.75 克蛋白質、46.5 克碳水、13.75 克脂肪、399 毫克鈉、0.75 克纖維**。把 25 改成 0 或 100，就能比較吃完整份或留下全部白飯時的差異。這段程式可獨立執行，免資料庫和 GPU。

## 在瀏覽器操作

[下載作品集 ZIP](https://github.com/yosonn/hsn-nutrition-monitor/archive/refs/heads/main.zip) 後，按照 [Windows 本機安裝指南](docs/setup.md) 建置專案、建立練習資料庫並啟動三個服務。打開 [登入頁](http://127.0.0.1:15905/login)，註冊虛構帳號，接著查看個人檔案、飲食日誌與營養目標。要用自己的餐照，再加上 [影像服務設定](docs/setup.md#4-接入影像模型)。

## 系統架構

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

## 從辨識錯誤到發表版

我們發現水餃配湯容易漏掉主食，雞湯裡的蒜頭也可能被判成蛋。錯誤的食材會一路影響營養估算和過敏警示。團隊以臺灣餐食照片檢查錯誤，引入局部影像分類器，再用封存的測試集比較。

在 122 張符合評估條件的測試照片上，食材 micro-F1 從 **61.81% 提升到 63.33%**。舊照片中仍有部分個案退步。評測紀錄說明如何解讀這個數字，以及哪些情況需要人工檢查。[查看實驗方法與結果](docs/evaluation.md)

## 版本與使用範圍

這份作品集依畢業發表封存版整理。三層網站、手機服務、資料表與覆核程式可供閱讀及建置。影像服務、模型權重、展場憑證和訓練照片需要另行準備。[安裝與功能依賴](docs/setup.md)

營養值為估算。影像可能漏掉過敏原與調味料，用藥及飲食建議請向醫師、藥師或營養師確認。示例使用模擬情境。

本專題由國立東華大學資管系第十組共同完成。Bootstrap 等第三方元件依各自授權使用。
