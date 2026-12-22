$ErrorActionPreference = 'Stop'
$destino = "$env:LOCALAPPDATA\Programs\FrostShot"
dotnet publish "$PSScriptRoot\FrostShot.csproj" -c Release -o "$PSScriptRoot\publicar" -v q --nologo
if ($LASTEXITCODE -ne 0) { throw 'A compilacao falhou.' }
Get-Process FrostShot -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500
New-Item -ItemType Directory -Force $destino | Out-Null
Copy-Item "$PSScriptRoot\publicar\*" $destino -Recurse -Force
$exe = "$destino\FrostShot.exe"
New-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name FrostShot -Value "`"$exe`"" -Force | Out-Null
$atalho = (New-Object -ComObject WScript.Shell).CreateShortcut("$env:APPDATA\Microsoft\Windows\Start Menu\Programs\FrostShot.lnk")
$atalho.TargetPath = $exe
$atalho.Save()
Start-Process $exe
Write-Host "FrostShot instalado em $destino"
