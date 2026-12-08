# ==============================================================================
# Script: control.ps1
# Descripción: Panel unificado de control (Windows PowerShell) para TecNM Residencias.
#   Reemplaza start-all.ps1, start-backend.ps1 y start-frontend.ps1.
#   Soporta modo Contenerizado (Docker) y Local/Nativo, verificación de
#   dependencias bajo demanda, y recreación de BD (con o sin respaldo).
# ==============================================================================

$ErrorActionPreference = "Stop"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $ScriptDir

$RunDir = Join-Path $ScriptDir ".run"
if (-not (Test-Path $RunDir)) { New-Item -ItemType Directory -Path $RunDir | Out-Null }
$BackupDir = Join-Path $ScriptDir "backups"
if (-not (Test-Path $BackupDir)) { New-Item -ItemType Directory -Path $BackupDir | Out-Null }

# Cargar .env si existe
$EnvConfig = @{
    DB_NAME           = "postgre_recidencias"
    DB_USER           = "residency_user"
    DB_PASSWORD       = ""
    DB_APP_USER       = "residency_app"
    DB_APP_PASSWORD   = ""
    JWT_SECRET        = ""
    DB_EXTERNAL_PORT  = "5439"
    DB_REPLICA_EXTERNAL_PORT = "5440"
    BACKEND_2_PORT    = "5186"
    BACKEND_PORT      = "5185"
    FRONTEND_PORT     = "5085"
    PROXY_PORT        = "8080"
}

function New-HexSecret {
    param([int]$Bytes = 24)
    $buffer = New-Object byte[] $Bytes
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($buffer) } finally { $rng.Dispose() }
    return ([System.BitConverter]::ToString($buffer) -replace '-', '').ToLowerInvariant()
}

function Set-EnvFileValue {
    param([string]$Path, [string]$Key, [string]$Value)
    if (-not $Path) { return }
    $lines = if (Test-Path -LiteralPath $Path) { @(Get-Content -LiteralPath $Path -Encoding UTF8) } else { @() }
    $updated = $false
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match "^\s*$([regex]::Escape($Key))=") {
            $lines[$i] = "$Key=$Value"
            $updated = $true
            break
        }
    }
    if (-not $updated) { $lines += "$Key=$Value" }
    Set-Content -LiteralPath $Path -Value $lines -Encoding UTF8
}

