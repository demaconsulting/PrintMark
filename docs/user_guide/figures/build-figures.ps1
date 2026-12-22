<#
.SYNOPSIS
    Builds the figures of the user guide: PNG pictures of pages that PrintMark compiles from small example projects.

.DESCRIPTION
    The visual chapters of the user guide (the theme tutorial, the settings in the theme chapters, and the page
    anatomy) show what a theme produces. Each picture is made here from a small example project of this folder:

      1. PrintMark compiles the project with --strict (and the variant theme files that the figure names) into a PDF
         file under <OutDir>/work/.
      2. "dotnet canvasnet render" turns one page of the PDF file into a PNG file, cropped and framed.
      3. A figure that shows several crops side by side or marks something is an SVG file of the compose/ folder
         that embeds those PNG files; CanvasNet draws it into the final PNG file.

    Nothing that this script writes is committed: <OutDir> (docs/user_guide/generated/figures by default) is a build
    output, so the pictures always show what the PrintMark of the same commit draws. The user guide project finds them
    through its resource-path. The manifest of the figures is figures.psd1.

    The script fails (exit code 1) when PrintMark or CanvasNet fails, when an expected PNG file is missing or empty,
    when a page or a crop of the manifest is not within the page (CanvasNet would clip a crop silently), when a snippet
    that the user guide shows differs from the theme file that drew the figure, or when a theme file that is copied from
    a built-in help card differs from the card. Its --strict covers the compilation of the example projects and the
    rendering of the pages; whether the guide embeds the pictures is also checked by FileAssert, as a second guard, in
    addition to the --strict compilation of the guide (a missing picture, PM0024, is an error there).

    CanvasNet is the version pinned in .config/dotnet-tools.json: the script runs in the repository, so that
    "dotnet canvasnet" resolves the tool of the manifest rather than another version installed globally.
    A drawing is not bit-for-bit the same on every operating system (fonts and the last bit of floating point can move
    a few anti-aliased pixels), but on one machine two runs give identical files.

.PARAMETER PrintMark
    The printmark command to compile with. By default the "printmark" tool on the path (as in the CI job, which
    installs the tool built from the same commit); when there is none, the Debug build of the tool project of the
    repository, which is built first.

.PARAMETER OutDir
    The output folder (default docs/user_guide/generated/figures, relative to the repository). The script deletes the
    PNG files and the work folder of earlier runs in it before it builds (with -Only, only the PNG files of the named
    figures), and it refuses a folder that is, holds, or lies inside a source folder.

.PARAMETER Only
    The names of the figures to build (default: all).

.PARAMETER SkipChecks
    Skips the check of the snippets of the user guide and of the copies of help card examples.
#>
[CmdletBinding()]
param(
    [string]$PrintMark,
    [string]$OutDir = 'docs/user_guide/generated/figures',
    [string[]]$Only,
    [switch]$SkipChecks
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# "pwsh -File" passes a comma-separated list as one text
if ($Only) { $Only = @($Only | ForEach-Object { $_ -split ',' } | Where-Object { $_ }) }
# The look of every figure: the frame around a cropped page, and the resolution of a page.
$FrameColor = '#9AA5B1'
$FramePad = 2

$repo = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$here = $PSScriptRoot
$guide = Join-Path $repo 'docs/user_guide'

function Invoke-Checked {
    # Runs a command, hides its output, and throws with the output when it fails.
    param([string]$What, [string]$Command, [string[]]$Arguments)
    $output = & $Command @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "$What failed with exit code ${LASTEXITCODE}:`n$($output | Out-String)"
    }
    return $output
}

