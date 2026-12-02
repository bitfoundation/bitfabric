#!/usr/bin/env pwsh
# The package caps of a bit Boilerplate version: the highest version of each NuGet package its projects restore, direct and
# transitive, per .NET version, which bit outdated moves the packages a project got from bit Boilerplate no higher than.
# package-caps.yml runs it: -Make on each runner, for one .NET version, makes projects with the bit on the PATH and restores
# them; -Merge puts the runners' results together and checks that every package the template's Directory.Packages.props names
# for a project is in them, so an option no project turned on can't leave its packages out.
[CmdletBinding()]
param(
    [Parameter(Mandatory, ParameterSetName = 'Make')][switch]$Make,
    [Parameter(Mandatory, ParameterSetName = 'Make')][string]$Framework,
    [Parameter(Mandatory, ParameterSetName = 'Make')][string]$Platforms,
    [Parameter(Mandatory, ParameterSetName = 'Make')][string]$Folder,
    [Parameter(Mandatory, ParameterSetName = 'Merge')][switch]$Merge,
    [Parameter(Mandatory, ParameterSetName = 'Merge')][string]$Partials,
    [Parameter(Mandatory, ParameterSetName = 'Merge')][string]$Version,
    [Parameter(Mandatory, ParameterSetName = 'Merge')][string]$Template,
    [Parameter(Mandatory)][string]$Output
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

# Versions as NuGet orders them: numbers as numbers, a release after its prereleases, and in a prerelease, numeric parts as numbers.
function Compare-PackageVersion([string]$Left, [string]$Right) {
    $l = $Left.Split('+')[0].Split('-', 2)
    $r = $Right.Split('+')[0].Split('-', 2)
    $lc = $l[0].Split('.') | ForEach-Object { [long]$_ }
    $rc = $r[0].Split('.') | ForEach-Object { [long]$_ }

    for ($i = 0; $i -lt [Math]::Max($lc.Count, $rc.Count); $i++) {
        $a = if ($i -lt $lc.Count) { $lc[$i] } else { 0 }
        $b = if ($i -lt $rc.Count) { $rc[$i] } else { 0 }
        if ($a -ne $b) { return [Math]::Sign($a - $b) }
    }

    if ($l.Count -eq 1 -or $r.Count -eq 1) { return ($r.Count - $l.Count) }

    $lp = $l[1] -split '[.\-]'
    $rp = $r[1] -split '[.\-]'

    for ($i = 0; $i -lt [Math]::Min($lp.Count, $rp.Count); $i++) {
        $x = $lp[$i]; $y = $rp[$i]
        $xn = 0L; $yn = 0L
        $xIsNumber = [long]::TryParse($x, [ref]$xn)
        $yIsNumber = [long]::TryParse($y, [ref]$yn)
        $compared = if ($xIsNumber -and $yIsNumber) { [Math]::Sign($xn - $yn) } elseif ($xIsNumber) { -1 } elseif ($yIsNumber) { 1 } else { [Math]::Sign([string]::CompareOrdinal($x, $y)) }
        if ($compared -ne 0) { return $compared }
    }

    return [Math]::Sign($lp.Count - $rp.Count)
}

function Write-Json($Value, [string]$Path) {
    New-Item -ItemType Directory -Force (Split-Path -Parent $Path) | Out-Null
    ($Value | ConvertTo-Json -Depth 6) + "`n" | Set-Content -LiteralPath $Path -Encoding utf8NoBOM -NoNewline
}

if ($Make) {
    # Together they bring every package bit Boilerplate can: each database, both cloud file storages, both modules, both
    # api hostings, Redis and the file system's locks that take its place, and every other on/off option on.
    $sets = @(
        @('--database', 'SqlServer', '--filesStorage', 'AzureBlobStorage', '--api', 'Standalone', '--module', 'Admin', '--redis'),
        @('--database', 'PostgreSQL', '--filesStorage', 'S3', '--api', 'Integrated', '--module', 'Sales', '--redis'),
        @('--database', 'Sqlite', '--filesStorage', 'S3', '--api', 'Standalone', '--module', 'Admin', '--redis', 'false'),
        @('--database', 'MySql', '--filesStorage', 'AzureBlobStorage', '--api', 'Integrated', '--module', 'Sales', '--redis')
    )
    $on = @('--captcha', 'reCaptcha', '--multitenant', '--aspire', '--notification', '--sample', '--sentry', '--appInsights', '--signalR', '--offlineDb', '--cloudflare', '--ads', '--brouter', '--advancedTests')

    New-Item -ItemType Directory -Force $Folder | Out-Null

    for ($i = 0; $i -lt $sets.Count; $i++) {
        $name = "Caps$i"
        Write-Host "::group::bit new $name --framework $Framework $($sets[$i] -join ' ')"
        # No git: a project without a first commit asks bit Fabric for no trial.
        bit new $name --output (Join-Path $Folder $name) --framework $Framework @($sets[$i]) @on --platforms $Platforms --tools none --no-git --no-build --no-format --no-migration --no-trust --no-open --no-run --no-browsers --no-certificate --yes
        Write-Host '::endgroup::'
    }

    $packages = @{}
    $files = @(Get-ChildItem -LiteralPath $Folder -Recurse -Filter project.assets.json)

    if ($files.Count -eq 0) { throw "No project under $Folder was restored." }

    foreach ($file in $files) {
        $assets = Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json -AsHashtable

        # Every package of every target, MAUI's per-platform ones included, as the libraries section names them.
        foreach ($key in $assets['libraries'].Keys) {
            if ($assets['libraries'][$key]['type'] -ne 'package') { continue }

            $id, $packageVersion = $key.Split('/', 2)

            if (-not $packages.ContainsKey($id) -or (Compare-PackageVersion $packageVersion $packages[$id]) -gt 0) {
                $packages[$id] = $packageVersion
            }
        }
    }

    Write-Host "$($packages.Count) packages in $($files.Count) restored projects for $Framework"
    Write-Json ([ordered]@{ framework = $Framework; packages = $packages }) $Output
    return
}

$frameworks = @{}

foreach ($file in Get-ChildItem -LiteralPath $Partials -Recurse -Filter *.json) {
    $partial = Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json -AsHashtable
    $framework = $partial['framework']

    if (-not $frameworks.ContainsKey($framework)) { $frameworks[$framework] = @{} }

    foreach ($id in $partial['packages'].Keys) {
        $packageVersion = $partial['packages'][$id]

        if (-not $frameworks[$framework].ContainsKey($id) -or (Compare-PackageVersion $packageVersion $frameworks[$framework][$id]) -gt 0) {
            $frameworks[$framework][$id] = $packageVersion
        }
    }
}

foreach ($expected in 'net10.0', 'net11.0') {
    if (-not $frameworks.ContainsKey($expected)) { throw "No restored project for $expected." }
}

# Every package the template pins for a project must be in what its projects restored: one missing comes with an option none of
# them turned on, which -Make's sets have to take in. A pin only src/Internal references, the template's own end-to-end
# tests, which no project gets, doesn't count.
$referenced = @{}

foreach ($file in Get-ChildItem -LiteralPath $Template -Recurse -Include *.csproj, *.props, *.targets | Where-Object { $_.Name -ne 'Directory.Packages.props' -and $_.FullName.Replace('\', '/') -notmatch '/src/Internal/' }) {
    foreach ($match in [regex]::Matches((Get-Content -LiteralPath $file.FullName -Raw), '<(?:PackageReference|GlobalPackageReference)\b[^>]*\bInclude="([^"]+)"')) {
        $referenced[$match.Groups[1].Value] = $true
    }
}

$props = Get-ChildItem -LiteralPath $Template -Recurse -Filter Directory.Packages.props | Where-Object { $_.FullName.Replace('\', '/') -match '/src/Directory\.Packages\.props$' } | Select-Object -First 1

if (-not $props) { throw "No src/Directory.Packages.props under $Template." }

$named = [regex]::Matches((Get-Content -LiteralPath $props.FullName -Raw), '<PackageVersion\s+(?:Condition="[^"]*"\s+)?Include="([^"]+)"') | ForEach-Object { $_.Groups[1].Value } | Where-Object { $referenced.ContainsKey($_) } | Sort-Object -Unique
$missing = @($named | Where-Object { $id = $_; -not ($frameworks.Values | Where-Object { $_.ContainsKey($id) }) })

if ($missing.Count -gt 0) {
    throw "No restored project brings these packages of the template's Directory.Packages.props, so the option that does is missing from package-caps.ps1's sets: $($missing -join ', ')"
}

$sorted = [ordered]@{}

foreach ($framework in $frameworks.Keys | Sort-Object) {
    $packages = [ordered]@{}

    foreach ($id in $frameworks[$framework].Keys | Sort-Object { $_.ToLowerInvariant() }) {
        $packages[$id] = $frameworks[$framework][$id]
    }

    $sorted[$framework] = $packages
}

Write-Json ([ordered]@{ version = $Version; frameworks = $sorted }) $Output
Write-Host "$Version`: $(($sorted.Keys | ForEach-Object { "$_ $($sorted[$_].Count) packages" }) -join ', '); all $($named.Count) packages of the template's Directory.Packages.props are in them."
