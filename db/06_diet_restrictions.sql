/*
    飲食禁忌與過敏原。

    結構刻意比照 DISEASE_CATEGORIES / USER_DISEASES：
      DIET_RESTRICTION_CATEGORIES  主檔，全體共用的項目清單
      USER_DIET_RESTRICTIONS       關聯表，一列代表「某人有某項禁忌／過敏」

    RESTRICTION_TYPE 用來區分「過敏原」與「飲食禁忌」。兩者性質不同
    （過敏原是會致命的醫療事實，飲食禁忌多為宗教或治療性選擇），
    但操作方式一樣，所以放同一張表用類型欄位區分，畫面上共用一個下拉選單。

    可重複執行。
*/

SET NOCOUNT ON;

-- ===== 主檔 =====
IF OBJECT_ID(N'dbo.DIET_RESTRICTION_CATEGORIES', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DIET_RESTRICTION_CATEGORIES (
        RESTRICTION_ID   int IDENTITY(1,1) NOT NULL,
        RESTRICTION_NAME nvarchar(255)     NOT NULL,
        RESTRICTION_TYPE nvarchar(20)      NOT NULL,
        CONSTRAINT PK_DIET_RESTRICTION_CATEGORIES PRIMARY KEY CLUSTERED (RESTRICTION_ID),
        CONSTRAINT UX_DIET_RESTRICTION_NAME UNIQUE (RESTRICTION_NAME),
        CONSTRAINT CK_DIET_RESTRICTION_TYPE CHECK (RESTRICTION_TYPE IN (N'過敏原', N'飲食禁忌'))
    );
    PRINT N'dbo.DIET_RESTRICTION_CATEGORIES 已建立';
END
ELSE
    PRINT N'dbo.DIET_RESTRICTION_CATEGORIES 已存在，略過';
GO

-- ===== 關聯表 =====
IF OBJECT_ID(N'dbo.USER_DIET_RESTRICTIONS', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.USER_DIET_RESTRICTIONS (
        USER_RESTRICTION_ID int      IDENTITY(1,1) NOT NULL,
        USER_ID             int      NOT NULL,
        RESTRICTION_ID      int      NOT NULL,
        CREATED_AT          datetime NOT NULL CONSTRAINT DF_USER_DIET_RESTRICTIONS_CREATED DEFAULT (GETDATE()),
        CONSTRAINT PK_USER_DIET_RESTRICTIONS PRIMARY KEY CLUSTERED (USER_RESTRICTION_ID),
        CONSTRAINT FK_USERDIETRES_USER FOREIGN KEY (USER_ID)
            REFERENCES dbo.USERS (USER_ID),
        CONSTRAINT FK_USERDIETRES_RESTRICTION FOREIGN KEY (RESTRICTION_ID)
            REFERENCES dbo.DIET_RESTRICTION_CATEGORIES (RESTRICTION_ID)
    );

    -- 與 USER_DISEASES 一致：同一人同一項目只能有一列
    CREATE UNIQUE INDEX UX_USER_DIET_RESTRICTIONS_USER_RES
        ON dbo.USER_DIET_RESTRICTIONS (USER_ID, RESTRICTION_ID);

    PRINT N'dbo.USER_DIET_RESTRICTIONS 已建立';
END
ELSE
    PRINT N'dbo.USER_DIET_RESTRICTIONS 已存在，略過';
GO

-- ===== 主檔資料 =====
DECLARE @Items TABLE (NAME_ nvarchar(255) PRIMARY KEY, TYPE_ nvarchar(20));

INSERT INTO @Items (NAME_, TYPE_) VALUES
    -- 過敏原（含衛福部規定應標示之品項）
    (N'甲殼類（蝦、蟹）',        N'過敏原'),
    (N'魚類',                    N'過敏原'),
    (N'螺貝類',                  N'過敏原'),
    (N'蛋',                      N'過敏原'),
    (N'牛奶與乳製品',            N'過敏原'),
    (N'花生',                    N'過敏原'),
    (N'堅果類',                  N'過敏原'),
    (N'大豆',                    N'過敏原'),
    (N'含麩質穀物（小麥、大麥）', N'過敏原'),
    (N'芝麻',                    N'過敏原'),
    (N'芒果',                    N'過敏原'),
    (N'奇異果',                  N'過敏原'),
    (N'亞硫酸鹽',                N'過敏原'),
    -- 飲食禁忌
    (N'全素（純植物性）',        N'飲食禁忌'),
    (N'蛋奶素',                  N'飲食禁忌'),
    (N'不吃牛肉',                N'飲食禁忌'),
    (N'不吃豬肉',                N'飲食禁忌'),
    (N'不吃內臟',                N'飲食禁忌'),
    (N'不吃生食',                N'飲食禁忌'),
    (N'乳糖不耐',                N'飲食禁忌'),
    (N'低鈉飲食',                N'飲食禁忌'),
    (N'低普林飲食',              N'飲食禁忌'),
    (N'低鉀飲食',                N'飲食禁忌'),
    (N'低磷飲食',                N'飲食禁忌'),
    (N'低碘飲食',                N'飲食禁忌'),
    (N'低脂飲食',                N'飲食禁忌'),
    (N'限醣飲食',                N'飲食禁忌'),
    (N'高纖飲食',                N'飲食禁忌'),
    (N'軟質／流質飲食',          N'飲食禁忌');

INSERT INTO dbo.DIET_RESTRICTION_CATEGORIES (RESTRICTION_NAME, RESTRICTION_TYPE)
SELECT i.NAME_, i.TYPE_
FROM @Items i
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.DIET_RESTRICTION_CATEGORIES d
    WHERE d.RESTRICTION_NAME = i.NAME_
);

PRINT CONCAT(N'新增 ', @@ROWCOUNT, N' 筆飲食禁忌／過敏原');
GO
