# Кладёт assets\oscdimg.exe (вшивается в Buba-Helper.exe при сборке, чтобы при вшивании файлов ответов в ISO ничего не нужно было скачивать).
# Источник - официальный Windows ADK (Microsoft): через winget скачивается установщик, затем набор для офлайн-установки (/layout),
# из него распаковывается только MSI с oscdimg (msiexec /a, без установки ADK). Файл в репозиторий не входит (.gitignore).
# Нужны winget и интернет, около 1-2 ГБ временного трафика. Запуск:  powershell -ExecutionPolicy Bypass -File devtools\get-oscdimg.ps1
$ErrorActionPreference = 'Stop'
$dest = Join-Path $PSScriptRoot '..\assets\oscdimg.exe'
if (Test-Path $dest) { Write-Host "Уже есть: $dest"; return }
$tmp = Join-Path ([IO.Path]::GetTempPath()) ('oscdimg-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $tmp | Out-Null
try {
    winget download --id Microsoft.WindowsADK --download-directory $tmp --accept-package-agreements --accept-source-agreements | Out-Host
    $setup = Get-ChildItem $tmp -Filter *.exe | Select-Object -First 1
    if (-not $setup) { throw 'winget не скачал установщик ADK' }
    $lay = Join-Path $tmp 'layout'
    Start-Process $setup.FullName -ArgumentList "/layout `"$lay`" /quiet /norestart" -Wait
    $msi = Get-ChildItem $lay -Recurse -Filter 'Oscdimg*.msi' | Select-Object -First 1
    if (-not $msi) { throw 'В наборе ADK не найден Oscdimg*.msi' }
    $ext = Join-Path $tmp 'ext'
    Start-Process msiexec.exe -ArgumentList "/a `"$($msi.FullName)`" /qn TARGETDIR=`"$ext`"" -Wait
    $exe = Get-ChildItem $ext -Recurse -Filter oscdimg.exe | Where-Object { $_.FullName -match 'amd64' } | Select-Object -First 1
    if (-not $exe) { $exe = Get-ChildItem $ext -Recurse -Filter oscdimg.exe | Select-Object -First 1 }
    if (-not $exe) { throw 'oscdimg.exe не найден в распакованном MSI' }
    Copy-Item $exe.FullName $dest
    Write-Host "Готово: $dest  ($([math]::Round((Get-Item $dest).Length/1KB)) КБ)"
}
finally { Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue }
