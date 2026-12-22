[CmdletBinding()]
param([ValidateSet('All','Build','Test','Check','Lint','Run','UI')][string]$Task='All')
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Push-Location $PSScriptRoot
try {
    $runtime = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
    if (!(Test-Path $runtime)) { throw 'Requires Windows x64 with .NET Framework 4.8.' }
    $sdk = dotnet --list-sdks | Where-Object { $_ -match '^([89]|[1-9]\d+)\.' } | Select-Object -Last 1
    if (!$sdk -or $sdk -notmatch '^(\S+)\s+\[(.+)\]') { throw 'Install .NET SDK 8 or newer.' }
    $compiler = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
    $sources = @(Get-ChildItem src -Filter *.cs -Recurse -File | Sort-Object Name | ForEach-Object { $_.FullName })
    $tests = @(Get-ChildItem tests -Filter *.cs -Recurse -File | Sort-Object Name | ForEach-Object { $_.FullName })
    $tools = @(Get-ChildItem tools -Filter *.cs -File | ForEach-Object { $_.FullName })
    $references = @('mscorlib', 'System', 'System.Core', 'System.Web.Extensions', 'System.Windows.Forms', 'System.Drawing',
        'WPF\UIAutomationClient', 'WPF\UIAutomationTypes', 'WPF\WindowsBase', 'System.Security')
    $flags = @('/noconfig','/nostdlib+','/langversion:latest','/utf8output','/nologo','/deterministic+',
        '/optimize+','/warn:4','/warnaserror+','/codepage:65001',"/pathmap:$PSScriptRoot=/_")
    foreach ($ref in $references) { $flags += "/reference:$runtime\$ref.dll" }
    $words = @('/resource:src/english.txt,XTyping.english.txt','/resource:src/syllables.txt,XTyping.syllables.txt')
    function Invoke-Compiler([string[]]$arguments) {
        & dotnet $compiler @flags @arguments
        if ($LASTEXITCODE -ne 0) { throw "Compiler exited with $LASTEXITCODE" }
    }
    New-Item -ItemType Directory -Force -Path dist | Out-Null
    if ($Task -in 'All','Lint') {
        $utf8 = [Text.UTF8Encoding]::new($false,$true)
        foreach ($file in ($sources + $tests + $tools)) {
            $s = [IO.File]::ReadAllText($file,$utf8)
            if ($s -match '(?m)[ \t]+\r?$|\t|^(<<<<<<<|>>>>>>>|=======)' -or $s -ne $s.Normalize()) {
                throw "Invalid whitespace, normalization or conflict in $file"
            }
        }
        Write-Host "Checked $($sources.Count + $tests.Count + $tools.Count) source files."
    }
    if ($Task -eq 'Check') {
        Invoke-Compiler (@('/target:library','/out:dist/check.dll') + $words + $sources)
    }
    if ($Task -in 'All','Check') {
        Invoke-Compiler (@('/target:exe','/out:dist/Release.exe') + $tools)
    }
    if ($Task -in 'All','Build','Run') {
        if (Test-Path dist/X-Typing.exe.sig) { Remove-Item dist/X-Typing.exe.sig }
        Invoke-Compiler (@('/target:winexe','/main:XTyping.Program','/out:dist/X-Typing.exe','/win32manifest:app.manifest') + $words + $sources)
    }
    if ($Task -in 'All','Test','UI') {
        $name = if ($Task -eq 'UI') { 'UITest' } else { 'Tests' }
        Invoke-Compiler (@('/target:exe','/debug:full','/main:XTyping.Tests',"/out:dist/$name.exe") + $words + $sources + $tests)
        & ".\dist\$name.exe" $Task
        if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
        if ($Task -ne 'UI') {
            $python = Get-Command python3, python -ErrorAction SilentlyContinue | Select-Object -First 1
            if (!$python) { throw 'Install Python 3.13 or newer to test server/report.py.' }
            & $python.Source server/test_report.py
            if ($LASTEXITCODE -ne 0) { throw 'Server tests failed.' }
        }
    }
    if ($Task -eq 'Run') { & .\dist\X-Typing.exe }
}
finally { Pop-Location }