if (-not $env:COMPOSE_FILE) { $env:COMPOSE_FILE = Join-Path $ScriptDir "docker-compose.yml" }
function Ensure-DbCredentials {
    param([switch]$ForceSummary)
    $created = $false
    if ($EnvFile -and $EnvExampleFile -and -not (Test-Path -LiteralPath $EnvFile) -and (Test-Path -LiteralPath $EnvExampleFile)) {
        Copy-Item -LiteralPath $EnvExampleFile -Destination $EnvFile
        Write-Host "   📄 Archivo .env creado desde .env.example." -ForegroundColor Green
    }
    if ([string]::IsNullOrWhiteSpace($DbPass)) {
        if ([Environment]::UserInteractive) {
            Write-Host "`n🔑 Configuración inicial de PostgreSQL (se guarda una sola vez en .env)" -ForegroundColor Cyan
            $inUser = Read-Host "👉 Usuario ADMIN PostgreSQL [$DbUser]"
            if (-not [string]::IsNullOrWhiteSpace($inUser)) {
                $script:DbUser = $inUser.Trim()
                $EnvConfig["DB_USER"] = $script:DbUser
                Set-EnvFileValue $EnvFile "DB_USER" $script:DbUser
            }
            $sec = Read-Host "👉 Contraseña ADMIN PostgreSQL ($DbUser) [Enter = generar para BD nueva]" -AsSecureString
            if ($sec.Length -gt 0) {
                $bstr = [System.Runtime.InteropServices.Marshal]::SecureStringToBSTR($sec)
                try { $script:DbPass = [System.Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) } finally { [System.Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }
            }
        }
        if ([string]::IsNullOrWhiteSpace($DbPass)) { $script:DbPass = New-HexSecret 24 }
        $EnvConfig["DB_PASSWORD"] = $script:DbPass
        Set-EnvFileValue $EnvFile "DB_PASSWORD" $script:DbPass
        $created = $true
    }
    if ([string]::IsNullOrWhiteSpace($DbAppPass) -or $DbAppPass -eq $DbPass) {
        if ([Environment]::UserInteractive) {
            $inAppUser = Read-Host "👉 Usuario de API para la BD [$DbAppUser] (distinto a $DbUser)"
            if (-not [string]::IsNullOrWhiteSpace($inAppUser) -and $inAppUser.Trim() -ne $DbUser) {
                $script:DbAppUser = $inAppUser.Trim()
                $EnvConfig["DB_APP_USER"] = $script:DbAppUser
                Set-EnvFileValue $EnvFile "DB_APP_USER" $script:DbAppUser
            }
            $secApp = Read-Host "👉 Contraseña de API PostgreSQL ($DbAppUser, distinta a la admin) [Enter = generar]" -AsSecureString
            if ($secApp.Length -gt 0) {
                $bstrApp = [System.Runtime.InteropServices.Marshal]::SecureStringToBSTR($secApp)
                try { $script:DbAppPass = [System.Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstrApp) } finally { [System.Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstrApp) }
            }
        }
        if ([string]::IsNullOrWhiteSpace($DbAppPass) -or $DbAppPass -eq $DbPass) { $script:DbAppPass = New-HexSecret 24 }
        $EnvConfig["DB_APP_PASSWORD"] = $script:DbAppPass
        Set-EnvFileValue $EnvFile "DB_APP_PASSWORD" $script:DbAppPass
        $created = $true
    }
    if ([string]::IsNullOrWhiteSpace($EnvConfig["JWT_SECRET"]) -or $EnvConfig["JWT_SECRET"].Length -lt 32) {
        $EnvConfig["JWT_SECRET"] = New-HexSecret 32
        Set-EnvFileValue $EnvFile "JWT_SECRET" $EnvConfig["JWT_SECRET"]
    }
    if ($created -or $ForceSummary) {
        Write-Host "`n📋 Credenciales PostgreSQL para '$DbName':" -ForegroundColor Cyan
        Write-Host "   • Admin BD : usuario $DbUser | contraseña $DbPass" -ForegroundColor White
        Write-Host "   • API App  : usuario $DbAppUser | contraseña $DbAppPass" -ForegroundColor White
    }
}

$EnvFile = Join-Path $ScriptDir ".env"
$EnvExampleFile = Join-Path $ScriptDir ".env.example"
if (Test-Path $EnvFile) {
    Get-Content -LiteralPath $EnvFile -Encoding UTF8 | ForEach-Object {
        if ($_ -match "^\s*([^#][^=]+)=(.*)$") {
            $k = $matches[1].Trim()
            $v = $matches[2].Trim()
            if ($v.Length -ge 2 -and (($v.StartsWith("'") -and $v.EndsWith("'")) -or
                ($v.StartsWith('"') -and $v.EndsWith('"')))) {
                $v = $v.Substring(1, $v.Length - 2)
            }
            $EnvConfig[$k] = $v
        }
    }
}

$DbName       = $EnvConfig["DB_NAME"]
$DbUser       = $EnvConfig["DB_USER"]
$DbPass       = if ($env:DB_PASSWORD) { $env:DB_PASSWORD } else { $EnvConfig["DB_PASSWORD"] }
$DbAppUser    = if ($env:DB_APP_USER) { $env:DB_APP_USER } else { $EnvConfig["DB_APP_USER"] }
$DbAppPass    = if ($env:DB_APP_PASSWORD) { $env:DB_APP_PASSWORD } else { $EnvConfig["DB_APP_PASSWORD"] }
$DbPort       = [int]$EnvConfig["DB_EXTERNAL_PORT"]
$BackendPort  = [int]$EnvConfig["BACKEND_PORT"]
$FrontendPort = [int]$EnvConfig["FRONTEND_PORT"]
$ProxyPort    = [int]$EnvConfig["PROXY_PORT"]

$DbContainer       = "residencia-v2-db"
$BackendContainer  = "residencia-v2-backend"
$FrontendContainer = "residencia-v2-frontend"
$BackendReplicaContainer = "residencia-v2-backend-2"
$DbReplicaContainer = "residencia-v2-db-replica"
$ProxyContainer    = "residencia-v2-proxy"

function Ensure-Dependency {
    param(
        [string]$CommandName,
        [string]$FriendlyName,
        [string]$WingetId,
        [switch]$InstallMissing,
        [scriptblock]$IsReady = { param($Name) Get-Command $Name -ErrorAction SilentlyContinue }
    )

    if (& $IsReady $CommandName) { return $true }
    if (-not $InstallMissing -and (Read-Host "Falta $FriendlyName. ¿Instalar con winget? [S/n]") -match "^[nN]") {
        throw "Instalación de $FriendlyName cancelada."
    }
    if (-not (Get-Command "winget" -ErrorAction SilentlyContinue)) {
        throw "Instala $FriendlyName manualmente. winget no está disponible."
    }

    Write-Host "Instalando $FriendlyName..." -ForegroundColor Yellow
    winget install --id $WingetId -e --accept-source-agreements --accept-package-agreements | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "Falló la instalación de $FriendlyName (código $LASTEXITCODE)." }

    $machinePath = [Environment]::GetEnvironmentVariable("Path", "Machine")
    $userPath = [Environment]::GetEnvironmentVariable("Path", "User")
    $env:Path = "$machinePath;$userPath;$env:Path"
    if (-not (& $IsReady $CommandName)) {
        throw "$FriendlyName sigue sin estar disponible. Abre otra terminal y vuelve a intentar."
    }
    return $true
}

function Invoke-Compose {
    docker compose @args
    if ($LASTEXITCODE -ne 0) {
        throw "Falló Docker Compose (código $LASTEXITCODE). Revisa el error anterior."
    }
}

function Assert-DockerReady {
    Ensure-Dependency "docker" "Docker Desktop" "Docker.DockerDesktop" -InstallMissing | Out-Null
    Invoke-Compose version --short | Out-Null
    docker info --format '{{.ServerVersion}}' | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Docker Desktop no está listo. Inicia el motor y vuelve a intentar." }
    Invoke-Compose config --quiet
}

function Assert-DockerTls {
    $directory = Join-Path $ScriptDir "docker/nginx/certs"
    $cert = Join-Path $directory "residencias.crt"
    $key = Join-Path $directory "residencias.key"
    if ((Test-Path -LiteralPath $cert) -or (Test-Path -LiteralPath $key)) {
        if (-not ((Test-Path -LiteralPath $cert -PathType Leaf) -and
                  (Test-Path -LiteralPath $key -PathType Leaf) -and
                  (Get-Item -LiteralPath $cert).Length -gt 0 -and
                  (Get-Item -LiteralPath $key).Length -gt 0)) {
            throw "El par TLS está incompleto. Recupera el certificado y la clave correspondientes."
        }
        return
    }

    $gitOpenSsl = Join-Path $env:ProgramFiles "Git/usr/bin/openssl.exe"
    $openssl = Get-Command openssl.exe -ErrorAction SilentlyContinue
    if ($openssl) {
        $opensslPath = $openssl.Source
    } else {
        Ensure-Dependency "openssl.exe" "Git para Windows (OpenSSL)" "Git.Git" -InstallMissing -IsReady {
            Test-Path -LiteralPath $gitOpenSsl -PathType Leaf
        } | Out-Null
        $opensslPath = $gitOpenSsl
    }

    New-Item -ItemType Directory -Path $directory -Force | Out-Null
    $token = [Guid]::NewGuid().ToString("N")
    $tempCert = Join-Path $directory "residencias-$token.crt"
    $tempKey = Join-Path $directory "residencias-$token.key"
    $oldOpenSslConf = $env:OPENSSL_CONF
    try {
        if ($opensslPath -eq $gitOpenSsl -and -not $env:OPENSSL_CONF) {
            $env:OPENSSL_CONF = Join-Path $env:ProgramFiles "Git/usr/ssl/openssl.cnf"
        }
        & $opensslPath req -x509 -nodes -days 365 -newkey rsa:2048 -keyout $tempKey -out $tempCert -subj "/CN=residencias.tecnm-monclova.local" -addext "subjectAltName=DNS:residencias.tecnm-monclova.local,DNS:localhost,IP:127.0.0.1"
        if ($LASTEXITCODE -ne 0) { throw "Falló la generación del par TLS local (código $LASTEXITCODE)." }
        Move-Item -LiteralPath $tempKey -Destination $key
        Move-Item -LiteralPath $tempCert -Destination $cert
    } finally {
        $env:OPENSSL_CONF = $oldOpenSslConf
        foreach ($path in $tempKey, $tempCert) {
            if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path }
        }
    }
}

function Prepare-DockerDependencies {
    param([string[]]$Images, [string[]]$BuildServices)
    if ($BuildServices -or ($Images -contains "postgres")) { Ensure-DbCredentials }
    Assert-DockerReady
    if ($BuildServices -or $Images -contains "proxy") { Assert-DockerTls }
    if ($Images) { Invoke-Compose pull --policy missing @Images }
    if ($BuildServices) { Invoke-Compose build @BuildServices }
}

function Prepare-LocalBackend {
    Ensure-DbCredentials
    Ensure-Dependency "dotnet" ".NET 10 SDK" "Microsoft.DotNet.SDK.10" -InstallMissing -IsReady {
        param($Name)
        if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) { return $false }
        $versions = & $Name --list-sdks
        return ($LASTEXITCODE -eq 0 -and [bool]($versions -match '^10\.'))
    } | Out-Null
    $project = Join-Path $ScriptDir "src/backend/TecNM.Residency.csproj"
    dotnet restore $project
    if ($LASTEXITCODE -ne 0) { throw "Falló la restauración de paquetes de .NET (código $LASTEXITCODE)." }
}

function Prepare-LocalFrontend {
    Ensure-Dependency "node" "Node.js compatible con Vite" "OpenJS.NodeJS.LTS" -InstallMissing -IsReady {
        param($Name)
        if (-not (Get-Command $Name -ErrorAction SilentlyContinue) -or
            -not (Get-Command "npm.cmd" -ErrorAction SilentlyContinue)) { return $false }
        $version = & $Name --version
        if ($LASTEXITCODE -ne 0 -or $version -notmatch '^v(?<major>\d+)\.(?<minor>\d+)') { return $false }
        $major = [int]$Matches.major
        $minor = [int]$Matches.minor
        # src/frontend/package-lock.json, engines.node de Vite.
        return (($major -eq 20 -and $minor -ge 19) -or
                ($major -eq 22 -and $minor -ge 12) -or $major -gt 22)
    } | Out-Null
    if (-not (Get-Command "npm.cmd" -ErrorAction SilentlyContinue)) {
        throw "Falta npm.cmd en la instalación de Node.js. Repara Node.js antes de iniciar."
    }
    $frontend = Join-Path $ScriptDir "src/frontend"
    npm.cmd --prefix $frontend ls --all --include=dev --silent | Out-Null
    if ($LASTEXITCODE -ne 0 -or
        -not (Test-Path -LiteralPath (Join-Path $frontend "node_modules/.bin/vite.cmd") -PathType Leaf) -or
        -not (Test-Path -LiteralPath (Join-Path $frontend "node_modules/.bin/vue-tsc.cmd") -PathType Leaf)) {
        npm.cmd --prefix $frontend ci --include=dev
        if ($LASTEXITCODE -ne 0) { throw "Falló npm ci (código $LASTEXITCODE)." }
    }
    if (Test-Path -LiteralPath (Join-Path $frontend "node_modules/vite") -PathType Container) {
        Push-Location $frontend
        try {
            node scripts/check-layout.mjs
            if ($LASTEXITCODE -ne 0) { throw "Falló check-layout.mjs (código $LASTEXITCODE)." }
        } finally {
            Pop-Location
        }
    }
}

function Test-PortListening {
    param([int]$Port)
    $conn = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue
    return ($null -ne $conn)
}

function Test-ContainerRunning {
    param([string]$Name)
    if (-not (Get-Command "docker" -ErrorAction SilentlyContinue)) { return $false }
    $out = docker ps --filter "name=^$Name$" --filter "status=running" --format "{{.Names}}" 2>$null
    return ($out -eq $Name)
}

function Get-ServiceStatus {
    param([int]$Port, [string]$ContainerName, [string]$PidFile)
    if (Test-ContainerRunning $ContainerName) {
        return @{ Text = "● ACTIVO [Docker]"; Color = "Green" }
    }
    if ($PidFile -and (Test-Path $PidFile)) {
        $procId = Get-Content $PidFile -ErrorAction SilentlyContinue
        if ($procId -and (Get-Process -Id $procId -ErrorAction SilentlyContinue)) {
            return @{ Text = "● ACTIVO [Local PID $procId]"; Color = "Magenta" }
        }
    }
    if (Test-PortListening $Port) {
        return @{ Text = "● ACTIVO [Nativo/Puerto $Port]"; Color = "Yellow" }
    }
    return @{ Text = "○ DETENIDO"; Color = "Red" }
}

function Print-Header {
    Clear-Host
    Write-Host "========================================================================" -ForegroundColor Cyan
    Write-Host "   🏛️  TecNM Campus Monclova — Panel de Control (Residencias V2)       " -ForegroundColor Cyan
    Write-Host "========================================================================" -ForegroundColor Cyan
    Write-Host ("  {0,-24} | {1,-10} | {2}" -f "Servicio", "Puerto", "Estado") -ForegroundColor White
    Write-Host "  -------------------------+------------+-------------------------------" -ForegroundColor DarkGray

    $services = @(
        @{ Name = "🐘 PostgreSQL (BD)";    Port = $DbPort;       Container = $DbContainer;       Pid = "" },
        @{ Name = "PostgreSQL (Répl.)";   Port = [int]$EnvConfig["DB_REPLICA_EXTERNAL_PORT"]; Container = $DbReplicaContainer; Pid = "" },
        @{ Name = "Backend (Réplica)";    Port = [int]$EnvConfig["BACKEND_2_PORT"]; Container = $BackendReplicaContainer; Pid = "" },
        @{ Name = "⚙️  Backend (.NET 10)"; Port = $BackendPort;  Container = $BackendContainer;  Pid = (Join-Path $RunDir "backend.pid") },
        @{ Name = "🌐 Frontend (Vue 3)";  Port = $FrontendPort; Container = $FrontendContainer; Pid = (Join-Path $RunDir "frontend.pid") },
        @{ Name = "🛡️  Nginx Proxy";       Port = $ProxyPort;    Container = $ProxyContainer;    Pid = "" }
    )
    foreach ($svc in $services) {
        $st = Get-ServiceStatus -Port $svc.Port -ContainerName $svc.Container -PidFile $svc.Pid
        Write-Host ("  {0,-24} | {1,-10} | " -f $svc.Name, $svc.Port) -NoNewline
        Write-Host $st.Text -ForegroundColor $st.Color
    }
    Write-Host "========================================================================`n" -ForegroundColor Cyan
}

function Ask-Scope {
    param([string]$Verb, [bool]$IncludeDb = $false)
    Write-Host "`n📌 ¿Qué deseas $Verb?" -ForegroundColor Cyan
    Write-Host "   1) Solo Backend (.NET API)"
    Write-Host "   2) Solo Frontend (Vue 3)"
    Write-Host "   3) Ambos (Backend + Frontend)"
    if ($IncludeDb) {
        Write-Host "   4) Base de Datos (PostgreSQL)"
        Write-Host "   5) Todo el Stack (BD + Backend + Frontend + Proxy)"
    } else {
        Write-Host "   4) Todo el Stack (BD + Backend + Frontend + Proxy)"
    }
    Write-Host "   0) Volver"
    return (Read-Host "👉 Elige una opción")
}

function Apply-MigrationsDocker {
    Invoke-Compose up -d --no-recreate --wait --wait-timeout 180 --pull missing postgres
    $directory = Join-Path $ScriptDir "docs/database/migrations"
    $previousEncoding = $OutputEncoding
    try {
        $OutputEncoding = [Text.UTF8Encoding]::new($false)
        $schemaPath = Join-Path $ScriptDir "docs/database/01_schema_and_essential_seeds.sql"
        $viewsPath = Join-Path $ScriptDir "docs/database/02_views_and_triggers.sql"
        if ((Test-Path -LiteralPath $schemaPath -PathType Leaf) -and (Test-Path -LiteralPath $viewsPath -PathType Leaf)) {
            $hasRoles = ("SELECT to_regclass('public.roles') IS NOT NULL;" | docker compose exec -T -u postgres postgres sh -c 'exec psql -X -At -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB"' 2>$null)
            if ($LASTEXITCODE -eq 0 -and ($hasRoles -join "").Trim() -eq "f") {
                Write-Host "Base de datos sin esquema inicial: aplicando 01_schema_and_essential_seeds.sql y 02_views_and_triggers.sql..." -ForegroundColor Cyan
                ([IO.File]::ReadAllText($schemaPath)).Replace([string][char]13, '') | docker compose exec -T -u postgres postgres sh -c 'exec psql -X -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB"'
                if ($LASTEXITCODE -ne 0) { throw "Falló 01_schema_and_essential_seeds.sql." }
                ([IO.File]::ReadAllText($viewsPath)).Replace([string][char]13, '') | docker compose exec -T -u postgres postgres sh -c 'exec psql -X -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB"'
                if ($LASTEXITCODE -ne 0) { throw "Falló 02_views_and_triggers.sql." }
            }
        }
        foreach ($migration in Get-Content -LiteralPath (Join-Path $directory "current.txt")) {
            $sql = [IO.File]::ReadAllText((Join-Path $directory $migration))
            $sql.Replace([string][char]13, '') | docker compose exec -T -u postgres postgres sh -c 'exec psql -X -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB"'
            if ($LASTEXITCODE -ne 0) { throw "Falló la migración $migration. Se detuvo la operación." }
        }
    } finally {
        $OutputEncoding = $previousEncoding
    }
    Write-Host "Migraciones verificadas." -ForegroundColor Green
}

function Initialize-DockerAppRole {
    param([string]$Service, [switch]$HbaOnly)
    $sql = [IO.File]::ReadAllText((Join-Path $ScriptDir "docs/database/security/provision-app.sql"))
    $initializer = [IO.File]::ReadAllText((Join-Path $ScriptDir "docker/postgres/provision-app.sh"))
    $payload = @(
        'APP_PROVISION_SQL=$(awk 1 <<''RESIDENCIAS_SQL'''
        $sql.TrimEnd()
        "RESIDENCIAS_SQL"
        ")"
        $initializer.TrimEnd()
        'exit #'
    ) -join [char]10
    $previousUser, $previousPassword, $previousEncoding = $env:DB_APP_USER, $env:DB_APP_PASSWORD, $OutputEncoding
    try {
        $env:DB_APP_USER = $DbAppUser
        $env:DB_APP_PASSWORD = $DbAppPass
        $OutputEncoding = [Text.UTF8Encoding]::new($false)
        $command = @("exec", "-T", "-u", "postgres", "-e", "DB_APP_USER", "-e", "DB_APP_PASSWORD", $Service, "sh", "-s")
        if ($HbaOnly) { $command += @("--", "--hba-only") }
        $payload.Replace([string][char]13, '') | docker compose @command
        if ($LASTEXITCODE -ne 0) { throw "No se pudo preparar el acceso de la aplicación en $Service." }
    } finally {
        $env:DB_APP_USER = $previousUser
        $env:DB_APP_PASSWORD = $previousPassword
        $OutputEncoding = $previousEncoding
    }
}

function Ask-ServiceMode {
    param([string]$ServiceLabel, [string]$DefaultOpt = "1")
    Write-Host "`n🔀 ¿Dónde deseas ejecutar $ServiceLabel?" -ForegroundColor Cyan
    Write-Host "   1) Contenerizado (Docker)"
    Write-Host "   2) Local / Nativo (sin contenedor)"
    $choice = Read-Host "👉 Elige una opción [1/2] (por defecto $DefaultOpt)"
    if ([string]::IsNullOrWhiteSpace($choice)) { $choice = $DefaultOpt }
    if ($choice -eq "2") { return "local" }
    return "docker"
}

function Stop-ConflictingDb {
    param([string]$TargetMode)
    if ($TargetMode -eq "local" -and
        ((Test-ContainerRunning $DbContainer) -or (Test-ContainerRunning $DbReplicaContainer))) {
        Invoke-Compose stop postgres_replica postgres
    }
}

function Start-DbInMode {
    param([string]$DbMode, [switch]$Prepared)
    if ($DbMode -eq "docker") {
        if ([string]::IsNullOrWhiteSpace($DbPass) -or [string]::IsNullOrWhiteSpace($DbAppPass)) {
            throw "Configura DB_PASSWORD y DB_APP_PASSWORD antes de iniciar PostgreSQL en Docker."
        }
        if (-not $Prepared) { Prepare-DockerDependencies -Images @("postgres", "postgres_replica") }
        Apply-MigrationsDocker
        Initialize-DockerAppRole "postgres"
        Invoke-Compose up -d --no-recreate --wait --wait-timeout 180 --pull missing postgres_replica
        Initialize-DockerAppRole "postgres_replica" -HbaOnly
    } else {
        Stop-ConflictingDb $DbMode
        Write-Host "[BD] Usando PostgreSQL nativo en 127.0.0.1:$DbPort." -ForegroundColor Yellow
    }
}

function Start-BackendInMode {
    param([string]$BeMode, [string]$DbMode, [switch]$Prepared)
    if ([string]::IsNullOrWhiteSpace($DbAppPass) -or [string]::IsNullOrWhiteSpace($EnvConfig["JWT_SECRET"])) {
        throw "Configura DB_APP_PASSWORD y JWT_SECRET antes de iniciar el backend."
    }
    if ($BeMode -eq "docker") {
        if (-not $Prepared) { Prepare-DockerDependencies -BuildServices @("backend") }
        $previousHost, $previousPort = $env:DB_HOST, $env:DB_PORT
        $previousReplicaHost, $previousReplicaPort = $env:DB_REPLICA_HOST, $env:DB_REPLICA_PORT
        try {
            if ($DbMode -eq "local") {
                $env:DB_HOST = $env:DB_REPLICA_HOST = "host.docker.internal"
                $env:DB_PORT = $env:DB_REPLICA_PORT = "$DbPort"
            } else {
                $env:DB_HOST = "postgres"
                $env:DB_PORT = "5432"
                $env:DB_REPLICA_HOST = "postgres_replica"
                $env:DB_REPLICA_PORT = "5432"
            }
            Invoke-Compose up -d --no-build --pull never --no-deps --wait --wait-timeout 180 backend backend-2
        } finally {
            $env:DB_HOST = $previousHost
            $env:DB_PORT = $previousPort
            $env:DB_REPLICA_HOST = $previousReplicaHost
            $env:DB_REPLICA_PORT = $previousReplicaPort
        }
    } else {
        if ($DbMode -eq "docker") {
            $published = docker compose port postgres 5432
            if ($LASTEXITCODE -ne 0 -or $published -ne "127.0.0.1:$DbPort") {
                throw "El backend local requiere que habilites docker-compose.dev.yml de forma explícita."
            }
        }
        if (-not $Prepared) { Prepare-LocalBackend }
        Stop-LocalPid (Join-Path $RunDir "backend.pid") "Backend"

        $connection = [System.Data.Common.DbConnectionStringBuilder]::new()
        $connection["Host"] = "127.0.0.1"
        $connection["Port"] = $DbPort
        $connection["Database"] = $DbName
        $connection["Username"] = $DbAppUser
        $connection["Password"] = $DbAppPass
        $env:ConnectionStrings__DefaultConnection = $connection.ConnectionString
        $env:ConnectionStrings__ReadReplicaConnection = $connection.ConnectionString
        $env:Jwt__Secret = $EnvConfig["JWT_SECRET"]
        $project = Join-Path $ScriptDir "src/backend/TecNM.Residency.csproj"
        $arguments = 'run --no-restore --project "{0}" --launch-profile http' -f $project
        $p = Start-Process -FilePath "dotnet" -ArgumentList $arguments -PassThru -WindowStyle Hidden
        $p.Id | Out-File (Join-Path $RunDir "backend.pid")
    }
}

function Start-FrontendInMode {
    param([string]$FeMode, [switch]$Prepared)
    if ($FeMode -eq "docker") {
        if (-not $Prepared) { Prepare-DockerDependencies -BuildServices @("frontend") }
        Invoke-Compose up -d --no-build --pull never --no-deps --wait --wait-timeout 180 frontend
    } else {
        if (-not $Prepared) { Prepare-LocalFrontend }
        Stop-LocalPid (Join-Path $RunDir "frontend.pid") "Frontend"
        $feDir = Join-Path $ScriptDir "src/frontend"
        $p = Start-Process -FilePath "cmd.exe" -ArgumentList "/d", "/c", "npm.cmd run dev" -WorkingDirectory $feDir -PassThru -WindowStyle Hidden
        $p.Id | Out-File (Join-Path $RunDir "frontend.pid")
    }
}

