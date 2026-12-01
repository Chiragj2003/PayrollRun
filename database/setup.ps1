# Runs the database scripts in order.  Usage: .\database\setup.ps1 [-Server localhost]
param([string]$Server = "(localdb)\MSSQLLocalDB")

$ErrorActionPreference = "Stop"
$scripts = "01_Schema.sql", "02_SeedData.sql", "03_StoredProcedures.sql"

foreach ($script in $scripts) {
    Write-Host "Running $script ..."
    sqlcmd -S $Server -E -b -i (Join-Path $PSScriptRoot $script)
    if ($LASTEXITCODE -ne 0) { throw "$script failed (exit code $LASTEXITCODE)." }
}
Write-Host "PayrollDb is ready on $Server."
