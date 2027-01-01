[CmdletBinding()]
param([switch] $Test)

$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $compiler = @('Framework64','Framework') |
        ForEach-Object { Join-Path $env:WINDIR "Microsoft.NET\$_\v4.0.30319\csc.exe" } |
        Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $compiler) { throw 'The .NET Framework C# compiler was not found.' }
    $null = New-Item -ItemType Directory -Force -Path 'build'
    $sources = @('src\Ink.cs','src\Paper.cs','src\Ui.cs','src\Retro.cs','src\Writer.cs')
    $flags = @('/nologo','/codepage:65001','/optimize+','/win32manifest:src\Redraw.manifest','/win32icon:src\Redraw.ico')
    & $compiler @flags /target:winexe /out:build\Redraw.exe @sources
    if ($LASTEXITCODE -ne 0) { throw 'Redraw build failed.' }
    Write-Output 'Built build\Redraw.exe'
    if ($Test) {
        foreach ($suite in @('Check','Bench','Slow')) {
            $out = "build\$suite.exe"
            & $compiler @flags /target:exe "/main:Redraw.$suite" "/out:$out" @sources "tests\$suite.cs"
            if ($LASTEXITCODE -ne 0) { throw "Failed to build $suite" }
            & ".\$out"
            if ($LASTEXITCODE -ne 0) { throw "$suite failed" }
        }
    }
}
finally {
    Pop-Location
}
