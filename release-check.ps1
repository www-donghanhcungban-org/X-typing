# Keep the framework on Windows when the system bash alias starts WSL.
$ErrorActionPreference = 'Stop'
$previousPath = $env:PATH
Push-Location $PSScriptRoot
try {
    $gitRoot = Split-Path -Parent (Split-Path -Parent (Get-Command git.exe).Source)
    $gitBin = Join-Path $gitRoot 'bin'
    if (!(Test-Path -LiteralPath (Join-Path $gitBin 'bash.exe'))) {
        throw 'Git for Windows with Git Bash is required.'
    }
    $env:PATH = "$gitBin;$previousPath"
    python3 .xtemplates/scripts/xt.py release-check @args
    $result = $LASTEXITCODE
}
finally {
    $env:PATH = $previousPath
    Pop-Location
}
exit $result
