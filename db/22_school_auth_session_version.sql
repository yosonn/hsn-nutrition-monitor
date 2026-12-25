/* Local session revocation for existing accounts. Existing valid tokens start at version zero. */
SET XACT_ABORT ON;
IF OBJECT_ID(N'dbo.USER_ACCOUNTS', N'U') IS NULL
    THROW 51022, 'dbo.USER_ACCOUNTS is required.', 1;

IF COL_LENGTH(N'dbo.USER_ACCOUNTS', N'AUTH_VERSION') IS NULL
    ALTER TABLE dbo.USER_ACCOUNTS ADD AUTH_VERSION bigint NOT NULL
        CONSTRAINT DF_USER_ACCOUNTS_AUTH_VERSION DEFAULT (0) WITH VALUES;