function Action-Start {
    $scope = Ask-Scope "iniciar" $false
    if ($scope -eq "0") { return }
    if ($scope -notin "1", "2", "3", "4") { throw "Opción de inicio inválida." }

    $hasBackend = $scope -in "1", "3", "4"
    $hasFrontend = $scope -in "2", "3", "4"
    $dbMode = $beMode = $feMode = ""
    if ($hasBackend) {
        $dbMode = Ask-ServiceMode "Base de Datos (PostgreSQL)" "1"
        $beMode = Ask-ServiceMode "Backend (.NET 10)" "1"
    }
    if ($hasFrontend) { $feMode = Ask-ServiceMode "Frontend (Vue 3)" "1" }
    $hasProxy = $scope -eq "4" -and $beMode -eq "docker" -and $feMode -eq "docker"

    $images = @()
    $buildServices = @()
    if ($dbMode -eq "docker") { $images += "postgres", "postgres_replica" }
    if ($hasProxy) { $images += "proxy" }
    if ($beMode -eq "docker") { $buildServices += "backend" }
    if ($feMode -eq "docker") { $buildServices += "frontend" }

    if ($hasBackend) {
        if ([string]::IsNullOrWhiteSpace($DbAppPass) -or [string]::IsNullOrWhiteSpace($EnvConfig["JWT_SECRET"])) {
            throw "Configura DB_APP_PASSWORD y JWT_SECRET antes de iniciar el backend."
        }
        if ($dbMode -eq "docker" -and [string]::IsNullOrWhiteSpace($DbPass)) {
            throw "Configura DB_PASSWORD antes de iniciar PostgreSQL en Docker."
        }
        if ($dbMode -eq "local" -and -not (Test-PortListening $DbPort)) {
            throw "PostgreSQL nativo no escucha en el puerto $DbPort. Inicia una instancia preparada antes de continuar."
        }
        if ($beMode -eq "local" -and $dbMode -eq "docker") {
            $composeFile = if ($env:COMPOSE_FILE) { $env:COMPOSE_FILE } else { $EnvConfig["COMPOSE_FILE"] }
            if ($composeFile -notmatch '(^|[;:])([^;:]*[\\/])?docker-compose\.dev\.yml($|[;:])') {
                throw "El backend local requiere habilitar docker-compose.dev.yml explícitamente en COMPOSE_FILE."
            }
        }
    }
    if ($images -or $buildServices) { Prepare-DockerDependencies -Images $images -BuildServices $buildServices }
    if ($beMode -eq "local") { Prepare-LocalBackend }
    if ($feMode -eq "local") { Prepare-LocalFrontend }

    if ($hasBackend) {
        Start-DbInMode $dbMode -Prepared
        Start-BackendInMode $beMode $dbMode -Prepared
    }
    if ($hasFrontend) { Start-FrontendInMode $feMode -Prepared }
    if ($hasProxy) {
        Write-Host "[Proxy] Levantando Nginx Proxy en Docker..." -ForegroundColor Yellow
        Invoke-Compose up -d --no-deps --wait --wait-timeout 180 --pull never proxy
    }

    Write-Host "✅ Operación de inicio completada (modo mixto soportado)." -ForegroundColor Green
}

function Action-Status {
    Write-Host "`n📊 Estatus Detallado:" -ForegroundColor Cyan
    if (Get-Command "docker" -ErrorAction SilentlyContinue) {
        docker compose ps
        docker stats --no-stream --format "table {{.Name}}`t{{.CPUPerc}}`t{{.MemUsage}}" 2>$null
    }
}

function Stop-LocalPid {
    param([string]$PidFile, [string]$Name)
    if (Test-Path $PidFile) {
        $procId = Get-Content $PidFile -ErrorAction SilentlyContinue
        if ($procId) {
            Stop-Process -Id $procId -Force -ErrorAction SilentlyContinue
            Write-Host "   ✅ $Name local (PID $procId) detenido." -ForegroundColor Green
        }
        Remove-Item $PidFile -Force -ErrorAction SilentlyContinue
    }
}

function Action-Stop {
    $scope = Ask-Scope "detener" $true
    if ($scope -eq "0") { return }
    switch ($scope) {
        "1" { Stop-LocalPid (Join-Path $RunDir "backend.pid") "Backend"; if ((Test-ContainerRunning $BackendContainer) -or (Test-ContainerRunning $BackendReplicaContainer)) { Invoke-Compose stop backend backend-2 } }
        "2" { Stop-LocalPid (Join-Path $RunDir "frontend.pid") "Frontend"; if (Test-ContainerRunning $FrontendContainer) { docker compose stop frontend } }
        "3" {
            Stop-LocalPid (Join-Path $RunDir "backend.pid") "Backend"
            Stop-LocalPid (Join-Path $RunDir "frontend.pid") "Frontend"
            Invoke-Compose stop backend backend-2 frontend
        }
        "4" { if ((Test-ContainerRunning $DbContainer) -or (Test-ContainerRunning $DbReplicaContainer)) { Invoke-Compose stop postgres_replica postgres } }
        "5" {
            Stop-LocalPid (Join-Path $RunDir "backend.pid") "Backend"
            Stop-LocalPid (Join-Path $RunDir "frontend.pid") "Frontend"
            Invoke-Compose stop
        }
    }
    Write-Host "✅ Operación de detención finalizada." -ForegroundColor Green
}

function Restart-BackendAuto {
    if ((Test-ContainerRunning $BackendContainer) -or (Test-ContainerRunning $BackendReplicaContainer)) {
        Invoke-Compose restart backend backend-2
    } else {
        $activeDb = if (Test-ContainerRunning $DbContainer) { "docker" } else { "local" }
        Start-BackendInMode "local" $activeDb
    }
}

function Restart-FrontendAuto {
    if (Test-ContainerRunning $FrontendContainer) {
        Invoke-Compose restart frontend
    } else {
        Start-FrontendInMode "local"
    }
}

function Action-Restart {
    $scope = Ask-Scope "reiniciar" $false
    if ($scope -eq "0") { return }
    switch ($scope) {
        "1" { Restart-BackendAuto }
        "2" { Restart-FrontendAuto }
        "3" { Restart-BackendAuto; Restart-FrontendAuto }
        "4" {
            if (Test-ContainerRunning $DbContainer) { Invoke-Compose restart postgres }
            if (Test-ContainerRunning $DbReplicaContainer) { Invoke-Compose restart postgres_replica }
            Restart-BackendAuto
            Restart-FrontendAuto
            if (Test-ContainerRunning $ProxyContainer) { Invoke-Compose restart proxy }
        }
    }
    Write-Host "✅ Servicios reiniciados." -ForegroundColor Green
}

