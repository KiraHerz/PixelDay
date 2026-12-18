param([switch]$Test)

$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path -LiteralPath $framework)) {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
}
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'The Windows .NET Framework 4.8 C# compiler was not found.'
}

function Invoke-PixelDayCompiler {
    & $compiler /nologo /langversion:5 /codepage:65001 /optimize+ @args
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed (exit code $LASTEXITCODE)." }
}

function Invoke-PixelDayTool([string]$Name) {
    & ".\$Name.exe"
    if ($LASTEXITCODE -ne 0) { throw "$Name failed (exit code $LASTEXITCODE)." }
}

# Keep generated files, test data and WPF snapshots together, outside the source tree.
$bin = Join-Path $PSScriptRoot 'bin'
[void][System.IO.Directory]::CreateDirectory($bin)
Push-Location -LiteralPath $bin
try {
    Invoke-PixelDayCompiler /target:exe /out:IconTool.exe /r:System.Drawing.dll ..\IconTool.cs ..\Pixels.cs
    Invoke-PixelDayTool IconTool

    $app = @("/lib:$framework\WPF", '@..\PixelDay.rsp')
    Invoke-PixelDayCompiler /target:winexe /out:PixelDay.exe @app
    Write-Host "Built $bin\PixelDay.exe"

    if ($Test) {
        Invoke-PixelDayCompiler /target:exe /out:Checks.exe /main:PixelDay.Checks @app ..\Checks.cs
        Invoke-PixelDayCompiler /target:exe /out:DaylightTests.exe ..\Daylight.cs ..\DaylightTests.cs
        Invoke-PixelDayCompiler /target:exe /out:ModelTests.exe /r:System.Xml.dll ..\Model.cs ..\ModelTests.cs
        Invoke-PixelDayTool Checks
        Invoke-PixelDayTool DaylightTests
        Invoke-PixelDayTool ModelTests
        Write-Host "Tests passed. PNG snapshots are in $bin"
    }
}
finally {
    Pop-Location
}

