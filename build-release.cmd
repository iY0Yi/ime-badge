@echo off
setlocal
cd /d "%~dp0"
call build-test.cmd || exit /b 1
build\selftest.exe --self-test || exit /b 1
call build.cmd release || exit /b 1
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /out:build\Package.exe ^
  /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll tools\Package.cs || exit /b 1
build\Package.exe || exit /b 1