function Action-RecreateServices {
    $scope = Ask-Scope "recrear (rebuild sin perder datos)" $false
    if ($scope -eq "0") { return }
    switch ($scope) {
        "1" { $buildServices = @("backend"); $startServices = @("backend", "backend-2") }
        "2" { $buildServices = @("frontend"); $startServices = @("frontend") }
        { $_ -in "3", "4" } {
            $buildServices = @("backend", "frontend")
            $startServices = @("backend", "backend-2", "frontend")
        }
        default { throw "Opción de recreación inválida." }
    }
    $dbHost = if ($env:DB_HOST) { $env:DB_HOST } elseif ($EnvConfig["DB_HOST"]) { $EnvConfig["DB_HOST"] } else { "postgres" }
    $needsDockerDb = ($buildServices -contains "backend") -and ($dbHost -ne "host.docker.internal")
    $images = @()
    if ($needsDockerDb) { $images += "postgres", "postgres_replica" }
    if ($scope -eq "4") { $images += "proxy" }
    if ($buildServices -contains "backend" -and
        ([string]::IsNullOrWhiteSpace($DbAppPass) -or [string]::IsNullOrWhiteSpace($EnvConfig["JWT_SECRET"]) -or
         ($needsDockerDb -and [string]::IsNullOrWhiteSpace($DbPass)))) {
        throw "Configura DB_PASSWORD, DB_APP_PASSWORD y JWT_SECRET antes de recrear el backend."
    }
    Prepare-DockerDependencies -Images $images -BuildServices $buildServices
    if ($needsDockerDb) { Start-DbInMode "docker" -Prepared }
    Invoke-Compose up -d --no-build --pull never --force-recreate --no-deps --wait --wait-timeout 180 @startServices
    if ($scope -eq "4") {
        Invoke-Compose up -d --pull never --force-recreate --no-deps --wait --wait-timeout 180 proxy
    }
    Write-Host "✅ Servicios recreados." -ForegroundColor Green
}

function Action-RecreateDb {
    Write-Host "`n🗄️  Recrear Base de Datos PostgreSQL" -ForegroundColor Cyan
    Write-Host "   1) Base de Datos Contenerizada (Docker)"
    Write-Host "   2) Base de Datos Local (PostgreSQL Nativo)"
    Write-Host "   0) Volver"
    $dbEnv = Read-Host "👉 Elige el entorno de la BD"
    if ($dbEnv -eq "0") { return }

    Write-Host "`n📌 ¿Cómo deseas recrear la Base de Datos?" -ForegroundColor Cyan
    Write-Host "   1) Recrear MANTENIENDO la información existente (respaldo + recreación + restauración)" -ForegroundColor Green
    Write-Host "   2) BORRAR TODA la base de datos y recrearla desde 0" -ForegroundColor Red
    Write-Host "   0) Cancelar"
    $dbAction = Read-Host "👉 Elige una opción"
    if ($dbAction -eq "0") { return }

    $ts = Get-Date -Format "yyyyMMdd_HHmmss"
    $backupFile = Join-Path $BackupDir "backup_${DbName}_${ts}.sql"
    $targetDbMode = if ($dbEnv -eq "1") { "docker" } else { "local" }

    if ($dbAction -eq "1") {
        if ([string]::IsNullOrWhiteSpace($DbPass) -or
            ($dbEnv -eq "1" -and [string]::IsNullOrWhiteSpace($DbAppPass))) {
            throw "Configura DB_PASSWORD y DB_APP_PASSWORD antes de recrear la base de datos."
        }
        if ($dbEnv -eq "1") {
            Prepare-DockerDependencies -Images @("postgres", "postgres_replica")
            Write-Host "[Paso 1/4] Generando respaldo de seguridad..." -ForegroundColor Yellow
            docker exec $DbContainer pg_dump -U $DbUser -d $DbName --clean --if-exists | Out-File -Encoding utf8 $backupFile
            Stop-ConflictingDb $targetDbMode
            Write-Host "[Paso 2/4] Recreando contenedor y volumen..." -ForegroundColor Yellow
            docker compose stop postgres_replica postgres
            docker compose rm -f postgres_replica postgres
            docker volume rm residenciastecnm-v2_postgres_v2_replica_data residenciastecnm-v2_postgres_v2_data 2>$null
            docker compose up -d postgres
            for ($i = 0; $i -lt 20; $i++) {
                docker exec $DbContainer pg_isready -U $DbUser -d $DbName 2>$null | Out-Null
                if ($LASTEXITCODE -eq 0) { break }
                Start-Sleep -Seconds 1
            }
            docker exec $DbContainer psql -U $DbUser -d $DbName -c "DROP SCHEMA public CASCADE; CREATE SCHEMA public;" | Out-Null
            Write-Host "[Paso 3/4] Restaurando datos respaldados..." -ForegroundColor Yellow
            Get-Content $backupFile -Raw | docker exec -i $DbContainer psql -U $DbUser -d $DbName
            Write-Host "[Paso 4/4] Aplicando migraciones..." -ForegroundColor Yellow
            Apply-MigrationsDocker
        } else {
            Ensure-Dependency "psql" "PostgreSQL" "PostgreSQL.PostgreSQL" -InstallMissing | Out-Null
            Ensure-Dependency "pg_dump" "PostgreSQL (pg_dump)" "PostgreSQL.PostgreSQL" -InstallMissing | Out-Null
            Write-Host "[Paso 1/4] Generando respaldo de seguridad..." -ForegroundColor Yellow
            $env:PGPASSWORD = $DbPass
            pg_dump -h 127.0.0.1 -p $DbPort -U $DbUser -d $DbName --clean --if-exists | Out-File -Encoding utf8 $backupFile
            Stop-ConflictingDb $targetDbMode
            psql -h 127.0.0.1 -p $DbPort -U $DbUser -d $DbName -c "DROP SCHEMA public CASCADE; CREATE SCHEMA public;"
            Get-Content $backupFile -Raw | psql -h 127.0.0.1 -p $DbPort -U $DbUser -d $DbName
            $env:PGPASSWORD = ""
        }
        Write-Host "✅ Base de datos recreada manteniendo la información (respaldo: $backupFile)." -ForegroundColor Green
    } elseif ($dbAction -eq "2") {
        $confirm = Read-Host "⚠️  PELIGRO: Esto borrará TODOS los datos. Escribe 'CONFIRMAR' para continuar"
        if ($confirm -ne "CONFIRMAR") {
            Write-Host "🛑 Operación cancelada." -ForegroundColor Yellow
            return
        }
        if ([string]::IsNullOrWhiteSpace($DbPass) -or
            ($dbEnv -eq "1" -and [string]::IsNullOrWhiteSpace($DbAppPass))) {
            throw "Configura DB_PASSWORD y DB_APP_PASSWORD antes de recrear la base de datos."
        }
        if ($dbEnv -eq "1") {
            Prepare-DockerDependencies -Images @("postgres", "postgres_replica")
            Stop-ConflictingDb $targetDbMode
            docker compose stop postgres_replica postgres
            docker compose rm -f postgres_replica postgres
            docker volume rm residenciastecnm-v2_postgres_v2_replica_data residenciastecnm-v2_postgres_v2_data 2>$null
            docker compose up -d postgres
            Apply-MigrationsDocker
        } else {
            Ensure-Dependency "psql" "PostgreSQL" "PostgreSQL.PostgreSQL" -InstallMissing | Out-Null
            Stop-ConflictingDb $targetDbMode
            $env:PGPASSWORD = $DbPass
            psql -h 127.0.0.1 -p $DbPort -U $DbUser -d $DbName -c "DROP SCHEMA public CASCADE; CREATE SCHEMA public;"
            Get-Content (Join-Path $ScriptDir "docs\database\01_schema_and_essential_seeds.sql") -Raw | psql -h 127.0.0.1 -p $DbPort -U $DbUser -d $DbName
            $migDir = Join-Path $ScriptDir "docs\database\migrations"
            psql -h 127.0.0.1 -p $DbPort -U $DbUser -d $DbName -v ON_ERROR_STOP=1 -f (Join-Path $ScriptDir "docs\database\02_views_and_triggers.sql")
            if ($LASTEXITCODE -ne 0) { throw "No se pudieron inicializar las vistas y triggers." }
            foreach ($migration in Get-Content -LiteralPath (Join-Path $migDir "current.txt")) {
                psql -h 127.0.0.1 -p $DbPort -U $DbUser -d $DbName -v ON_ERROR_STOP=1 -f (Join-Path $migDir $migration)
                if ($LASTEXITCODE -ne 0) { throw "Falló la migración $migration." }
            }
            $env:PGPASSWORD = ""
        }
        Write-Host "✅ Base de datos borrada y recreada desde 0." -ForegroundColor Green
    }
}

function Action-SwitchDb {
    $currentMode = if (Test-ContainerRunning $DbContainer) { "docker" } else { "local" }
    Write-Host "`n🔀 Cambiar de Base de Datos (Docker <-> Local)" -ForegroundColor Cyan
    Write-Host "   Estado actual detectado: $currentMode" -ForegroundColor White
    Write-Host "   1) Usar PostgreSQL Contenerizado (Docker)"
    Write-Host "   2) Usar PostgreSQL Local / Nativo (SO)"
    Write-Host "   0) Volver"
    $sw = Read-Host "👉 ¿A qué base de datos deseas moverte?"
    if ($sw -eq "0") { return }

    $targetMode = if ($sw -eq "1") { "docker" } else { "local" }
    Start-DbInMode $targetMode

    if ((Test-ContainerRunning $BackendContainer) -or (Test-ContainerRunning $BackendReplicaContainer)) {
        Start-BackendInMode "docker" $targetMode
    } elseif (Test-Path (Join-Path $RunDir "backend.pid")) {
        Start-BackendInMode "local" $targetMode
    }
    Write-Host "✅ Cambio de base de datos completado (activo: $targetMode)." -ForegroundColor Green
}

while ($true) {
    Print-Header
    Write-Host "Selecciona una acción:" -ForegroundColor White
    Write-Host "  1) 🚀 Iniciar / Levantar servicios (Backend / Frontend / Ambos / Todo)" -ForegroundColor Green
    Write-Host "  2) 📊 Ver estatus detallado y recursos" -ForegroundColor Cyan
    Write-Host "  3) 🛑 Detener servicios" -ForegroundColor Yellow
    Write-Host "  4) 🔄 Reiniciar servicios" -ForegroundColor Blue
    Write-Host "  5) 🔨 Recrear servicios (Rebuild sin perder datos)" -ForegroundColor Magenta
    Write-Host "  6) 🗄️  Recrear Base de Datos (Contenerizada o Local | Con o sin datos)" -ForegroundColor Red
    Write-Host "  7) 🔀 Cambiar de Base de Datos (Docker <-> Local)" -ForegroundColor Cyan
    Write-Host "  0) 👋 Salir" -ForegroundColor DarkGray
    Write-Host ""
    $opt = Read-Host "👉 Opción"

    try {
        switch ($opt) {
            "1" { Action-Start }
            "2" { Action-Status }
            "3" { Action-Stop }
            "4" { Action-Restart }
            "5" { Action-RecreateServices }
            "6" { Action-RecreateDb }
            "7" { Action-SwitchDb }
            "0" { exit 0 }
            default { Write-Host "❌ Opción no válida." -ForegroundColor Red }
        }
    } catch {
        Write-Host $_.Exception.Message -ForegroundColor Red
    }

    Write-Host ""
    Read-Host "Presiona [Enter] para continuar..."
}
