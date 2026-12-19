<#
.SYNOPSIS
    Validates PDF files against a PDF/A-3 or PDF/UA-1 profile with the pinned veraPDF Docker image.

.DESCRIPTION
    Helper of the pdfa-validation and validate-documents jobs of .github/workflows/build.yaml; it also runs locally
    on any machine with Docker or Podman and PowerShell 7 (see CONTRIBUTING.md).

    -Prepare builds the printmark-verapdf image from .github/verapdf/Dockerfile (the pinned veraPDF image, retried
    three times because the pull from Docker Hub can fail transiently) and prints the veraPDF version.

    Otherwise each PDF file is validated with 'veraPDF --flavour <Flavor> --format mrr' and the machine-readable XML
    report is written to <ReportDir>/<file name as a slug>-<Flavor>.xml (for example 'PrintMark Build Notes.pdf'
    validated with 3u becomes printmark-build-notes-3u.xml), without a byte order mark. FileAssert judges these
    reports in the build; this script makes a failure readable in the log, the GitHub step summary, and the
    summary <ReportDir>/summary-<Flavor>.log (one line per file and one line per failed rule; the .log extension
    keeps the Markdown and spelling linters of the repository from checking the text of the rules).

    Only the veraPDF exit codes 0 (all files compliant) and 1 (at least one file is not compliant) mean that the
    validation ran; any other exit code, and a missing, empty, unparsable, malformed, or contradictory report, fails
    the script at once. A report is accepted only when it holds exactly one validation report for the requested
    profile, with the verdict 'true' or 'false', numeric failed rule and failed check counts, and a verdict that
    agrees with the exit code and the counts. All files are validated before the script fails on a non-compliant one.

.PARAMETER Prepare
    Builds the printmark-verapdf image and prints the veraPDF version. No other parameter is needed.

.PARAMETER Flavor
    The veraPDF validation profile: 3a, 3b, 3u (PDF/A-3 levels), or ua1 (PDF/UA-1).

.PARAMETER Path
    The PDF files to validate. Wildcards are expanded by this script, so a quoted pattern such as
    'artifacts/documents/*.pdf' works on every platform, and a file name may contain spaces.

.PARAMETER ReportDir
    The folder for the XML reports and the text summary. It is created when it does not exist.

.PARAMETER Image
    The name of the local image. Defaults to printmark-verapdf, the name that -Prepare builds and that the veraPDF
    entry of .versionmark.yaml runs.

.PARAMETER Engine
    The container engine: docker or podman. Defaults to docker when it is installed, otherwise podman.

.PARAMETER ExpectNonCompliant
    Negative control: the files are expected to violate the profile. The script then succeeds when every file is
    reported as not compliant and fails when a file is reported as compliant. It still fails on an exit code other
    than 0 or 1 and on a missing, empty, unparsable, malformed, or contradictory report.

