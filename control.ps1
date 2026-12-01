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
    JWT_SECRET        = ""
    DB_EXTERNAL_PORT  = "5439"
    BACKEND_PORT      = "5185"
    FRONTEND_PORT     = "5085"
    PROXY_PORT        = "8080"
}

$EnvFile = Join-Path $ScriptDir ".env"
if (Test-Path $EnvFile) {
    Get-Content $EnvFile | ForEach-Object {
        if ($_ -match "^\s*([^#][^=]+)=(.*)$") {
            $k = $matches[1].Trim()
            $v = $matches[2].Trim()
            $EnvConfig[$k] = $v
        }
    }
}

$DbName       = $EnvConfig["DB_NAME"]
$DbUser       = $EnvConfig["DB_USER"]
$DbPass       = $EnvConfig["DB_PASSWORD"]
$DbPort       = [int]$EnvConfig["DB_EXTERNAL_PORT"]
$BackendPort  = [int]$EnvConfig["BACKEND_PORT"]
$FrontendPort = [int]$EnvConfig["FRONTEND_PORT"]
$ProxyPort    = [int]$EnvConfig["PROXY_PORT"]

$DbContainer       = "residencia-v2-db"
$BackendContainer  = "residencia-v2-backend"
$FrontendContainer = "residencia-v2-frontend"
$ProxyContainer    = "residencia-v2-proxy"

function Ensure-Dependency {
    param(
        [string]$CommandName,
        [string]$FriendlyName,
        [string]$WingetId
    )
    if (Get-Command $CommandName -ErrorAction SilentlyContinue) {
        return $true
    }
    Write-Host "`n⚠️  Falta una dependencia requerida: $FriendlyName ('$CommandName')." -ForegroundColor Yellow
    $ans = Read-Host "👉 ¿Deseas que intente instalarla con winget ($WingetId)? [S/n]"
    if ($ans -match "^[nN]") {
        Write-Host "🛑 Instalación rechazada por el usuario. Saliendo del script." -ForegroundColor Red
        exit 1
    }
    if (-not (Get-Command "winget" -ErrorAction SilentlyContinue)) {
        Write-Host "❌ 'winget' no está disponible. Instala '$FriendlyName' manualmente y vuelve a intentar." -ForegroundColor Red
        exit 1
    }
    winget install --id $WingetId -e --accept-source-agreements --accept-package-agreements
    if (-not (Get-Command $CommandName -ErrorAction SilentlyContinue)) {
        Write-Host "❌ '$CommandName' sigue sin estar disponible en el PATH (puede requerir reiniciar la terminal)." -ForegroundColor Red
        exit 1
    }
    Write-Host "   ✅ $FriendlyName instalado correctamente." -ForegroundColor Green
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
    Write-Host "   🔄 Verificando migraciones SQL en contenedor PostgreSQL..." -ForegroundColor Cyan
    for ($i = 0; $i -lt 15; $i++) {
        docker exec $DbContainer pg_isready -U $DbUser -d $DbName 2>$null | Out-Null
        if ($LASTEXITCODE -eq 0) { break }
        Start-Sleep -Seconds 1
    }
    if ($LASTEXITCODE -ne 0) { throw "PostgreSQL no está disponible para aplicar migraciones." }
    $migDir = Join-Path $ScriptDir "docs\database\migrations"
    if (Test-Path $migDir) {
        Get-ChildItem -Path $migDir -Filter "*.sql" | Sort-Object Name | ForEach-Object {
            Get-Content $_.FullName -Raw | docker exec -i $DbContainer psql -v ON_ERROR_STOP=1 -U $DbUser -d $DbName
            if ($LASTEXITCODE -ne 0) { throw "Falló la migración $($_.Name); no se aplicarán las siguientes." }
        }
    }
    Write-Host "   ✅ Migraciones verificadas." -ForegroundColor Green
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
    if ($TargetMode -eq "docker") {
        Get-Service -Name "postgresql*" -ErrorAction SilentlyContinue | Where-Object { $_.Status -eq "Running" } | ForEach-Object {
            Write-Host "   🔄 Deteniendo servicio local '$($_.Name)' para liberar el puerto $DbPort para Docker..." -ForegroundColor Yellow
            Stop-Service -Name $_.Name -Force -ErrorAction SilentlyContinue
        }
    } else {
        if (Test-ContainerRunning $DbContainer) {
            Write-Host "   🔄 Deteniendo contenedor '$DbContainer' para usar PostgreSQL local en puerto $DbPort..." -ForegroundColor Yellow
            docker compose stop postgres
        }
    }
}

function Start-DbInMode {
    param([string]$DbMode)
    if ([string]::IsNullOrWhiteSpace($DbPass)) { throw "Configura DB_PASSWORD en .env antes de iniciar la base." }
    Stop-ConflictingDb $DbMode
    if ($DbMode -eq "docker") {
        Ensure-Dependency "docker" "Docker Desktop" "Docker.DockerDesktop"
        Write-Host "[BD] Levantando PostgreSQL en contenedor Docker..." -ForegroundColor Yellow
        docker compose up -d postgres
        Apply-MigrationsDocker
    } else {
        Write-Host "[BD] Usando PostgreSQL nativo en 127.0.0.1:$DbPort." -ForegroundColor Yellow
    }
}

function Start-BackendInMode {
    param([string]$BeMode, [string]$DbMode)
    if ([string]::IsNullOrWhiteSpace($DbPass) -or [string]::IsNullOrWhiteSpace($EnvConfig["JWT_SECRET"])) {
        throw "Configura DB_PASSWORD y JWT_SECRET en .env antes de iniciar el backend."
    }
    if ($BeMode -eq "docker") {
        Ensure-Dependency "docker" "Docker Desktop" "Docker.DockerDesktop"
        if ($DbMode -eq "local") {
            Write-Host "[Backend] Levantando Backend Docker -> BD Nativa (host.docker.internal:$DbPort)..." -ForegroundColor Yellow
            $env:DB_HOST = "host.docker.internal"
            $env:DB_PORT = "$DbPort"
        } else {
            Write-Host "[Backend] Levantando Backend Docker -> BD Docker (postgres:5432)..." -ForegroundColor Yellow
            $env:DB_HOST = "postgres"
            $env:DB_PORT = "5432"
        }
        docker compose up -d --no-deps --force-recreate backend
    } else {
        Ensure-Dependency "dotnet" ".NET 10 SDK" "Microsoft.DotNet.SDK.10"
        Stop-LocalPid (Join-Path $RunDir "backend.pid") "Backend"
        Write-Host "[Backend] Iniciando Backend .NET local -> 127.0.0.1:$DbPort ($DbMode)..." -ForegroundColor Yellow
        $env:ConnectionStrings__DefaultConnection = "Host=127.0.0.1;Port=$DbPort;Database=$DbName;Username=$DbUser;Password=$DbPass"
        $env:Jwt__Secret = $EnvConfig["JWT_SECRET"]
        $p = Start-Process -FilePath "dotnet" -ArgumentList "run --project `"$ScriptDir\RTecNM_V2_Backend\TecNM.Residency.csproj`" --launch-profile http" -PassThru
        $p.Id | Out-File (Join-Path $RunDir "backend.pid")
    }
}

function Start-FrontendInMode {
    param([string]$FeMode)
    if ($FeMode -eq "docker") {
        Ensure-Dependency "docker" "Docker Desktop" "Docker.DockerDesktop"
        Write-Host "[Frontend] Levantando Frontend en Docker..." -ForegroundColor Yellow
        docker compose up -d --no-deps frontend
    } else {
        Ensure-Dependency "node" "Node.js" "OpenJS.NodeJS.LTS"
        Stop-LocalPid (Join-Path $RunDir "frontend.pid") "Frontend"
        $pkg = if (Get-Command "pnpm" -ErrorAction SilentlyContinue) { "pnpm" } else { "npm" }
        $feDir = Join-Path $ScriptDir "RTecNM_V2_Frontend"
        Write-Host "[Frontend] Iniciando Frontend local en nueva ventana..." -ForegroundColor Yellow
        $cmd = if ($pkg -eq "pnpm") { "pnpm dev" } else { "npm run dev" }
        $p = Start-Process -FilePath "cmd.exe" -ArgumentList "/c cd /d `"$feDir`" && $cmd" -PassThru
        $p.Id | Out-File (Join-Path $RunDir "frontend.pid")
    }
}

function Action-Start {
    $scope = Ask-Scope "iniciar" $false
    if ($scope -eq "0") { return }

    $dbMode = "local"
    $beMode = "docker"
    $feMode = "docker"

    if ($scope -in @("1", "3", "4")) {
        $dbMode = Ask-ServiceMode "Base de Datos (PostgreSQL)" "2"
        Start-DbInMode $dbMode
        $beMode = Ask-ServiceMode "Backend (.NET 10)" "1"
        Start-BackendInMode $beMode $dbMode
    }

    if ($scope -in @("2", "3", "4")) {
        $feMode = Ask-ServiceMode "Frontend (Vue 3)" "1"
        Start-FrontendInMode $feMode
    }

    if ($scope -eq "4" -and $beMode -eq "docker" -and $feMode -eq "docker") {
        Write-Host "[Proxy] Levantando Nginx Proxy en Docker..." -ForegroundColor Yellow
        docker compose up -d --no-deps proxy
    }

    Write-Host "`n✅ Operación de inicio completada (modo mixto soportado)." -ForegroundColor Green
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
        "1" { Stop-LocalPid (Join-Path $RunDir "backend.pid") "Backend"; if (Test-ContainerRunning $BackendContainer) { docker compose stop backend } }
        "2" { Stop-LocalPid (Join-Path $RunDir "frontend.pid") "Frontend"; if (Test-ContainerRunning $FrontendContainer) { docker compose stop frontend } }
        "3" {
            Stop-LocalPid (Join-Path $RunDir "backend.pid") "Backend"
            Stop-LocalPid (Join-Path $RunDir "frontend.pid") "Frontend"
            docker compose stop backend frontend 2>$null
        }
        "4" { if (Test-ContainerRunning $DbContainer) { docker compose stop postgres } }
        "5" {
            Stop-LocalPid (Join-Path $RunDir "backend.pid") "Backend"
            Stop-LocalPid (Join-Path $RunDir "frontend.pid") "Frontend"
            docker compose down 2>$null
        }
    }
    Write-Host "✅ Operación de detención finalizada." -ForegroundColor Green
}

function Restart-BackendAuto {
    if (Test-ContainerRunning $BackendContainer) {
        docker compose restart backend
    } else {
        $activeDb = if (Test-ContainerRunning $DbContainer) { "docker" } else { "local" }
        Start-BackendInMode "local" $activeDb
    }
}

function Restart-FrontendAuto {
    if (Test-ContainerRunning $FrontendContainer) {
        docker compose restart frontend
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
            if (Test-ContainerRunning $DbContainer) { docker compose restart postgres }
            Restart-BackendAuto
            Restart-FrontendAuto
            if (Test-ContainerRunning $ProxyContainer) { docker compose restart proxy }
        }
    }
    Write-Host "✅ Servicios reiniciados." -ForegroundColor Green
}

function Action-RecreateServices {
    $scope = Ask-Scope "recrear (rebuild sin perder datos)" $false
    if ($scope -eq "0") { return }
    Ensure-Dependency "docker" "Docker Desktop" "Docker.DockerDesktop"
    switch ($scope) {
        "1" { docker compose up -d --build --force-recreate --no-deps backend }
        "2" { docker compose up -d --build --force-recreate --no-deps frontend }
        "3" { docker compose up -d --build --force-recreate --no-deps backend frontend }
        "4" { docker compose up -d --build --force-recreate --no-deps backend frontend proxy }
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
        Write-Host "[Paso 1/4] Generando respaldo de seguridad..." -ForegroundColor Yellow
        if ($dbEnv -eq "1") {
            Ensure-Dependency "docker" "Docker Desktop" "Docker.DockerDesktop"
            docker exec $DbContainer pg_dump -U $DbUser -d $DbName --clean --if-exists | Out-File -Encoding utf8 $backupFile
            Stop-ConflictingDb $targetDbMode
            Write-Host "[Paso 2/4] Recreando contenedor y volumen..." -ForegroundColor Yellow
            docker compose stop postgres
            docker compose rm -f postgres
            docker volume rm residenciastecnm-v2_postgres_v2_data 2>$null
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
            Ensure-Dependency "psql" "PostgreSQL" "PostgreSQL.PostgreSQL"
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
        Stop-ConflictingDb $targetDbMode
        if ($dbEnv -eq "1") {
            Ensure-Dependency "docker" "Docker Desktop" "Docker.DockerDesktop"
            docker compose stop postgres
            docker compose rm -f postgres
            docker volume rm residenciastecnm-v2_postgres_v2_data 2>$null
            docker compose up -d postgres
            Apply-MigrationsDocker
        } else {
            Ensure-Dependency "psql" "PostgreSQL" "PostgreSQL.PostgreSQL"
            $env:PGPASSWORD = $DbPass
            psql -h 127.0.0.1 -p $DbPort -U $DbUser -d $DbName -c "DROP SCHEMA public CASCADE; CREATE SCHEMA public;"
            Get-Content (Join-Path $ScriptDir "docs\database\01_schema_and_essential_seeds.sql") -Raw | psql -h 127.0.0.1 -p $DbPort -U $DbUser -d $DbName
            Get-ChildItem -Path (Join-Path $ScriptDir "docs\database\migrations") -Filter "*.sql" | Sort-Object Name | ForEach-Object {
                Get-Content $_.FullName -Raw | psql -h 127.0.0.1 -p $DbPort -U $DbUser -d $DbName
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

    if (Test-ContainerRunning $BackendContainer) {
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
    Write-Host ""
    Read-Host "Presiona [Enter] para continuar..."
}
