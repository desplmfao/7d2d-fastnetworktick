@echo off

setlocal

cd /d "%~dp0\.."

dotnet build mod\FastNetworkTick.csproj -c Release
if errorlevel 1 exit /b 1

set OUT=build\release\FastNetworkTick
if exist "%OUT%" rmdir /s /q "%OUT%"
mkdir "%OUT%\Config"

copy /y build\FastNetworkTick\FastNetworkTick.dll "%OUT%\" >nul || exit /b 1
copy /y build\FastNetworkTick\ModInfo.xml "%OUT%\" >nul || exit /b 1
copy /y build\FastNetworkTick\fastnetworktick.xml "%OUT%\" >nul || exit /b 1
copy /y build\FastNetworkTick\Config\Localization.csv "%OUT%\Config\" >nul || exit /b 1
copy /y LICENSE-MIT "%OUT%\" >nul || exit /b 1
copy /y LICENSE-APACHE "%OUT%\" >nul || exit /b 1

if exist build\release\FastNetworkTick.zip del build\release\FastNetworkTick.zip
powershell -NoProfile -Command "Compress-Archive -Path 'build\release\FastNetworkTick' -DestinationPath 'build\release\FastNetworkTick.zip'"
if errorlevel 1 exit /b 1

powershell -NoProfile -Command "foreach ($p in @(@('build\release\FastNetworkTick\FastNetworkTick.dll','build\release\FastNetworkTick.dll.sha256'), @('build\release\FastNetworkTick.zip','build\release\FastNetworkTick.zip.sha256'))) { $h = (Get-FileHash -Algorithm SHA256 $p[0]).Hash.ToLower(); [IO.File]::WriteAllText($p[1], $h + '  ' + (Split-Path $p[0] -Leaf) + [char]10) }"
if errorlevel 1 exit /b 1

echo release folder: %OUT%
echo zip:            build\release\FastNetworkTick.zip
echo checksums:      build\release\FastNetworkTick.dll.sha256  build\release\FastNetworkTick.zip.sha256
