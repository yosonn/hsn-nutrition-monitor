# Requires only Windows integrated authentication. Existing application databases are never migrated.
function Invoke-LocalSql([string]$catalog, [string]$sql) {
    $cs = [System.Data.SqlClient.SqlConnectionStringBuilder]::new()
    $cs['Data Source'] = $Server
    $cs['Initial Catalog'] = $catalog
    $cs['Integrated Security'] = $true
    $cs['TrustServerCertificate'] = $true
    $cs['Connect Timeout'] = 15
    $connection = [System.Data.SqlClient.SqlConnection]::new($cs.ConnectionString)
    try {
        $connection.Open()
        $command = $connection.CreateCommand()
        $command.CommandTimeout = 120
        foreach ($batch in ($sql -split '(?im)^\s*GO\s*(?:--[^\r\n]*)?$')) {
            if ($batch.Trim()) {
                $command.CommandText = $batch
                [void]$command.ExecuteNonQuery()
            }
        }
    } finally { $connection.Dispose() }
}

function Initialize-Portfolio {
    if ($Database -notmatch '^HSN_Portfolio[A-Za-z0-9_]{0,32}$') { throw 'Invalid demo database name' }
    if ($Server -notmatch '^(?:localhost|\.|\(localdb\))(?:\\[a-zA-Z0-9_]+)?$') {throw 'Use a local SQL instance'}
    $marker = 'HSN_Portfolio_Schema_1'
    $test = "IF OBJECT_ID('dbo.$marker','U') IS NULL THROW 51001, 'Incomplete portfolio database. Choose a fresh -Database name.',1"
    try {
        Invoke-LocalSql master "IF DB_ID(N'$Database') IS NOT NULL THROW 51002, 'Already initialized',1"
    } catch {
        if ($_.Exception.GetBaseException().Number -ne 51002) { throw }
        Invoke-LocalSql $Database $test
        Write-Host "Using existing demo database $Database"
        return
    }
    $all = Get-ChildItem "$PSScriptRoot/../db/*.sql"
    $ordered = foreach ($prefix in @('00','90','17','18','19','20','21','22','23','91')) {
        $found = @($all | Where-Object Name -like ($prefix + '_*'))
        if ($found.Count -ne 1) {throw "Missing or duplicate SQL file $prefix"}
        $found[0]
    }
    Write-Host "Creating demo database $Database"
    Invoke-LocalSql master "CREATE DATABASE [$Database]"
    foreach ($script in $ordered) {
        Write-Host "  $($script.Name)"
        Invoke-LocalSql $Database (Get-Content $script.FullName -Raw -Encoding UTF8)
    }
    Invoke-LocalSql $Database "CREATE TABLE dbo.$marker (CreatedUtc datetime2 DEFAULT SYSUTCDATETIME()); INSERT dbo.$marker DEFAULT VALUES;"
}
