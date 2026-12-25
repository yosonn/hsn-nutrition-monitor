SET XACT_ABORT ON;
BEGIN TRY
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.VLM_ANALYSIS', N'U') IS NULL OR OBJECT_ID(N'dbo.DIET_LOGS', N'U') IS NULL
    THROW 51012, 'Migration 12 requires dbo.VLM_ANALYSIS and dbo.DIET_LOGS.', 1;

IF COL_LENGTH(N'dbo.VLM_ANALYSIS', N'SODIUM') IS NULL
    ALTER TABLE dbo.VLM_ANALYSIS ADD SODIUM decimal(10,2) NULL;
IF COL_LENGTH(N'dbo.VLM_ANALYSIS', N'FIBER') IS NULL
    ALTER TABLE dbo.VLM_ANALYSIS ADD FIBER decimal(10,2) NULL;
IF COL_LENGTH(N'dbo.VLM_ANALYSIS', N'CONFIDENCE') IS NULL
    ALTER TABLE dbo.VLM_ANALYSIS ADD CONFIDENCE decimal(5,4) NULL;
IF COL_LENGTH(N'dbo.VLM_ANALYSIS', N'WARNINGS_JSON') IS NULL
    ALTER TABLE dbo.VLM_ANALYSIS ADD WARNINGS_JSON nvarchar(max) NULL;
IF COL_LENGTH(N'dbo.VLM_ANALYSIS', N'NEEDS_MANUAL_REVIEW') IS NULL
    ALTER TABLE dbo.VLM_ANALYSIS ADD NEEDS_MANUAL_REVIEW bit NULL;
IF COL_LENGTH(N'dbo.DIET_LOGS', N'LEFTOVER_WEIGHT') IS NULL
    ALTER TABLE dbo.DIET_LOGS ADD LEFTOVER_WEIGHT decimal(6,1) NULL;

IF EXISTS (
    SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id=c.user_type_id
    WHERE c.object_id=OBJECT_ID(N'dbo.VLM_ANALYSIS') AND c.name=N'SODIUM'
      AND (t.name<>N'decimal' OR c.precision<>10 OR c.scale<>2))
    THROW 51012, 'dbo.VLM_ANALYSIS.SODIUM must be decimal(10,2).', 1;
IF EXISTS (
    SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id=c.user_type_id
    WHERE c.object_id=OBJECT_ID(N'dbo.VLM_ANALYSIS') AND c.name=N'FIBER'
      AND (t.name<>N'decimal' OR c.precision<>10 OR c.scale<>2))
    THROW 51012, 'dbo.VLM_ANALYSIS.FIBER must be decimal(10,2).', 1;
IF EXISTS (
    SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id=c.user_type_id
    WHERE c.object_id=OBJECT_ID(N'dbo.VLM_ANALYSIS') AND c.name=N'CONFIDENCE'
      AND (t.name<>N'decimal' OR c.precision<>5 OR c.scale<>4))
    THROW 51012, 'dbo.VLM_ANALYSIS.CONFIDENCE must be decimal(5,4).', 1;
IF EXISTS (
    SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id=c.user_type_id
    WHERE c.object_id=OBJECT_ID(N'dbo.VLM_ANALYSIS') AND c.name=N'WARNINGS_JSON'
      AND (t.name<>N'nvarchar' OR c.max_length<>-1))
    THROW 51012, 'dbo.VLM_ANALYSIS.WARNINGS_JSON must be nvarchar(max).', 1;
IF EXISTS (
    SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id=c.user_type_id
    WHERE c.object_id=OBJECT_ID(N'dbo.VLM_ANALYSIS') AND c.name=N'NEEDS_MANUAL_REVIEW' AND t.name<>N'bit')
    THROW 51012, 'dbo.VLM_ANALYSIS.NEEDS_MANUAL_REVIEW must be bit.', 1;
IF EXISTS (
    SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id=c.user_type_id
    WHERE c.object_id=OBJECT_ID(N'dbo.DIET_LOGS') AND c.name=N'LEFTOVER_WEIGHT'
      AND (t.name<>N'decimal' OR c.precision<>6 OR c.scale<>1))
    THROW 51012, 'dbo.DIET_LOGS.LEFTOVER_WEIGHT must be decimal(6,1).', 1;

