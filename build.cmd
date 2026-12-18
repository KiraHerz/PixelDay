@echo off
setlocal
rem Double-click build.cmd to compile the widget. No downloads or automatic launch.
set "framework=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%framework%\csc.exe" set "framework=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
set "compiler=%framework%\csc.exe"
if not exist "%compiler%" (
    echo Cannot find the .NET Framework C# compiler on this computer.
    goto failed
)
pushd "%~dp0" || goto failed
if not exist bin mkdir bin
cd bin || goto failed
"%compiler%" /nologo /langversion:5 /codepage:65001 /optimize+ /target:exe /out:IconTool.exe /r:System.Drawing.dll ..\IconTool.cs ..\Pixels.cs || goto failed
IconTool.exe || goto failed
"%compiler%" /nologo "/lib:%framework%\WPF" /target:winexe /out:PixelDay.exe @..\PixelDay.rsp || goto failed
popd
echo Built bin\PixelDay.exe
if not "%~1"=="--quiet" pause
exit /b 0

:failed
echo Could not build PixelDay. Check the errors above and close any running copy from the bin folder.
if not "%~1"=="--quiet" pause
exit /b 1
