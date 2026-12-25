param(
    [int[]]$Issues
)

$ErrorActionPreference = "Stop"

$utf8NoBom = [System.Text.UTF8Encoding]::new($false)
[Console]::OutputEncoding = $utf8NoBom
$OutputEncoding = $utf8NoBom

$markers = @(
    ([string][char]0x256C),                                      # CP437 box drawing mojibake
    ([string][char]0x0393 + [string][char]0x00F6),               # CP437/UTF-8 mojibake
    ([string][char]0x0393 + [string][char]0x00F2),               # CP437/UTF-8 mojibake
    ([string][char]0x0393 + [string][char]0x00C7),               # CP437/UTF-8 mojibake
    ([string][char]0x0393 + [string][char]0x00FB),               # CP437/UTF-8 mojibake
    ([string][char]0x0393 + [string][char]0x00A3),               # CP437/UTF-8 mojibake
    ([string][char]0x00E2 + [string][char]0x20AC),               # CP1252/UTF-8 mojibake
    ([string][char]0xFFFD)                                       # Unicode replacement character
)

if ($null -eq $Issues -or $Issues.Count -eq 0) {
    $rawNumbers = gh issue list --state open --limit 200 --json number --jq '.[].number'
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to list open issues."
    }

    $Issues = @($rawNumbers | ForEach-Object { [int]$_ })
}

if ($Issues.Count -eq 0) {
    Write-Output "No issues to check."
    exit 0
}

$foundMojibake = $false

foreach ($issueNumber in $Issues) {
    $raw = gh issue view $issueNumber --json number,title,body,comments
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to read issue #$issueNumber."
    }

    $issue = $raw | ConvertFrom-Json
    $fields = @(
        [pscustomobject]@{ Name = "title"; Text = $issue.title },
        [pscustomobject]@{ Name = "body"; Text = $issue.body }
    )

    $commentIndex = 0
    foreach ($comment in @($issue.comments)) {
        $commentIndex++
        $fields += [pscustomobject]@{ Name = "comment $commentIndex"; Text = $comment.body }
    }

    foreach ($field in $fields) {
        if ($null -eq $field.Text) {
            continue
        }

        $lines = $field.Text -split "`r?`n"
        for ($lineIndex = 0; $lineIndex -lt $lines.Count; $lineIndex++) {
            foreach ($marker in $markers) {
                if ($lines[$lineIndex].IndexOf($marker, [StringComparison]::Ordinal) -ge 0) {
                    Write-Output ("ISSUE #{0} {1} line {2}: possible mojibake" -f $issue.number, $field.Name, ($lineIndex + 1))
                    $foundMojibake = $true
                    break
                }
            }
        }
    }
}

if ($foundMojibake) {
    exit 1
}

Write-Output "No mojibake signatures found."
exit 0
