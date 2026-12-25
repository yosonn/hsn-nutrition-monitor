/*
    DIET_LOGS 新增餐點重量欄位。

    前端的「辨識後確認儲存」流程會送 foodWeight（公克），但 DIET_LOGS 沒有對應欄位，
    值一路被丟掉。營養量的換算需要重量，因此補上。

    可重複執行。
*/

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.DIET_LOGS') AND name = N'FOOD_WEIGHT'
)
BEGIN
    ALTER TABLE dbo.DIET_LOGS ADD FOOD_WEIGHT decimal(6,1) NULL;
    PRINT 'dbo.DIET_LOGS.FOOD_WEIGHT 已新增';
END
ELSE
BEGIN
    PRINT 'dbo.DIET_LOGS.FOOD_WEIGHT 已存在，略過';
END
GO