Push-Location $repo
try {
    Invoke-Checked 'dotnet tool restore' 'dotnet' @('tool', 'restore') | Out-Null

    # Run CanvasNet from the manifest only: refuse any other version
    $manifest = Get-Content -LiteralPath (Join-Path $repo '.config/dotnet-tools.json') -Raw | ConvertFrom-Json
    $pinned = $manifest.tools.'demaconsulting.canvasnet.tool'.version
    $canvasVersion = (Invoke-Checked 'canvasnet --version' 'dotnet' @('canvasnet', '--version') | Out-String).Trim()
    # Only the build metadata ("+<commit>") may follow the pinned version: 0.2.20 is not 0.2.2
    $canvasBase = ($canvasVersion -split '\+', 2)[0]
    if ($canvasBase -ne $pinned) {
        throw "CanvasNet $canvasVersion is not the version $pinned of .config/dotnet-tools.json"
    }
    Write-Host "CanvasNet $canvasVersion"

    # The compiler: the printmark tool on the path, else the Debug build of this repository
    $pm = @()
    if ($PrintMark) {
        $pm = @($PrintMark)
    }
    elseif (Get-Command printmark -ErrorAction SilentlyContinue) {
        $pm = @('printmark')
    }
    else {
        Write-Host 'No printmark tool on the path: building the tool project of this repository (Debug).'
        Invoke-Checked 'dotnet build' 'dotnet' @(
            'build', 'src/DemaConsulting.PrintMark.Tool', '-c', 'Debug', '-f', 'net10.0', '--nologo', '-v', 'q') | Out-Null
        $dll = Join-Path $repo 'src/DemaConsulting.PrintMark.Tool/bin/Debug/net10.0/DemaConsulting.PrintMark.Tool.dll'
        $pm = @('dotnet', $dll)
    }
    $pmCommand = $pm[0]
    $pmPrefix = @($pm | Select-Object -Skip 1)
    Write-Host ("PrintMark: " + ((Invoke-Checked 'printmark --version' $pmCommand ($pmPrefix + '--version') |
                    Select-Object -First 1) | Out-String).Trim())

    $manifestData = Import-PowerShellDataFile -LiteralPath (Join-Path $here 'figures.psd1')

    # --- Checks: the text and the figures cannot drift apart ---------------------------------------------------------
    if (-not $SkipChecks) {
        $failures = @()

        # A theme file that a chapter shows is a fenced block of the chapter, exactly as the file reads (without the
        # document start line)
        foreach ($snippet in $manifestData.Snippets) {
            $file = Join-Path $here $snippet.File
            $document = Join-Path $guide $snippet.Document
            $text = (Get-Content -LiteralPath $file -Raw) -replace "`r`n", "`n"
            $text = ($text -replace '^---\n', '').TrimEnd("`n")
            $chapter = (Get-Content -LiteralPath $document -Raw) -replace "`r`n", "`n"
            if (-not $chapter.Contains("`n$text`n")) {
                $failures += "The text of $($snippet.File) is not shown as it is in $($snippet.Document)"
            }
        }

        # A theme file that is copied from a built-in help card is the same as the example of the card
        foreach ($card in $manifestData.Cards) {
            $json = Invoke-Checked "printmark help $($card.Topic)" $pmCommand (
                $pmPrefix + @('help') + ($card.Topic -split ' ') + @('--examples', '--json')) | Out-String
            $example = ($json | ConvertFrom-Json).examples | Where-Object { $_.name -eq $card.Example }
            if (-not $example) {
                $failures += "The help card '$($card.Topic)' has no example '$($card.Example)'"
                continue
            }
            $file = (Get-Content -LiteralPath (Join-Path $here $card.File) -Raw) -replace "`r`n", "`n"
            $file = ($file -replace '^---\n', '').TrimEnd("`n")
            $cardText = ($example.content -replace "`r`n", "`n").TrimEnd("`n")
            if ($file -ne $cardText) {
                $failures += "$($card.File) differs from the example '$($card.Example)' of the help card '$($card.Topic)'"
            }
        }

        if ($failures.Count -gt 0) {
            $failures | ForEach-Object { Write-Host "FAIL  $_" }
            throw "$($failures.Count) check(s) failed"
        }
        Write-Host ("Checked {0} snippet(s) and {1} help card example(s)." -f
            @($manifestData.Snippets).Count, @($manifestData.Cards).Count)
    }

    # --- Figures -----------------------------------------------------------------------------------------------------
    $out = if ([System.IO.Path]::IsPathRooted($OutDir)) { $OutDir } else { Join-Path $repo $OutDir }
    $out = [System.IO.Path]::GetFullPath($out).TrimEnd('\', '/')
    $work = Join-Path $out 'work'

    function Test-SameOrInside {
        # True when $Path is $Folder or lies inside it
        param([string]$Path, [string]$Folder)
        $p = [System.IO.Path]::GetFullPath($Path).TrimEnd('\', '/')
        $f = [System.IO.Path]::GetFullPath($Folder).TrimEnd('\', '/')
        return ($p -ieq $f) -or $p.StartsWith($f + [System.IO.Path]::DirectorySeparatorChar, [System.StringComparison]::OrdinalIgnoreCase) -or
            $p.StartsWith($f + [System.IO.Path]::AltDirectorySeparatorChar, [System.StringComparison]::OrdinalIgnoreCase)
    }

    # The output folder is cleaned below, so it must be a folder that only this script fills: never the repository, a
    # folder that holds the repository or a source folder (the figure sources, the guide, the images), and never a
    # folder at the top of a drive.
    $protected = @($repo, $guide, $here, (Join-Path $repo 'docs'), (Join-Path $repo 'docs/images'))
    foreach ($folder in $protected) {
        if (Test-SameOrInside $folder $out) {
            throw "The output folder '$out' is or holds the source folder '$folder'; choose a separate folder"
        }
    }
    foreach ($folder in @($here, (Join-Path $repo 'docs/images'))) {
        if (Test-SameOrInside $out $folder) {
            throw "The output folder '$out' lies inside the source folder '$folder'; choose a separate folder"
        }
    }
    if ($null -eq [System.IO.Path]::GetDirectoryName($out)) {
        throw "The output folder '$out' is the top of a drive"
    }

    # Clean the results of earlier runs, so that a renamed or dropped figure cannot stay behind and be embedded by the
    # guide. Only the PNG files of the output folder and its work folder go; with -Only the other figures stay.
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
    if (Test-Path -LiteralPath $out) {
        $stale = Get-ChildItem -LiteralPath $out -File -Filter '*.png'
        if ($Only) { $stale = $stale | Where-Object { $Only -contains $_.BaseName } }
        $stale | Remove-Item -Force
    }
    New-Item -ItemType Directory -Force -Path $work | Out-Null

    $compiled = @{}

    function Build-Pdf {
        # Compiles a project with the variant theme files, once for each combination, and returns the PDF path
        param($Render)
        $themes = @()
        if ($Render.ContainsKey('Themes')) { $themes = @($Render.Themes) }
        $key = $Render.Project + '|' + ($themes -join '|')
        if ($compiled.ContainsKey($key)) { return $compiled[$key] }

        $pdf = Join-Path $work ($Render.Id + '.pdf')
        $arguments = @('--project', (Join-Path $here $Render.Project), '--strict', '--output', $pdf)
        foreach ($theme in $themes) {
            $arguments += @('--theme', (Join-Path $here $theme))
        }
        Invoke-Checked "printmark $($Render.Project)" $pmCommand ($pmPrefix + $arguments) | Out-Null
        $compiled[$key] = $pdf
        return $pdf
    }

    function Assert-Png {
        param([string]$Path)
        if (-not (Test-Path -LiteralPath $Path) -or (Get-Item -LiteralPath $Path).Length -lt 1024) {
            throw "The figure $Path is missing or empty"
        }
    }

    function Assert-Render {
        # CanvasNet clips a crop that reaches outside the page without a word, so the manifest is checked here: the
        # page is a whole number from 1 (CanvasNet itself fails when the PDF file has fewer pages), and the crop is
        # four percentages that lie within the page (x, y, width, height; 0 to 100, with width and height above 0).
        param($Render)
        $id = $Render.Id
        if ($Render.Page -isnot [int] -or $Render.Page -lt 1) {
            throw "The render '$id' has the page '$($Render.Page)', which is not a whole number from 1"
        }
        if (-not $Render.ContainsKey('Crop')) { return }
        $parts = @(([string]$Render.Crop) -split ',')
        $values = @()
        foreach ($part in $parts) {
            $text = $part.Trim()
            if ($text -notmatch '^\d+(\.\d+)?%$') {
                throw "The crop '$($Render.Crop)' of the render '$id' is not four percentages (x%,y%,width%,height%)"
            }
            $values += [double]::Parse($text.TrimEnd('%'), [System.Globalization.CultureInfo]::InvariantCulture)
        }
        if ($values.Count -ne 4) {
            throw "The crop '$($Render.Crop)' of the render '$id' is not four percentages (x%,y%,width%,height%)"
        }
        if ($values[2] -le 0 -or $values[3] -le 0 -or ($values[0] + $values[2]) -gt 100 -or
            ($values[1] + $values[3]) -gt 100) {
            throw "The crop '$($Render.Crop)' of the render '$id' reaches outside the page (x+width and y+height must be at most 100%)"
        }
    }

    $built = 0
    foreach ($figure in $manifestData.Figures) {
        if ($Only -and ($Only -notcontains $figure.Name)) { continue }

        $final = Join-Path $out ($figure.Name + '.png')
        $composed = $figure.ContainsKey('Compose')

        foreach ($render in $figure.Renders) {
            Assert-Render $render
            $pdf = Build-Pdf $render
            $target = if ($composed) { Join-Path $work ($render.Id + '.png') } else { $final }
            $arguments = @('canvasnet', 'render', $pdf, '--page', [string]$render.Page, '--dpi', [string]$render.Dpi)
            if ($render.ContainsKey('Crop')) {
                $arguments += @('--crop', $render.Crop)
            }
            $arguments += @('--pad', [string]$FramePad, '--pad-color', $FrameColor, '--strict', '-o', $target)
            Invoke-Checked "canvasnet render $($render.Id)" 'dotnet' $arguments | Out-Null
            Assert-Png $target
        }

        if ($composed) {
            # The composite embeds the PNG files by name, so it is drawn from the work folder
            $source = Join-Path $work ($figure.Name + '.svg')
            Copy-Item -LiteralPath (Join-Path $here $figure.Compose) -Destination $source -Force
            $arguments = @('canvasnet', 'render', $source)
            if ($figure.ContainsKey('Width')) {
                $arguments += @('--width', [string]$figure.Width)
            }
            $arguments += @('--strict', '-o', $final)
            Invoke-Checked "canvasnet render $($figure.Name)" 'dotnet' $arguments | Out-Null
            Assert-Png $final
        }

        $built++
        Write-Host ('ok    {0} ({1:N0} bytes)' -f $figure.Name, (Get-Item -LiteralPath $final).Length)
    }

    if ($Only -and $built -ne @($Only).Count) {
        throw 'A name of -Only is not a figure of figures.psd1'
    }

    if (-not $Only) {
        # Every PNG picture that a chapter of the guide embeds must exist: the output folder holds the figures of this
        # run only, so a picture that no figure of the manifest makes (a renamed or dropped one) is found here.
        $missing = @()
        foreach ($chapter in Get-ChildItem -LiteralPath $guide -File -Filter '*.md') {
            $text = Get-Content -LiteralPath $chapter.FullName -Raw
            # Examples in code (a fenced block or code span) show the syntax and embed nothing
            $text = [regex]::Replace($text, '(?ms)^(```|~~~).*?^\1', '')
            $text = [regex]::Replace($text, '`[^`\r\n]*`', '')
            foreach ($match in [regex]::Matches($text, '!\[[^\]]*\]\(([^)\s]+\.png)')) {
                $name = $match.Groups[1].Value
                $places = @((Join-Path $out $name), (Join-Path $guide $name), (Join-Path $repo "docs/images/$name"))
                if (-not ($places | Where-Object { Test-Path -LiteralPath $_ })) {
                    $missing += "$($chapter.Name) embeds $name, which no figure of figures.psd1 makes"
                }
            }
        }
        if ($missing.Count -gt 0) {
            $missing | ForEach-Object { Write-Host "FAIL  $_" }
            throw "$($missing.Count) embedded figure(s) missing"
        }
    }
    Write-Host "Built $built figure(s) in $OutDir"
}
catch {
    Write-Host "FAIL  $($_.Exception.Message)"
    exit 1
}
finally {
    Pop-Location
}