EXEC sys.sp_executesql N'UPDATE dbo.VLM_ANALYSIS SET WARNINGS_JSON=N''[]'' WHERE WARNINGS_JSON IS NULL;';
EXEC sys.sp_executesql N'UPDATE dbo.VLM_ANALYSIS SET NEEDS_MANUAL_REVIEW=1 WHERE NEEDS_MANUAL_REVIEW IS NULL;';
EXEC sys.sp_executesql N'ALTER TABLE dbo.VLM_ANALYSIS ALTER COLUMN WARNINGS_JSON nvarchar(max) NOT NULL;';
EXEC sys.sp_executesql N'ALTER TABLE dbo.VLM_ANALYSIS ALTER COLUMN NEEDS_MANUAL_REVIEW bit NOT NULL;';

IF NOT EXISTS (
    SELECT 1 FROM sys.default_constraints dc JOIN sys.columns c
      ON c.object_id=dc.parent_object_id AND c.column_id=dc.parent_column_id
    WHERE dc.parent_object_id=OBJECT_ID(N'dbo.VLM_ANALYSIS') AND c.name=N'WARNINGS_JSON')
    EXEC sys.sp_executesql N'ALTER TABLE dbo.VLM_ANALYSIS ADD CONSTRAINT DF_VLM_ANALYSIS_WARNINGS_JSON DEFAULT (N''[]'') FOR WARNINGS_JSON;';
IF NOT EXISTS (
    SELECT 1 FROM sys.default_constraints dc JOIN sys.columns c
      ON c.object_id=dc.parent_object_id AND c.column_id=dc.parent_column_id
    WHERE dc.parent_object_id=OBJECT_ID(N'dbo.VLM_ANALYSIS') AND c.name=N'NEEDS_MANUAL_REVIEW')
    EXEC sys.sp_executesql N'ALTER TABLE dbo.VLM_ANALYSIS ADD CONSTRAINT DF_VLM_ANALYSIS_NEEDS_REVIEW DEFAULT ((1)) FOR NEEDS_MANUAL_REVIEW;';
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.VLM_ANALYSIS') AND name=N'CK_VLM_ANALYSIS_NUTRIENTS')
    EXEC sys.sp_executesql N'ALTER TABLE dbo.VLM_ANALYSIS WITH CHECK ADD CONSTRAINT CK_VLM_ANALYSIS_NUTRIENTS CHECK (
        (CALORIES IS NULL OR CALORIES>=0) AND (PROTEIN IS NULL OR PROTEIN>=0) AND
        (CARBS IS NULL OR CARBS>=0) AND (FAT IS NULL OR FAT>=0) AND
        (SODIUM IS NULL OR SODIUM>=0) AND (FIBER IS NULL OR FIBER>=0));';
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.VLM_ANALYSIS') AND name=N'CK_VLM_ANALYSIS_CONFIDENCE')
    EXEC sys.sp_executesql N'ALTER TABLE dbo.VLM_ANALYSIS WITH CHECK ADD CONSTRAINT CK_VLM_ANALYSIS_CONFIDENCE CHECK (CONFIDENCE IS NULL OR (CONFIDENCE>=0 AND CONFIDENCE<=1));';
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.VLM_ANALYSIS') AND name=N'CK_VLM_ANALYSIS_WARNINGS_JSON')
    EXEC sys.sp_executesql N'ALTER TABLE dbo.VLM_ANALYSIS WITH CHECK ADD CONSTRAINT CK_VLM_ANALYSIS_WARNINGS_JSON CHECK (ISJSON(WARNINGS_JSON)=1 AND LEFT(LTRIM(WARNINGS_JSON),1)=N''['');';
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.DIET_LOGS') AND name=N'CK_DIET_LOGS_LEFTOVER_WEIGHT')
    EXEC sys.sp_executesql N'ALTER TABLE dbo.DIET_LOGS WITH CHECK ADD CONSTRAINT CK_DIET_LOGS_LEFTOVER_WEIGHT CHECK (
        LEFTOVER_WEIGHT IS NULL OR (LEFTOVER_WEIGHT>=0 AND (FOOD_WEIGHT IS NULL OR LEFTOVER_WEIGHT<=FOOD_WEIGHT)));';

COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
