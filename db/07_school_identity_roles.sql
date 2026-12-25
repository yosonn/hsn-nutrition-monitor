/*
   校內登入角色 migration（可重複執行）。
   僅補既有 USER_ACCOUNTS 的 ROLE 欄位與 user/admin 約束；不建立帳號、
   不寫入任何真實 username。首位管理員升級由 HSN_BOOTSTRAP_ADMIN_USERNAME
   啟動環境變數控制，且只更新已存在的啟用帳號。
*/

IF OBJECT_ID(N'dbo.USER_ACCOUNTS', N'U') IS NULL
    THROW 51000, 'dbo.USER_ACCOUNTS 不存在，請先執行 00_schema.sql。', 1;
GO

IF COL_LENGTH(N'dbo.USER_ACCOUNTS', N'ROLE') IS NULL
BEGIN
    ALTER TABLE dbo.USER_ACCOUNTS
        ADD ROLE nvarchar(20) NOT NULL
            CONSTRAINT DF_USER_ACCOUNTS_ROLE DEFAULT (N'user') WITH VALUES;
END
GO

UPDATE dbo.USER_ACCOUNTS
SET ROLE = N'user'
WHERE ROLE IS NULL OR ROLE NOT IN (N'user', N'admin');
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_USER_ACCOUNTS_ROLE'
      AND parent_object_id = OBJECT_ID(N'dbo.USER_ACCOUNTS')
)
BEGIN
    ALTER TABLE dbo.USER_ACCOUNTS
        ADD CONSTRAINT CK_USER_ACCOUNTS_ROLE
        CHECK (ROLE IN (N'user', N'admin'));
END
GO
