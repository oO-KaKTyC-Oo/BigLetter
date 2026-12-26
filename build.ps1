$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
New-Item -ItemType Directory -Force bin | Out-Null
$options = @('/nologo','/optimize+','/warnaserror+','/r:System.Windows.Forms.dll','/r:System.Drawing.dll')
& $csc @options /target:exe /main:Tests /out:bin\Tests.exe Capitalizer.cs Editor.cs Tests.cs
if ($LASTEXITCODE) { throw 'Test compilation failed' }
& .\bin\Tests.exe
if ($LASTEXITCODE) { throw 'Tests failed' }
& $csc @options /target:winexe /out:bin\BigLetter.exe Capitalizer.cs Editor.cs
if ($LASTEXITCODE) { throw 'Release compilation failed' }

