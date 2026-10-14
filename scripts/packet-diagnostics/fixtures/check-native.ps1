$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
Push-Location $repoRoot
try {
    $fixtureDirectory = Join-Path $repoRoot 'artifacts\native-fixture'
    New-Item -ItemType Directory -Path $fixtureDirectory -Force | Out-Null
    $fixtureExe = Join-Path $fixtureDirectory 'PacketDiagnosticFixture.exe'
    & "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /platform:x86 /target:exe "/out:$fixtureExe" (Join-Path $PSScriptRoot 'PacketDiagnosticFixture.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Fixture compilation failed' }
    (Get-FileHash -Algorithm SHA256 -LiteralPath $fixtureExe).Hash | Set-Content (Join-Path $fixtureDirectory 'fixture.sha256')
    dotnet build scripts/packet-diagnostics/PacketDiagnostics.csproj --no-restore -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'Diagnostic build failed' }
    $results = @()
    foreach ($scenario in @('normal-a', 'normal-b', 'capture-error')) {
        $id = [guid]::NewGuid().ToString('N')
        $fixtureRun = Join-Path $fixtureDirectory "check-$id"
        $output = "artifacts/packet-diagnostics/fixture-$scenario-$id"
        $fixtureProcess = Start-Process -FilePath $fixtureExe -ArgumentList $fixtureRun -WindowStyle Hidden -PassThru
        $readyDeadline = [datetime]::UtcNow.AddSeconds(5)
        while (!(Test-Path "$fixtureRun.ready") -and [datetime]::UtcNow -lt $readyDeadline -and !$fixtureProcess.HasExited) { Start-Sleep -Milliseconds 50 }
        $ready = Get-Content "$fixtureRun.ready"
        $options = @('--fixture-receive', '--pid', $fixtureProcess.Id, '--fixture-address', $ready[1], '--seconds', 6, '--out', $output)
        if ($scenario -eq 'capture-error') { $options += @('--fixture-fail-after', 5) }
        dotnet run --no-build --project scripts/packet-diagnostics/PacketDiagnostics.csproj -- @options
        $diagnosticExit = $LASTEXITCODE
        if (!$fixtureProcess.WaitForExit(20000)) { throw 'Fixture failed to exit after detach' }
        $fixtureProcess.Refresh()
        $summary = Get-Content (Join-Path $output 'summary.json') -Raw | ConvertFrom-Json
        $expectedExit = if ($scenario -eq 'capture-error') { 1 } else { 0 }
        if ($diagnosticExit -ne $expectedExit -or $fixtureProcess.ExitCode -ne 0 -or !(Test-Path "$fixtureRun.done") -or $summary.restoreFailures -ne 0 -or $summary.firstChanceExceptions -ne 0 -or $summary.handoffFrames -lt 5) { throw "Fixture scenario failed: $scenario" }
        if ($summary.savedFrames -ne $summary.handoffFrames -or $summary.queueDrops -ne 0 -or $summary.invalidFrames -ne 0 -or $summary.readFailures -ne 0) { throw "Frame accounting failed: $scenario" }
        $results += [pscustomobject]@{scenario=$scenario; fixtureExit=$fixtureProcess.ExitCode; diagnosticExit=$diagnosticExit; capture=$output; frames=$summary.handoffFrames; drops=$summary.droppedFrames; shutdownFrames=$summary.shutdownFramesNotCaptured}
    }
    $results | ConvertTo-Json | Set-Content (Join-Path $fixtureDirectory 'checks.json')
    $results | Format-Table
    Write-Output 'PASS: synthetic x86 capture, new-thread coverage, normal detach, queued-trap cleanup, and capture-error cleanup; no game attachment.'
} finally { Pop-Location }
