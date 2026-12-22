$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if (Test-Path publicar) { Remove-Item publicar -Recurse -Force }
dotnet publish FrostShot.csproj -c Release -r win-x64 --self-contained true -o publicar -v q --nologo
if ($LASTEXITCODE -ne 0) { throw 'A compilacao falhou.' }
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" /Q instalador.iss
if ($LASTEXITCODE -ne 0) { throw 'O instalador falhou.' }
Get-ChildItem saida\*.exe | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } }
