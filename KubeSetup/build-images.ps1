#Requires -Version 7
<#
.SYNOPSIS
    Збирає й публікує образи бота та сайту-дашборда (Podman), оновлює теги в .csproj і маніфестах k8s.

.DESCRIPTION
    1. Перевірки: тести бота, svelte-check і збірка сайту (пропуск: -SkipChecks).
    2. Бот: dotnet publish /t:PublishContainer у локальний Podman -> evgenles/ave-svitlo-test-app:<BotTag>.
    3. Сайт: podman build dashboard -> evgenles/ave-svitlo-dashboard:<DashboardTag>.
    4. Оновлює ContainerImageTag у AVE.ElectricityBot.csproj та image у KubeSetup/app/deployment.yaml
       і KubeSetup/dashboard/deployment.yaml.
    5. podman push обох образів (пропуск: -NoPush). Потрібен `podman login docker.io`.

    Скрипт нічого не застосовує в кластер: kubectl apply і міграцію БД робите окремо (docs/LIGHT_MONITOR.md).

.EXAMPLE
    ./KubeSetup/build-images.ps1 -BotTag 2.7 -DashboardTag 0.1
.EXAMPLE
    ./KubeSetup/build-images.ps1 -BotTag 2.7 -DashboardTag 0.1 -NoPush   # лише зібрати й перевірити
#>
param(
    [Parameter(Mandatory)] [string] $BotTag,
    [Parameter(Mandatory)] [string] $DashboardTag,
    [string] $Registry = 'docker.io',
    [string] $BotRepository = 'evgenles/ave-svitlo-test-app',
    [string] $DashboardRepository = 'evgenles/ave-svitlo-dashboard',
    [switch] $NoPush,
    [switch] $SkipChecks,
    [switch] $SkipBot,
    [switch] $SkipDashboard
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$root = Split-Path -Parent $PSScriptRoot
$botProject = Join-Path $root 'AVE.ElectricityBot/AVE.ElectricityBot.csproj'
$testProject = Join-Path $root 'AVE.ElectricityBot.Tests/AVE.ElectricityBot.Tests.csproj'
$dashboardDir = Join-Path $root 'dashboard'
$botManifest = Join-Path $PSScriptRoot 'app/deployment.yaml'
$dashboardManifest = Join-Path $PSScriptRoot 'dashboard/deployment.yaml'

$botImage = "$Registry/${BotRepository}:$BotTag"
$dashboardImage = "$Registry/${DashboardRepository}:$DashboardTag"

function Step([string] $text) { Write-Host "`n==> $text" -ForegroundColor Cyan }

function Assert-Tag([string] $tag, [string] $name) {
    if ($tag -notmatch '^[A-Za-z0-9_][A-Za-z0-9_.-]{0,127}$') { throw "Некоректний тег $name`: '$tag'" }
}

# Замінити рядок за регулярним виразом рівно один раз, зберігши кодування й закінчення рядків файлу
function Set-InFile([string] $path, [string] $pattern, [string] $replacement) {
    $text = [IO.File]::ReadAllText($path)
    $found = [regex]::Matches($text, $pattern)
    if ($found.Count -ne 1) { throw "У $path очікувався рівно один збіг '$pattern', знайдено $($found.Count)" }
    $updated = [regex]::Replace($text, $pattern, $replacement)
    if ($updated -ne $text) {
        [IO.File]::WriteAllText($path, $updated, [Text.UTF8Encoding]::new($text.StartsWith([char]0xFEFF)))
        Write-Host "   оновлено: $([IO.Path]::GetRelativePath($root, $path))"
    }
}

Assert-Tag $BotTag 'бота'
Assert-Tag $DashboardTag 'сайту'
if (-not (Get-Command podman -ErrorAction SilentlyContinue)) { throw 'Не знайдено podman' }

if (-not $NoPush) {
    $login = & podman login --get-login $Registry 2>$null
    if ($LASTEXITCODE -ne 0 -or -not $login) { throw "Podman не залогінений у $Registry. Виконайте: podman login $Registry" }
    Write-Host "Podman: $Registry як $login"
}

if (-not $SkipChecks) {
    if (-not $SkipBot) {
        Step 'Тести бота'
        dotnet test --project $testProject
    }
    if (-not $SkipDashboard) {
        Step 'Перевірка сайту (svelte-check: TypeScript 7 і 6) та збірка'
        Push-Location $dashboardDir
        try {
            npm ci --no-audit --no-fund
            npm run check
            npm run check:tsc
            npm run build
        }
        finally { Pop-Location }
    }
}

if (-not $SkipBot) {
    Step "Образ бота $botImage"
    # .NET SDK збирає образ у локальний рушій контейнерів (Podman, якщо немає Docker)
    dotnet publish $botProject -c Release /t:PublishContainer `
        "/p:ContainerRepository=$BotRepository" "/p:ContainerImageTag=$BotTag" '/p:LocalRegistry=Podman'
    # SDK кладе образ як <repository>:<tag>; додаємо повне ім'я з реєстром для push
    podman tag "${BotRepository}:$BotTag" $botImage

    Set-InFile $botProject '<ContainerImageTag>[^<]*</ContainerImageTag>' "<ContainerImageTag>$BotTag</ContainerImageTag>"
    Set-InFile $botManifest "image:\s*$([regex]::Escape($BotRepository)):\S+" "image: ${BotRepository}:$BotTag"
}

if (-not $SkipDashboard) {
    Step "Образ сайту $dashboardImage"
    podman build -t $dashboardImage $dashboardDir
    Set-InFile $dashboardManifest "image:\s*$([regex]::Escape($DashboardRepository)):\S+" "image: ${DashboardRepository}:$DashboardTag"
}

if ($NoPush) {
    Step 'Готово без push (-NoPush)'
}
else {
    if (-not $SkipBot) { Step "Push $botImage"; podman push $botImage }
    if (-not $SkipDashboard) { Step "Push $dashboardImage"; podman push $dashboardImage }
    Step 'Образи опубліковано'
}

Write-Host @"

Далі (вручну, див. docs/LIGHT_MONITOR.md):
  1. Міграція БД AddOutageEvents (до нового образу бота)
  2. kubectl apply -f KubeSetup/app/deployment.yaml
  3. kubectl apply -f KubeSetup/dashboard/deployment.yaml -f KubeSetup/dashboard/ingress.yaml
"@
