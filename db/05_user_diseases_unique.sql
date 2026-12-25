/*
    USER_DISEASES 加上 (USER_ID, CATEGORY_ID) 唯一索引。

    原本同一個人可以重複選同一種慢性病，資料庫不擋，畫面上就會出現兩個一樣的標籤。
    這個索引讓資料庫成為最後一道防線；友善的錯誤訊息由 SaveDiseaseAsync 的
    EXISTS 檢查負責，兩者搭配：一般情況給看得懂的訊息，並行插入的競態則由索引擋下。

    建立前先移除既有重複（保留 USER_DISEASE_ID 最小的那筆，也就是最早建立的），
    否則索引會建立失敗。可重複執行。
*/

SET NOCOUNT ON;

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.USER_DISEASES') AND name = N'UX_USER_DISEASES_USER_CAT'
)
BEGIN
    -- 同一組 (USER_ID, CATEGORY_ID) 只留最早的一筆
    ;WITH dup AS (
        SELECT USER_DISEASE_ID,
               ROW_NUMBER() OVER (PARTITION BY USER_ID, CATEGORY_ID ORDER BY USER_DISEASE_ID) AS rn
        FROM dbo.USER_DISEASES
    )
    DELETE FROM dbo.USER_DISEASES
    WHERE USER_DISEASE_ID IN (SELECT USER_DISEASE_ID FROM dup WHERE rn > 1);

    IF @@ROWCOUNT > 0
        PRINT CONCAT(N'已清除 ', @@ROWCOUNT, N' 筆重複資料');

    CREATE UNIQUE INDEX UX_USER_DISEASES_USER_CAT
        ON dbo.USER_DISEASES (USER_ID, CATEGORY_ID);

    PRINT N'UX_USER_DISEASES_USER_CAT 已建立';
END
ELSE
BEGIN
    PRINT N'UX_USER_DISEASES_USER_CAT 已存在，略過';
END
GO
