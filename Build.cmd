@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
"%CSC%" /nologo /codepage:65001 /target:winexe /optimize+ /out:UnityTogether.exe Source\Launcher.cs || exit /b 1
"%CSC%" /nologo /codepage:65001 /target:exe /out:TransportTest.exe Tests\Transport.cs Plugin\Editor\Wire.cs || exit /b 1
TransportTest.exe
exit /b %ERRORLEVEL%
