@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set WPF=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF
set FX=C:\Windows\Microsoft.NET\Framework64\v4.0.30319

if not exist "%CSC%" (
    echo Error: .NET Framework 4.x C# compiler not found.
    exit /b 1
)

if not exist releases mkdir releases

echo Building TopClock.exe...
"%CSC%" /nologo /target:winexe /optimize+ /out:releases\TopClock.exe ^
  /reference:"%WPF%\PresentationFramework.dll" /reference:"%WPF%\PresentationCore.dll" ^
  /reference:"%WPF%\WindowsBase.dll" /reference:"%FX%\System.Xaml.dll" ^
  /reference:"%FX%\System.Drawing.dll" /reference:"%FX%\System.Windows.Forms.dll" ^
  TopClock\Program.cs
if errorlevel 1 exit /b 1

echo Building StageFlow.exe...
"%CSC%" /nologo /target:winexe /optimize+ /out:releases\StageFlow.exe ^
  /reference:"%WPF%\PresentationFramework.dll" /reference:"%WPF%\PresentationCore.dll" ^
  /reference:"%WPF%\WindowsBase.dll" /reference:"%FX%\System.Xaml.dll" ^
  /reference:"%FX%\System.Drawing.dll" /reference:"%FX%\System.Windows.Forms.dll" ^
  StageFlow\Program.cs
if errorlevel 1 exit /b 1

echo Build succeeded! Executables saved in releases\
pause
