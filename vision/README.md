# 一張餐照在電腦裡走過哪些步驟

[啟動指南](../docs/setup.md) · [實驗結果](../docs/evaluation.md) · [服務入口](server.cjs)

使用者選好照片後，網站把影像傳給本機應用 API，再由 Node.js 把影像縮小、旋轉到正確方向。每次啟動會產生新的服務金鑰。影像服務只在 127.0.0.1 接收本機請求。

## 便當裡有哪些食材

[單張餐照分析](foodnet-taiwan-vision.cjs) 先整理照片，將圖像與食材問題送給本機 Ollama 上的 qwen3-vl:4b-instruct。餐名、食材、重量和不確定的地方會分開處理。湯麵、肉類和配菜還會依畫面特徵觸發額外檢查。

[局部食材覆核](foodnet-ingredient-evidence.cjs) 把同一張照片送進 DINOv2，提取 336 × 336 圖像的局部特徵。團隊訓練的分類器從這些特徵找出可能漏掉的配菜、容易混淆的餐名和局部食材，最後由臺灣食物詞彙與覆核邏輯整理結果。

照片辨識服務把餐名、食材、估重及提醒交給 .NET。應用服務再查本機營養參考資料，允許使用者修正估值。營養素缺值會保留，模型沒有看到的項目需要人工確認。

## 白飯只剩幾口，要扣掉多少

[雙照片比對](foodnet-leftover-vision.cjs) 接收餐前、餐後兩張照片和餐前確認的食材清單。若兩張照片疑似不同餐點，前端會提示重新確認。能夠比對時，服務依序回傳每種食材的剩餘百分比。使用者確認後，.NET 會從原始餐點扣除各食材營養，再更新這餐的分析。

## 模型從哪裡取得

| 檔案 | 來源與用途 |
| --- | --- |
| [qwen3-vl:4b-instruct](https://ollama.com/library/qwen3-vl:4b-instruct) | 由 Ollama 拉取，在本機執行單圖與雙圖推論。採用模型發布者的 Apache 2.0 授權。啟動視窗顯示實際安裝的版本指紋。 |
| [DINOv2 視覺編碼器](https://huggingface.co/onnx-community/dinov2-with-registers-small) | 由啟動器從 Hugging Face 下載 [ONNX 檔](https://huggingface.co/onnx-community/dinov2-with-registers-small/resolve/main/onnx/model.onnx)。對照 [model.json](model.json) 中的 SHA-256。來源見 [Meta DINOv2](https://github.com/facebookresearch/dinov2)。 |
| cues.onnx、p1.onnx、p2.onnx、p4.onnx、regions.onnx、taiwan101.onnx | 團隊訓練的局部食材、菜名、配菜及區域分類器。隨 ZIP 附上，啟動時以 [weights.json](weights.json) 逐檔檢查。 |
| [套件版本](package-lock.json) | 由 npm ci 安裝 sharp、busboy 和 onnxruntime-node。ONNX 推論用 CPU，Ollama 會依電腦調度視覺模型。 |

團隊使用 FoodSeg103、CMIngre、臺灣餐點和小組標記的照片訓練或驗證分類器。[FoodSeg103](https://xiongweiwu.github.io/foodseg103.html) · [CMIngre](https://huggingface.co/datasets/huzimu/CMIngre)

局部食材分類器使用的 [CMIngre](https://huggingface.co/datasets/huzimu/CMIngre) 標示為 CC BY-NC 4.0。原始圖片和標註由各作者保有權利。請依各資料集的使用條件使用研究成果。相簿範例為團隊展示用的模擬餐照。辨識時不會將樣本檔名、帳戶或食物標準答案加入提示詞。

## API 介面

| 路徑 | 輸入 | 如何檢查 |
| --- | --- | --- |
| GET /health | 本機狀態 | 服務啟動、局部模型載入及 Ollama 標籤 |
| POST /predict | multipart，image 一張照片 | 食材清單、餐名、估重及待覆核資訊 |
| POST /predict-leftover | multipart，before、after 兩張照片和 foods JSON 陣列 | 同餐判斷、總剩餘比例和各食材的剩餘比例 |

啟動器使用隨機金鑰進行內部呼叫。自我檢查會實際送檔，請在專案根目錄執行 `pwsh -File ./start/local.ps1 -Check`。大模型請求會排隊，避免同時搶用 GPU。每次推論只連本機，請使用示範食材或自有的非敏感照片。
