# Compile KingFightAutoClick.exe avec le compilateur C# livré avec Windows (.NET Framework 4.x) : rien à installer,
# et l'exe marche sur tout Windows 10/11 sans installer .NET.
#   powershell -ExecutionPolicy Bypass -File build.ps1            -> build\KingFightAutoClick.exe
#   powershell -ExecutionPolicy Bypass -File build.ps1 -Essais    -> build\Essais.exe (essais automatiques, sans toucher la souris)
param([switch]$Essais)
$ErrorActionPreference = "Stop"
$ici = $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
New-Item -ItemType Directory -Force "$ici\build" | Out-Null
$sources = Get-ChildItem "$ici\src\*.cs" | ForEach-Object { $_.FullName }
$refs = "/r:System.dll", "/r:System.Drawing.dll", "/r:System.Windows.Forms.dll"
$communs = "/nologo", "/optimize+", "/platform:anycpu", "/codepage:65001", "/warnaserror-", "/resource:$ici\ressources\logo.png,logo.png"
if ($Essais) {
    # deux Main (Programme et Essais) : /main choisit celui des essais
    & $csc @communs @refs "/target:exe" "/define:ESSAIS" "/out:$ici\build\Essais.exe" "/main:KingFightAutoClick.Essais" @sources "$ici\essais\Essais.cs"
} else {
    & $csc @communs @refs "/target:winexe" "/win32icon:$ici\ressources\icone.ico" "/win32manifest:$ici\app.manifest" "/out:$ici\build\KingFightAutoClick.exe" @sources
}
if ($LASTEXITCODE -ne 0) { throw "échec de la compilation" }
Get-ChildItem "$ici\build\*.exe" | Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize
