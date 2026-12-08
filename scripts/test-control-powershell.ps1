$ErrorActionPreference = "Stop"
$ScriptDir = if ($PSScriptRoot) { Split-Path -Parent $PSScriptRoot } else { (Get-Location).Path }
$tokens = $null
$errors = $null
$source = [IO.File]::ReadAllText((Join-Path $ScriptDir "control.ps1"))
$ast = [System.Management.Automation.Language.Parser]::ParseInput($source, [ref]$tokens, [ref]$errors)
if ($errors.Count) { throw ($errors -join [Environment]::NewLine) }
$ast.FindAll({ param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $false) |
    ForEach-Object { Invoke-Expression $_.Extent.Text }
$DbName = "isolated_fixture"
$DbUser = "isolated_admin"
$DbPass = "isolated-administrative-password"
$DbAppUser = "residency_app"
$DbAppPass = "isolated-application-password"
$DbPort = 5439
$EnvConfig = @{ JWT_SECRET = "fixture"; DB_APP_USER = $DbAppUser; DB_APP_PASSWORD = $DbAppPass }
$script:Calls = @()
$script:Failure = $null
$script:RolePayloads = @()

function Ensure-Dependency {}
function Assert-DockerTls {}
function Ask-Scope { "4" }
function Ask-ServiceMode { "docker" }
function Get-Service { throw "Docker mode must not enumerate host PostgreSQL services." }
function docker {
    $command = $args -join ' '
    $script:Calls += $command
    if ($command -match 'exec .*DB_APP_USER') {
        if ($env:DB_APP_USER -ne $DbAppUser -or $env:DB_APP_PASSWORD -ne $DbAppPass) {
            throw "The application role credentials were not forwarded in the environment."
        }
        $script:RolePayloads += ($input | Out-String)
    }
    $global:LASTEXITCODE = if ($script:Failure -and $command -match $script:Failure) { 17 } else { 0 }
}
Action-Start
if (-not ($Calls -match 'compose pull --policy missing postgres postgres_replica proxy')) { throw 'Public images must be prepared before startup.' }
foreach ($pattern in 'up .*postgres_replica', 'build backend frontend$', 'up .*--no-build .*backend backend-2', 'up .*--no-build .*frontend', 'up .*--wait .*proxy') {
    if (-not ($Calls -match $pattern)) { throw "Missing Compose operation: $pattern" }
}
$buildCall = [Array]::IndexOf($Calls, "compose build backend frontend")
$startCall = [Array]::IndexOf($Calls, "compose up -d --no-build --pull never --no-deps --wait --wait-timeout 180 backend backend-2")
if ($buildCall -lt 0 -or $startCall -le $buildCall) {
    throw "Both API containers must start after the local image is built."
}
if ($RolePayloads.Count -ne 2 -or $RolePayloads[0] -notmatch 'APP_PROVISION_SQL' -or
    -not ($Calls -match 'postgres_replica sh -s -- --hba-only')) {
    throw "Missing isolated role provisioning in primary and replica."
}
if (($Calls -join ' ').Contains($DbAppPass) -or ($Calls -join ' ').Contains($DbPass)) {
    throw "A password appeared in Docker's command arguments."
}
$pullCall = [Array]::IndexOf($Calls, "compose pull --policy missing postgres postgres_replica proxy")
$firstStart = @($Calls | Where-Object { $_ -match '^compose up ' })[0]
$firstStartCall = [Array]::IndexOf($Calls, $firstStart)
if ($pullCall -lt 0 -or $firstStartCall -le $buildCall -or $firstStartCall -le $pullCall) {
    throw "All image dependencies must be prepared before the first service starts."
}
if (@($Calls -match '^compose build ').Count -ne 1 -or ($Calls -match '^compose pull .*backend')) {
    throw "Application images must build once and must not be pulled."
}

$script:Calls = @()
$script:Failure = '^compose pull '
$caught = $false
try { Action-Start } catch { $caught = $true }
if (-not $caught -or ($Calls -match '^compose up |^compose build ')) {
    throw "Startup continued after public images could not be downloaded."
}

$script:Calls = @()
$script:Failure = $null
Action-RecreateServices
$recreatePull = [Array]::IndexOf($Calls, "compose pull --policy missing postgres postgres_replica proxy")
$recreateBuild = [Array]::IndexOf($Calls, "compose build backend frontend")
$firstRecreate = @($Calls | Where-Object { $_ -match '^compose up ' })[0]
if ($recreatePull -lt 0 -or $recreateBuild -lt 0 -or
    [Array]::IndexOf($Calls, $firstRecreate) -le [Math]::Max($recreatePull, $recreateBuild)) {
    throw "Recreation must prepare its public and local images before replacing any service."
}

$script:Calls = @()
$script:Failure = 'up .*backend backend-2'
$caught = $false
try { Action-Start } catch { $caught = $true }
if (-not $caught -or ($Calls -match 'up .*proxy')) { throw "The backend failure did not stop startup." }

$script:Calls = @()
$script:Failure = 'build backend frontend$'
$caught = $false
try { Action-Start } catch { $caught = $true }
if (-not $caught -or ($Calls -match 'up .*backend backend-2')) { throw "Startup continued after the local image build failed." }

$caught = $false
try { Start-BackendInMode "local" "docker" } catch {
    $caught = $_.Exception.Message -like "*docker-compose.dev.yml*"
}
if (-not $caught) { throw "Host start with unpublished PostgreSQL was not rejected." }

$script:Calls = @()
$script:Failure = 'exec .*DB_APP_USER .*postgres sh -s$'
$caught = $false
try { Action-Start } catch { $caught = $_.Exception.Message -like '*acceso de la aplicación*' }
if (-not $caught -or ($Calls -match 'up .*postgres_replica|up .*backend backend-2')) {
    throw "Failed primary role provisioning did not stop the startup."
}
$script:Calls = @()
$script:Failure = $null
function dotnet { $script:Calls += "dotnet $($args -join ' ')"; $global:LASTEXITCODE = 0 }
function npm.cmd {
    $script:Calls += "npm $($args -join ' ')"
    $global:LASTEXITCODE = if ($args -contains "ls") { 1 } else { 0 }
}
Prepare-LocalBackend
Prepare-LocalFrontend
if (-not ($Calls -match '^dotnet restore ') -or
    -not ($Calls -match '^npm --prefix .* ls .*') -or
    -not ($Calls -match '^npm --prefix .* ci --include=dev$')) {
    throw "Local preflight must restore .NET and install missing frontend packages from the lockfile."
}
$tlsFunction = $ast.Find({
    param($node)
    $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq "Assert-DockerTls"
}, $false)
Invoke-Expression $tlsFunction.Extent.Text
function Test-Path { param($LiteralPath, $PathType) return $LiteralPath -like "*residencias.crt" }
$caught = $false
try { Assert-DockerTls } catch { $caught = $_.Exception.Message -like "*TLS está incompleto*" }
if (-not $caught) { throw "A partial TLS pair must not be overwritten." }

# Verify Action-RecreateDb preflight (Docker & Local) and Ensure-Dependency winget download
$script:Calls = @()
$script:Failure = $null
$BackupDir = Join-Path ([IO.Path]::GetTempPath()) ("residencias-ps-test-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $BackupDir -Force | Out-Null
try {
    function Read-Host { "1" }
    function Stop-ConflictingDb {}
    function Apply-MigrationsDocker {}
    Action-RecreateDb
    $dbPull = [Array]::IndexOf($Calls, "compose pull --policy missing postgres postgres_replica")
    $dbDump = [Array]::IndexOf($Calls, "exec $DbContainer pg_dump -U $DbUser -d $DbName --clean --if-exists")
    if ($dbPull -lt 0 -or $dbDump -lt 0 -or $dbDump -le $dbPull) {
        throw "Action-RecreateDb must prepare Docker images before running backup."
    }

    $script:Calls = @()
    $script:Failure = '^compose pull '
    $caught = $false
    try { Action-RecreateDb } catch { $caught = $true }
    if (-not $caught -or ($Calls -match '^exec |^compose stop |^compose rm ')) {
        throw "Failed Docker preflight in Action-RecreateDb must stop before backup or container changes."
    }

    $script:Calls = @()
    $script:Failure = $null
    $script:PromptAnswers = @("2", "1")
    $script:PromptIdx = 0
    function Read-Host { $ans = $script:PromptAnswers[$script:PromptIdx]; $script:PromptIdx++; return $ans }
    function Ensure-Dependency {
        param([string]$CommandName, [string]$FriendlyName, [string]$WingetId, [switch]$InstallMissing)
        $script:Calls += "ensure:$CommandName`:$InstallMissing"
        return $true
    }
    function pg_dump { $script:Calls += "pg_dump" }
    function psql { $script:Calls += "psql" }
    Action-RecreateDb
    $ePsql = [Array]::IndexOf($Calls, "ensure:psql:True")
    $ePgDump = [Array]::IndexOf($Calls, "ensure:pg_dump:True")
    $runDump = [Array]::IndexOf($Calls, "pg_dump")
    if ($ePsql -lt 0 -or $ePgDump -lt 0 -or $runDump -le $ePsql -or $runDump -le $ePgDump) {
        throw "Local Action-RecreateDb must ensure psql and pg_dump with -InstallMissing before backup."
    }
} finally {
    Remove-Item -LiteralPath $BackupDir -Recurse -Force -ErrorAction SilentlyContinue
}

$ensureFn = $ast.Find({
    param($node)
    $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq "Ensure-Dependency"
}, $false)
Invoke-Expression $ensureFn.Extent.Text
$script:WingetCalls = @()
$script:ToolInstalled = $false
function Get-Command {
    param([string]$Name)
    if ($Name -eq "winget") { return @{ Name = "winget" } }
    if ($Name -eq "dummytool" -and $script:ToolInstalled) { return @{ Name = "dummytool" } }
    return $null
}
function winget {
    $script:WingetCalls += ($args -join ' ')
    $script:ToolInstalled = $true
    $global:LASTEXITCODE = 0
}
$installed = Ensure-Dependency "dummytool" "Dummy Tool" "Dummy.Tool" -InstallMissing
if (-not $installed -or $script:WingetCalls.Count -ne 1 -or $script:WingetCalls[0] -notmatch 'install --id Dummy\.Tool') {
    throw "Ensure-Dependency must download and install missing dependencies via winget."
}

Write-Output "OK: PowerShell replica startup, credential handoff, failure handling and private PostgreSQL."
