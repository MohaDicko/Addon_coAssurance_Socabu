# Infos minimales pour l'add-on Coassurance. Lecture seule.
# Usage : .\Collecte-InfosB1.ps1 [-SqlServer "SRV\INST" -Database "SBO_XXX"]
param([string]$SqlServer, [string]$Database, [string]$SqlUser, [string]$SqlPassword)

$out = Join-Path ([Environment]::GetFolderPath('Desktop')) "InfosB1.txt"
Start-Transcript -Path $out -Force | Out-Null

"=== SAP B1 installe ==="
Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*','HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction SilentlyContinue |
    Where-Object { $_.DisplayName -match 'SAP Business One|DI API|SDK|Visual Studio' } |
    Select-Object DisplayName, DisplayVersion | Format-Table -AutoSize -Wrap

"=== DLL SDK (chemin / version) ==="
Get-ChildItem "C:\Program Files\SAP","C:\Program Files (x86)\SAP" -Recurse -ErrorAction SilentlyContinue -Include SAPbobsCOM.dll,SAPbouiCOM.dll |
    Select-Object FullName, @{n='Version';e={$_.VersionInfo.FileVersion}} | Format-List

"=== .NET / dotnet ==="
(Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -ErrorAction SilentlyContinue).Version
if (Get-Command dotnet -ErrorAction SilentlyContinue) { dotnet --list-sdks } else { "dotnet SDK absent" }

if ($SqlServer -and $Database) {
    "=== BASE ==="
    $cs = if ($SqlUser) { "Server=$SqlServer;Database=$Database;User Id=$SqlUser;Password=$SqlPassword;TrustServerCertificate=True" } else { "Server=$SqlServer;Database=$Database;Integrated Security=True;TrustServerCertificate=True" }
    foreach ($sql in @(
        "SELECT Version, PatchLevel FROM CINF",
        "SELECT TableID, AliasID, Descr FROM CUFD WHERE TableID IN ('ORDR','OINV','OSCL') ORDER BY 1,2",
        "SELECT TableName FROM OUTB WHERE TableName LIKE 'SOC%'")) {
        try {
            $c = New-Object System.Data.SqlClient.SqlConnection $cs; $c.Open()
            $cmd = $c.CreateCommand(); $cmd.CommandText = $sql
            $dt = New-Object System.Data.DataTable
            (New-Object System.Data.SqlClient.SqlDataAdapter $cmd).Fill($dt) | Out-Null; $c.Close()
            $dt | Format-Table -AutoSize | Out-String -Width 200
        } catch { "ERREUR: $($_.Exception.Message)" }
    }
} else { "Base non interrogee (HANA ou parametres absents) : indiquez-moi simplement SQL Server ou HANA." }

Stop-Transcript | Out-Null
Write-Host "Fichier : $out" -ForegroundColor Green
