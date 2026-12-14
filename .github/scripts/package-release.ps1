#Requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^v[0-9]+\.[0-9]+\.[0-9]+(-ci\.[0-9]+)?$')]
    [string]$Tag,

    [string]$OutputDirectory = 'artifacts/release',
    [string]$Dotnet = 'dotnet'
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$output = [IO.Path]::GetFullPath($OutputDirectory, $repo)
if (Test-Path -LiteralPath $output) {
    throw "Choose a new release output directory. Already exists: $output"
}

$dotnetExe = (Get-Command -Name $Dotnet -CommandType Application -TotalCount 1).Path
$dotnetRoot = Split-Path -Parent $dotnetExe
$project = Join-Path $repo 'src/SudokuPilot/SudokuPilot.csproj'
$assets = Join-Path $output 'assets'
$null = New-Item -ItemType Directory -Path $assets
$archives = foreach ($edition in @('aot', 'framework-dependent')) {
    $publish = Join-Path $output "publish-$edition"
    $build = Join-Path $output "build-$edition"
    $publishArgs = @(
        'publish', $project, '-c', 'Release', '-r', 'win-x64', '--nologo',
        '--artifacts-path', $build, '-o', $publish, "-p:Version=$($Tag.Substring(1))",
        '-p:ContinuousIntegrationBuild=true', '-p:TreatWarningsAsErrors=true'
    )
    if ($edition -eq 'aot') {
        $publishArgs += @('-p:PublishAot=true', '-p:ILLinkTreatWarningsAsErrors=true')
    } else {
        $publishArgs += @('--self-contained', 'false')
    }
    & $dotnetExe @publishArgs | Out-Host

    Copy-Item -LiteralPath (Join-Path $repo 'LICENSE') -Destination (Join-Path $publish 'LICENSE.txt')
    Copy-Item -LiteralPath (Join-Path $dotnetRoot 'LICENSE.txt') -Destination (Join-Path $publish 'DOTNET-LICENSE.txt')
    Copy-Item -LiteralPath (Join-Path $dotnetRoot 'ThirdPartyNotices.txt') -Destination (Join-Path $publish 'THIRD-PARTY-NOTICES.txt')
    $archive = Join-Path $assets "SudokuPilot-$Tag-win-x64-$edition.zip"
    $files = Get-ChildItem -LiteralPath $publish | Where-Object Extension -ne '.pdb'
    Compress-Archive -LiteralPath $files.FullName -DestinationPath $archive

    $verify = Join-Path $output "verify-$edition"
    Expand-Archive -LiteralPath $archive -DestinationPath $verify
    $exe = Join-Path $verify 'SudokuPilot.exe'
    & $exe --help | Out-Host
    $solve = & $exe solve --input (Join-Path $repo 'samples/classic/board.json') | ConvertFrom-Json
    if ($solve.status -ne 'unique' -or $solve.suggestions.Count -ne 51) {
        throw "The $edition package did not solve the Classic sample as expected."
    }
    # This fixture is cropped to the board, so supply its full bounds.
    $recognition = & $exe recognize --mode irregular --input (Join-Path $repo 'samples/recognition/irregular-daily.png') --board '0,0,924,929' |
        ConvertFrom-Json
    if ($recognition.status -ne 'recognized' -or $recognition.regions.Count -ne 9) {
        throw "The $edition package did not recognize the Irregular sample as expected."
    }

    Get-Item -LiteralPath $archive
}

$checksums = foreach ($archive in $archives) {
    $hash = (Get-FileHash -LiteralPath $archive.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $($archive.Name)"
}
[IO.File]::WriteAllText((Join-Path $assets 'SHA256SUMS.txt'), ($checksums -join [char]10) + [char]10)
Write-Host "Verified release assets: $assets"
