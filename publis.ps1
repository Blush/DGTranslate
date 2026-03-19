Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# -----------------------------
# Settings
# -----------------------------
$PropsFileName = "Directory.Build.props"
$ProjectRelPath = "DGTranslate\DGTranslate.csproj"

# dotnet publish settings
$Configuration = "Release"
$Runtime = "win-x64"
$SelfContained = $true
$PublishSingleFile = $true

# output folders
$ArtifactsDirName = "artifacts"
$PublishDirName = "publish-win-x64"
$ReleasesDirName = "releases"

# -----------------------------
# Helpers
# -----------------------------
function Require-Command([string]$name) {
  if (-not (Get-Command $name -ErrorAction SilentlyContinue)) {
    throw ("Required command not found: {0}" -f $name)
  }
}

function Ensure-Dir([string]$path) {
  if (-not (Test-Path $path)) {
    New-Item -ItemType Directory -Path $path | Out-Null
  }
}

function Load-PropsXml([string]$path) {
  if (-not (Test-Path $path)) {
    throw ("File not found: {0}" -f $path)
  }
  $xml = New-Object System.Xml.XmlDocument
  $xml.PreserveWhitespace = $true
  $xml.Load($path)
  return $xml
}

function Get-XmlNodeValue([System.Xml.XmlDocument]$xml, [string]$nodeName) {
  $node = $xml.SelectSingleNode("//$nodeName")
  if ($null -eq $node) {
    throw ("Node not found in props: {0}" -f $nodeName)
  }
  return $node.InnerText.Trim()
}

function Set-XmlNodeValue([System.Xml.XmlDocument]$xml, [string]$nodeName, [string]$value) {
  $node = $xml.SelectSingleNode("//$nodeName")
  if ($null -eq $node) {
    throw ("Node not found in props: {0}" -f $nodeName)
  }
  $node.InnerText = $value
}

function Parse-SemVer([string]$version) {
  if ($version -notmatch '^\s*(\d+)\.(\d+)\.(\d+)\s*$') {
    throw ("Version is not Major.Minor.Patch: {0}" -f $version)
  }
  return @{
    Major = [int]$Matches[1]
    Minor = [int]$Matches[2]
    Patch = [int]$Matches[3]
  }
}

function Format-SemVer([int]$maj, [int]$min, [int]$pat) {
  return ("{0}.{1}.{2}" -f $maj, $min, $pat)
}

function Format-Win4([int]$maj, [int]$min, [int]$pat) {
  return ("{0}.{1}.{2}.0" -f $maj, $min, $pat)
}

function Print-Help {
  Write-Host ""
  Write-Host "Enter version increment command:"
  Write-Host "  [Enter] or 'p'   => patch + 1"
  Write-Host "  'patch N'        => patch = N"
  Write-Host "  'minor'          => minor + 1, patch = 0"
  Write-Host "  'minor N'        => minor = N, patch = 0"
  Write-Host "  'major'          => major + 1, minor = 0, patch = 0"
  Write-Host "  'major N'        => major = N, minor = 0, patch = 0"
  Write-Host ""
}

function Compute-NewVersion([hashtable]$cur, [string]$cmdRaw) {
  if ($null -eq $cmdRaw) { $cmdRaw = "" }
  $cmd = $cmdRaw.Trim()

  $maj = [int]$cur.Major
  $min = [int]$cur.Minor
  $pat = [int]$cur.Patch

  if ($cmd -eq "" -or $cmd -ieq "p") {
    $pat += 1
    return @{ Major=$maj; Minor=$min; Patch=$pat }
  }

  $parts = $cmd -split '\s+'
  $verb = $parts[0].ToLowerInvariant()
  $argProvided = ($parts.Count -ge 2)

  function Parse-NonNegInt([string]$s) {
    if ($s -notmatch '^\d+$') { throw ("Invalid number: {0}" -f $s) }
    return [int]$s
  }

  switch ($verb) {
    "patch" {
      if ($argProvided) { $pat = Parse-NonNegInt $parts[1] } else { $pat += 1 }
      return @{ Major=$maj; Minor=$min; Patch=$pat }
    }
    "minor" {
      if ($argProvided) { $min = Parse-NonNegInt $parts[1] } else { $min += 1 }
      $pat = 0
      return @{ Major=$maj; Minor=$min; Patch=$pat }
    }
    "major" {
      if ($argProvided) { $maj = Parse-NonNegInt $parts[1] } else { $maj += 1 }
      $min = 0
      $pat = 0
      return @{ Major=$maj; Minor=$min; Patch=$pat }
    }
    default {
      throw ("Unknown command: {0}" -f $cmd)
    }
  }
}

function Get-GitBranch {
  $b = (git rev-parse --abbrev-ref HEAD).Trim()
  if ([string]::IsNullOrWhiteSpace($b)) { throw "Cannot determine git branch." }
  return $b
}

