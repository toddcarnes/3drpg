param(
    [Parameter(Mandatory = $true, Position = 0, ValueFromRemainingArguments = $true)]
    [int[]]$Issues
)

$ErrorActionPreference = "Stop"

$utf8NoBom = [System.Text.UTF8Encoding]::new($false)
[Console]::OutputEncoding = $utf8NoBom
$OutputEncoding = $utf8NoBom

function Format-IssueLinks {
    param($Nodes)

    if ($null -eq $Nodes) {
        return "(none)"
    }

    $items = @($Nodes)
    if ($items.Count -eq 0) {
        return "(none)"
    }

    return (($items | ForEach-Object { "#$($_.number) [$($_.state)] $($_.title)" }) -join "; ")
}

foreach ($issueNumber in $Issues) {
    $raw = gh issue view $issueNumber --json number,title,state,labels,parent,blockedBy,blocking
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to read issue #$issueNumber."
    }

    $issue = $raw | ConvertFrom-Json
    $labels = @($issue.labels | ForEach-Object { $_.name })
    $labelText = if ($labels.Count -eq 0) { "(none)" } else { $labels -join ", " }
    $parentText = if ($null -eq $issue.parent) {
        "(none)"
    } else {
        "#$($issue.parent.number) [$($issue.parent.state)] $($issue.parent.title)"
    }

    Write-Output "#$($issue.number) [$($issue.state)] $($issue.title)"
    Write-Output "  labels: $labelText"
    Write-Output "  parent: $parentText"
    Write-Output "  blocked_by: $(Format-IssueLinks $issue.blockedBy.nodes)"
    Write-Output "  blocking: $(Format-IssueLinks $issue.blocking.nodes)"
}