.EXAMPLE
    pwsh .github/verapdf/validate.ps1 -Prepare
    pwsh .github/verapdf/validate.ps1 -Flavor 3u -Path artifacts/pdfa-local/formal-report.pdf `
        -ReportDir artifacts/verapdf/local
#>
[CmdletBinding()]
param(
    [switch]$Prepare,

    [ValidateSet('3a', '3b', '3u', 'ua1')]
    [string]$Flavor,

    [string[]]$Path,

    [string]$ReportDir,

    [string]$Image = 'printmark-verapdf',

    [ValidateSet('docker', 'podman')]
    [string]$Engine,

    [switch]$ExpectNonCompliant
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# The rule descriptions of veraPDF contain non-ASCII characters; keep the native output and the reports UTF-8
# without a byte order mark whatever the code page of the console.
$utf8 = [System.Text.UTF8Encoding]::new($false)
try { [Console]::OutputEncoding = $utf8 } catch { Write-Verbose 'The console encoding cannot be set.' }
$OutputEncoding = $utf8

$verapdfFolder = $PSScriptRoot

# Writes an error annotation for GitHub Actions (harmless in a terminal) and stops the script.
function Stop-Validation {
    param([string]$Message)
    Write-Host "::error::$Message"
    exit 1
}

# Selects the container engine.
function Get-Engine {
    if ($Engine) { return $Engine }
    foreach ($candidate in 'docker', 'podman') {
        if (Get-Command $candidate -ErrorAction SilentlyContinue) { return $candidate }
    }
    Stop-Validation 'Neither docker nor podman is installed.'
}

$container = Get-Engine

# --- Prepare: build the pinned image, retried because the pull from Docker Hub can fail transiently ---
if ($Prepare) {
    $delays = @(5, 15)
    for ($attempt = 1; $attempt -le 3; $attempt++) {
        Write-Host "Building the $Image image with $container (attempt $attempt of 3)"
        & $container build --tag $Image $verapdfFolder
        if ($LASTEXITCODE -eq 0) { break }
        if ($attempt -eq 3) { Stop-Validation "The $Image image could not be built after 3 attempts." }
        Write-Host "The image build failed with exit code $LASTEXITCODE; retrying in $($delays[$attempt - 1]) seconds"
        Start-Sleep -Seconds $delays[$attempt - 1]
    }
    & $container run --rm $Image --version
    if ($LASTEXITCODE -ne 0) { Stop-Validation "The $Image image does not run (exit code $LASTEXITCODE)." }
    exit 0
}

# --- Validate ---
if (-not $Flavor -or -not $Path -or -not $ReportDir) {
    Stop-Validation 'Specify -Flavor, -Path, and -ReportDir (or -Prepare to build the image).'
}

$files = @()
foreach ($pattern in $Path) {
    $found = @(Get-Item -Path $pattern -ErrorAction SilentlyContinue | Where-Object { -not $_.PSIsContainer })
    if ($found.Count -eq 0) { Stop-Validation "No file matches '$pattern'." }
    $files += $found
}
$files = @($files | Sort-Object -Property FullName -Unique)

# The profileName that veraPDF writes into the report of each profile.
$expectedProfile = switch ($Flavor) {
    '3a' { 'PDF/A-3a validation profile' }
    '3b' { 'PDF/A-3b validation profile' }
    '3u' { 'PDF/A-3u validation profile' }
    'ua1' { 'PDF/UA-1 validation profile' }
}

New-Item -ItemType Directory -Force -Path $ReportDir | Out-Null
$reportRoot = (Resolve-Path $ReportDir).Path

$text = [System.Text.StringBuilder]::new()
$markdown = [System.Text.StringBuilder]::new()
$expectation = if ($ExpectNonCompliant) { ' (negative control: non-compliance expected)' } else { '' }
[void]$markdown.AppendLine("### veraPDF $Flavor$expectation")
[void]$markdown.AppendLine()

$problems = 0
foreach ($file in $files) {
    $slug = ($file.BaseName.ToLowerInvariant() -replace '[^a-z0-9]+', '-').Trim('-')
    $reportPath = Join-Path $reportRoot "$slug-$Flavor.xml"
    $stderrPath = [System.IO.Path]::GetTempFileName()
    Write-Host "=== veraPDF --flavour $Flavor $($file.Name) ==="

    # One argument per value: the folder mount and the file name may contain spaces.
    $arguments = @(
        'run', '--rm',
        '--volume', "$($file.DirectoryName):/data:ro",
        $Image,
        '--flavour', $Flavor,
        '--format', 'mrr',
        '--maxfailuresdisplayed', '10',
        "/data/$($file.Name)"
    )
    $output = & $container @arguments 2> $stderrPath
    $exitCode = $LASTEXITCODE
    $stderr = (Get-Content -LiteralPath $stderrPath -Raw -ErrorAction SilentlyContinue)
    Remove-Item -LiteralPath $stderrPath -ErrorAction SilentlyContinue

    $report = ($output | ForEach-Object { "$_" }) -join "`n"
    [System.IO.File]::WriteAllText($reportPath, $report + "`n", $utf8)

    # Exit codes (https://docs.verapdf.org/cli/validation/#exit-codes): 0 all files compliant, 1 at least one
    # file not compliant; 2 invalid arguments, 3 out of memory, 4 no files, 6 I/O error, 7 parse failure,
    # 8 encryption, 9 internal exception, 10 report write error, 11 multiprocessing failure, 12 interrupted.
    if ($exitCode -ne 0 -and $exitCode -ne 1) {
        if ($stderr) { Write-Host $stderr }
        Stop-Validation "veraPDF failed with exit code $exitCode for $($file.Name) (profile $Flavor)."
    }
    if ([string]::IsNullOrWhiteSpace($report) -or $report -notmatch '<validationReport ') {
        if ($stderr) { Write-Host $stderr }
        Stop-Validation "veraPDF produced no validation report for $($file.Name) (profile $Flavor)."
    }
    try {
        $xml = [xml]$report
    }
    catch {
        Stop-Validation "The veraPDF report for $($file.Name) (profile $Flavor) is not valid XML: $($_.Exception.Message)"
    }

    # The report must hold exactly one validation result, with a well-formed verdict that matches the requested
    # profile and the exit code of veraPDF; anything else is a malformed or contradictory report and always fails,
    # also in the negative control, where a broken report must not pass as a non-compliant file.
    $validations = @($xml.SelectNodes('//validationReport'))
    if ($validations.Count -ne 1) {
        Stop-Validation ("The veraPDF report for $($file.Name) (profile $Flavor) holds $($validations.Count) " +
            'validation reports instead of one.')
    }
    $validation = $validations[0]
    $details = $validation.SelectSingleNode('details')
    $batch = $xml.SelectSingleNode('//batchSummary')
    if (-not $details -or -not $batch) {
        Stop-Validation "The veraPDF report for $($file.Name) (profile $Flavor) lacks its validation result."
    }
    if ($batch.GetAttribute('failedToParse') -ne '0') {
        Stop-Validation "veraPDF could not parse $($file.Name) (profile $Flavor)."
    }

    $verdictText = $validation.GetAttribute('isCompliant')
    if ($verdictText -ne 'true' -and $verdictText -ne 'false') {
        Stop-Validation ("The veraPDF report for $($file.Name) (profile $Flavor) has the verdict '$verdictText' " +
            "instead of 'true' or 'false'.")
    }
    $compliant = $verdictText -eq 'true'

    $counts = @{}
    foreach ($name in 'failedRules', 'failedChecks') {
        $value = 0
        if (-not [int]::TryParse($details.GetAttribute($name), [System.Globalization.NumberStyles]::None,
                [System.Globalization.CultureInfo]::InvariantCulture, [ref]$value)) {
            Stop-Validation ("The veraPDF report for $($file.Name) (profile $Flavor) has the non-numeric " +
                "$name '$($details.GetAttribute($name))'.")
        }
        $counts[$name] = $value
    }
    $failedRules = $counts['failedRules']
    $failedChecks = $counts['failedChecks']

    $profile = $validation.GetAttribute('profileName')
    if ($profile -ne $expectedProfile) {
        Stop-Validation ("The veraPDF report for $($file.Name) is for the profile '$profile' instead of " +
            "'$expectedProfile' (profile $Flavor).")
    }

    if ($compliant -and ($exitCode -ne 0 -or $failedRules -ne 0 -or $failedChecks -ne 0)) {
        Stop-Validation ("The veraPDF report for $($file.Name) (profile $Flavor) contradicts itself: it is compliant " +
            "with the exit code $exitCode, $failedRules failed rules, and $failedChecks failed checks.")
    }
    if (-not $compliant -and ($exitCode -ne 1 -or $failedRules -eq 0)) {
        Stop-Validation ("The veraPDF report for $($file.Name) (profile $Flavor) contradicts itself: it is not " +
            "compliant with the exit code $exitCode and $failedRules failed rules.")
    }

    $verdict = if ($compliant) { 'PASS' } else { 'FAIL' }
    $line = "$verdict $Flavor $($file.Name) failedRules=$failedRules failedChecks=$failedChecks ($profile)"
    Write-Host $line
    [void]$text.AppendLine($line)
    [void]$markdown.AppendLine("- **$verdict** ``$($file.Name)``: $failedRules failed rules, $failedChecks failed checks ($profile)")

    foreach ($rule in $xml.SelectNodes("//validationReport/details/rule[@status='failed']")) {
        $description = ($rule.SelectSingleNode('description').InnerText -replace '\s+', ' ').Trim()
        $number = $rule.GetAttribute('testNumber')
        $clause = if ($number) { "$($rule.GetAttribute('clause')) test $number" } else { $rule.GetAttribute('clause') }
        $ruleLine = "  $clause ($($rule.GetAttribute('failedChecks')) checks): $description"
        Write-Host $ruleLine
        [void]$text.AppendLine($ruleLine)
        [void]$markdown.AppendLine("  - ``$clause`` ($($rule.GetAttribute('failedChecks')) checks): $description")
    }

    if ($ExpectNonCompliant) {
        if ($compliant) {
            Write-Host "::error::$($file.Name) was expected to violate the $Flavor profile but veraPDF reports it as compliant."
            $problems++
        }
    }
    elseif (-not $compliant) {
        Write-Host "::error::$($file.Name) is not compliant with the $Flavor profile."
        $problems++
    }
}

[void]$markdown.AppendLine()
$summaryName = "summary-$Flavor"
[System.IO.File]::WriteAllText((Join-Path $reportRoot "$summaryName.log"), $text.ToString(), $utf8)
if ($env:GITHUB_STEP_SUMMARY) {
    [System.IO.File]::AppendAllText($env:GITHUB_STEP_SUMMARY, $markdown.ToString(), $utf8)
}

if ($problems -gt 0) {
    Write-Host "veraPDF profile ${Flavor}: $problems of $($files.Count) file(s) did not give the expected verdict."
    exit 1
}
Write-Host "veraPDF profile ${Flavor}: $($files.Count) file(s) gave the expected verdict."
exit 0