function Warn-IfDirtyRepo {
  try {
    $status = (git status --porcelain).Trim()
    if (-not [string]::IsNullOrWhiteSpace($status)) {
      Write-Host "WARNING: Working directory has uncommitted changes." -ForegroundColor Yellow
    }
  } catch {
    # ignore
  }
}

function Copy-PublishToRelease([string]$publishDir, [string]$releaseDir) {
  Ensure-Dir $releaseDir
  if (Test-Path $releaseDir) {
    Get-ChildItem -Path $releaseDir -Force | Remove-Item -Recurse -Force
  }
  Copy-Item -Path (Join-Path $publishDir "*") -Destination $releaseDir -Recurse -Force
}

function Create-ReleaseArchive([string]$releaseDir) {
  $archivePath = "Windows_{0}.zip" -f $releaseDir
  if (Test-Path $archivePath) {
    Remove-Item -Path $archivePath -Force
  }

  Push-Location $releaseDir
  try {
    $itemsToArchive = Get-ChildItem -Recurse -Force |
      Where-Object { -not (-not $_.PSIsContainer -and $_.Name -ieq "appsettings.Local.json") } |
      ForEach-Object { $_.FullName.Substring($releaseDir.Length + 1) }

    if ($itemsToArchive.Count -eq 0) {
      throw ("No files to archive in release directory: {0}" -f $releaseDir)
    }

    Compress-Archive -Path $itemsToArchive -DestinationPath $archivePath
  }
  finally {
    Pop-Location
  }

  return $archivePath
}

# -----------------------------
# Main
# -----------------------------
Require-Command dotnet
Require-Command git

Warn-IfDirtyRepo

$repoRoot = (Get-Location).Path
$propsPath = Join-Path $repoRoot $PropsFileName
$projectPath = Join-Path $repoRoot $ProjectRelPath

$xml = Load-PropsXml $propsPath
$currentVersionText = Get-XmlNodeValue $xml "Version"
$cur = Parse-SemVer $currentVersionText

Write-Host ("Current Version: {0}" -f $currentVersionText)
try {
  Write-Host ("AssemblyVersion: {0}" -f (Get-XmlNodeValue $xml "AssemblyVersion"))
  Write-Host ("FileVersion:     {0}" -f (Get-XmlNodeValue $xml "FileVersion"))
} catch {}

Print-Help
$inputCmd = Read-Host "Command"
$new = Compute-NewVersion $cur $inputCmd

$newVersionText = Format-SemVer $new.Major $new.Minor $new.Patch
$newWin4 = Format-Win4 $new.Major $new.Minor $new.Patch

Write-Host ("New Version: {0}" -f $newVersionText)

# Update required props nodes
Set-XmlNodeValue $xml "Version" $newVersionText
Set-XmlNodeValue $xml "AssemblyVersion" $newWin4
Set-XmlNodeValue $xml "FileVersion" $newWin4
$xml.Save($propsPath)

Write-Host ("Updated props: {0}" -f $propsPath)

# Publish to ./artifacts/publish-win-x64
$artifactsRoot = Join-Path $repoRoot $ArtifactsDirName
$publishOut = Join-Path $artifactsRoot $PublishDirName
if (Test-Path $publishOut) { Remove-Item -Recurse -Force $publishOut }
Ensure-Dir $publishOut

Write-Host "Running dotnet publish..."
dotnet publish $projectPath `
  -c $Configuration `
  -r $Runtime `
  --self-contained $SelfContained `
  /p:PublishSingleFile=$PublishSingleFile `
  -o $publishOut

Write-Host ("Publish output: {0}" -f $publishOut)

# Branch name
$branch = Get-GitBranch
Write-Host ("Branch: {0}" -f $branch)

# Copy to ./releases/<version>[ branch]
$releasesRoot = Join-Path $repoRoot $ReleasesDirName
Ensure-Dir $releasesRoot

$releaseFolderName = $newVersionText
if ($branch -ne "main") {
  $releaseFolderName = ("{0} {1}" -f $newVersionText, $branch)
}

$releaseDir = Join-Path $releasesRoot $releaseFolderName
Write-Host ("Copying to: {0}" -f $releaseDir)
Copy-PublishToRelease -publishDir $publishOut -releaseDir $releaseDir

$archivePath = Create-ReleaseArchive -releaseDir $releaseDir
Write-Host ("Archive created: {0}" -f $archivePath)

# Tag on main branch
if ($branch -eq "main") {
  $tagName = $newVersionText

  # Check if tag exists (by exit code)
  $null = & git rev-parse -q --verify ("refs/tags/{0}" -f $tagName) 2>$null
  if ($LASTEXITCODE -ne 0) {
    # Create tag
    $null = & git tag $tagName 2>$null
    if ($LASTEXITCODE -ne 0) {
      throw ("git tag failed for {0}" -f $tagName)
    }
    Write-Host ("Created tag: {0}" -f $tagName)
  }
}
else {
  Write-Host "Not main - skipping tag."
}

Write-Host ("Done. Release: {0}" -f $releaseDir)

