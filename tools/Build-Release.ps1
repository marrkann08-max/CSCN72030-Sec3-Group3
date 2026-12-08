param([string]$OutputDirectory = 'artifacts/completion-candidate')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    dotnet test WATERSHIELD.sln -c Release -m:1 -nr:false -p:UseSharedCompilation=false --collect:'XPlat Code Coverage' --logger trx
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed; no release package created.' }
    & "$PSScriptRoot/Test-Coverage.ps1"
    dotnet publish src/Watershield.App/Watershield.App.csproj -c Release -r win-x64 --self-contained true -m:1 -nr:false -p:UseSharedCompilation=false -o $OutputDirectory
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
    $commit = (git rev-parse HEAD).Trim()
    $dirty = @(git status --porcelain).Count -ne 0
    [ordered]@{ BaseCommit = $commit; UncommittedChanges = $dirty; BuiltUtc = [DateTimeOffset]::UtcNow.ToString('O'); Configuration = 'Release'; Runtime = 'win-x64'; SelfContained = $true; ReleaseStatus = 'Candidate; reviewer, real usability evidence and demo rehearsal still required' } |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $OutputDirectory 'BUILD-INFO.json')
    Write-Output "Built candidate: $OutputDirectory/Watershield.App.exe"
} finally { Pop-Location }
