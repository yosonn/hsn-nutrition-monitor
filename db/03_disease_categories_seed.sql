/*
    DISEASE_CATEGORIES 補充常見慢性病種類。

    原本只有高血壓／糖尿病／高血脂三項，選單能選的太少。
    這裡補上營養照護上會影響飲食建議的常見慢性病。

    CAT_ID 是 IDENTITY，不指定；以 CAT_NAME 判斷是否已存在，可重複執行。
*/

SET NOCOUNT ON;

DECLARE @Categories TABLE (CAT_NAME nvarchar(255) PRIMARY KEY);

INSERT INTO @Categories (CAT_NAME) VALUES
    -- 代謝與內分泌
    (N'高血壓'),
    (N'糖尿病'),
    (N'高血脂'),
    (N'代謝症候群'),
    (N'肥胖症'),
    (N'痛風／高尿酸血症'),
    (N'甲狀腺功能亢進'),
    (N'甲狀腺功能低下'),
    -- 心血管
    (N'冠狀動脈心臟病'),
    (N'心臟衰竭'),
    (N'心律不整'),
    (N'腦中風'),
    -- 腎臟
    (N'慢性腎臟病'),
    (N'末期腎病（透析）'),
    -- 肝膽腸胃
    (N'脂肪肝'),
    (N'慢性肝炎'),
    (N'肝硬化'),
    (N'胃食道逆流'),
    (N'消化性潰瘍'),
    (N'發炎性腸道疾病'),
    (N'腸躁症'),
    -- 呼吸道
    (N'氣喘'),
    (N'慢性阻塞性肺病'),
    -- 骨骼與血液
    (N'骨質疏鬆症'),
    (N'退化性關節炎'),
    (N'缺鐵性貧血'),
    -- 其他
    (N'癌症'),
    (N'食物過敏');

INSERT INTO dbo.DISEASE_CATEGORIES (CAT_NAME)
SELECT c.CAT_NAME
FROM @Categories c
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.DISEASE_CATEGORIES d WHERE d.CAT_NAME = c.CAT_NAME
);

PRINT CONCAT(N'新增 ', @@ROWCOUNT, N' 筆慢性病類別');
GO
