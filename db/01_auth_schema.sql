/*
    帳號密碼登入所需的結構（可重複執行）

    設計前提：
      dbo.USERS.USERNAME  = 員工編號（既有邏輯 EnsureUserExists 就是這樣寫的，不更動）
      dbo.USERS.USER_NAME = 顯示用姓名（本腳本新增）
      dbo.USER_ACCOUNTS   = 帳號與密碼，USERNAME 同樣是員工編號，USER_ID 回指 dbo.USERS

    這是「補丁」腳本，前提是目標資料庫已有 dbo.USERS。
    不含 USE 陳述式，請由連線指定目標資料庫，以相容不同的資料庫名稱：

      SQL 登入：sqlcmd -S <主機>,1433 -U <帳號> -P <密碼> -d <資料庫> -C -i db\01_auth_schema.sql
      Windows 驗證：sqlcmd -S <主機> -E -d <資料庫> -C -i db\01_auth_schema.sql
      或在 SSMS 中先切到目標資料庫再執行。

    對既有資料庫的影響皆為附加式，不會動到現有資料：
      1. dbo.USERS 新增可為 NULL 的 USER_NAME 欄位
      2. 建立 dbo.USER_ACCOUNTS（若已存在則只放寬 PASSWORD_HASH 長度）
*/

-- 保險：確認連到的資料庫真的有 dbo.USERS，避免誤跑在 master 上
IF OBJECT_ID('dbo.USERS', 'U') IS NULL
BEGIN
    RAISERROR('目前連線的資料庫找不到 dbo.USERS，請確認 -d 指定的資料庫是否正確。', 16, 1);
    SET NOEXEC ON;
END
GO

-- dbo.USERS 補上顯示用姓名欄位
IF COL_LENGTH('dbo.USERS', 'USER_NAME') IS NULL
    ALTER TABLE dbo.USERS ADD USER_NAME NVARCHAR(100) NULL;
GO

-- 帳號表
IF OBJECT_ID('dbo.USER_ACCOUNTS', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.USER_ACCOUNTS
    (
        ACCOUNT_ID    INT IDENTITY(1,1) NOT NULL,
        USERNAME      NVARCHAR(50)      NOT NULL,  -- 員工編號
        PASSWORD_HASH NVARCHAR(200)     NOT NULL,  -- PBKDF2$<iterations>$<base64 salt>$<base64 hash>
        USER_ID       INT               NULL,      -- 對應 dbo.USERS.USER_ID
        IS_ACTIVE     BIT               NOT NULL CONSTRAINT DF_USER_ACCOUNTS_IS_ACTIVE  DEFAULT (1),
        CREATED_AT    DATETIME          NOT NULL CONSTRAINT DF_USER_ACCOUNTS_CREATED_AT DEFAULT (GETDATE()),
        LAST_LOGIN    DATETIME          NULL,
        CONSTRAINT PK_USER_ACCOUNTS        PRIMARY KEY (ACCOUNT_ID),
        CONSTRAINT UQ_USER_ACCOUNTS_USERNAME UNIQUE (USERNAME),
        CONSTRAINT FK_USER_ACCOUNTS_USERS  FOREIGN KEY (USER_ID) REFERENCES dbo.USERS (USER_ID)
    );
END
GO

-- 舊資料若曾以 SHA256(64 碼 hex) 寫入，欄位可能只有 NVARCHAR(64)，放寬以容納 PBKDF2 字串
IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('dbo.USER_ACCOUNTS')
      AND name = 'PASSWORD_HASH'
      AND max_length < 400          -- NVARCHAR(200) => max_length 400 bytes
)
    ALTER TABLE dbo.USER_ACCOUNTS ALTER COLUMN PASSWORD_HASH NVARCHAR(200) NOT NULL;
GO

-- 登入查詢用
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_USER_ACCOUNTS_USERNAME_ACTIVE')
    CREATE INDEX IX_USER_ACCOUNTS_USERNAME_ACTIVE
        ON dbo.USER_ACCOUNTS (USERNAME, IS_ACTIVE) INCLUDE (PASSWORD_HASH, USER_ID);
GO
