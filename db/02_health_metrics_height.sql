/*
    HEALTH_METRICS 新增身高欄位。

    原本身高在整條鏈路上都沒有落腳處：Profile 頁有身高輸入框，前端也會把值傳出來，
    但 HEALTH_METRICS 與 USERS 都沒有對應欄位，所以值一路被丟掉，畫面永遠顯示 "--"。
    BMI 需要身高才能算，因此這個欄位補上之後 BMI 才有意義。

    身高放在 HEALTH_METRICS（而非 USERS）是為了與體重一致：
    兩者都是「某次量測當下的值」，同一個人不同時間點可以不同。

    可重複執行。
*/

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.HEALTH_METRICS') AND name = N'HEIGHT'
)
BEGIN
    ALTER TABLE dbo.HEALTH_METRICS ADD HEIGHT decimal(5,1) NULL;
    PRINT 'dbo.HEALTH_METRICS.HEIGHT 已新增';
END
ELSE
BEGIN
    PRINT 'dbo.HEALTH_METRICS.HEIGHT 已存在，略過';
END
GO
