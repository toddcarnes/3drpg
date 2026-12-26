param(
    [string]$Root = (Split-Path -Parent $PSScriptRoot),
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$utf8NoBom = [System.Text.UTF8Encoding]::new($false)
[Console]::OutputEncoding = $utf8NoBom
$OutputEncoding = $utf8NoBom

$Root = [System.IO.Path]::GetFullPath($Root)
$failures = [System.Collections.Generic.List[string]]::new()

function Add-Failure {
    param([string]$Message)
    $failures.Add($Message)
}

function Format-Excerpt {
    param([string]$Value, [int]$MaxLength = 180)
    if ($null -eq $Value) {
        return "<null>"
    }

    $singleLine = $Value -replace "`r?`n", " "
    if ($singleLine.Length -le $MaxLength) {
        return $singleLine
    }

    return $singleLine.Substring(0, $MaxLength) + "..."
}

function Read-TextFile {
    param([string]$Path)
    return [System.IO.File]::ReadAllText($Path)
}

function Read-DocLines {
    param([string]$Path)
    $text = (Read-TextFile -Path $Path).Replace("`r`n", "`n").Replace("`r", "`n")
    return @($text -split "`n")
}

function Get-SectionLines {
    param(
        [string[]]$Lines,
        [string]$StartPattern,
        [string]$EndPattern
    )

    $start = -1
    for ($i = 0; $i -lt $Lines.Count; $i++) {
        if ($Lines[$i] -cmatch $StartPattern) {
            $start = $i
            break
        }
    }

    if ($start -lt 0) {
        return @()
    }

    $end = $Lines.Count
    for ($i = $start + 1; $i -lt $Lines.Count; $i++) {
        if ($Lines[$i] -cmatch $EndPattern) {
            $end = $i
            break
        }
    }

    if ($start -ge $end) {
        return @()
    }

    return @($Lines[$start..($end - 1)])
}

function Get-BlockAfterHeading {
    param(
        [string[]]$Lines,
        [string]$HeadingPattern
    )

    $start = -1
    for ($i = 0; $i -lt $Lines.Count; $i++) {
        if ($Lines[$i] -cmatch $HeadingPattern) {
            $start = $i
            break
        }
    }

    if ($start -lt 0) {
        return @()
    }

    $end = $Lines.Count
    for ($i = $start + 1; $i -lt $Lines.Count; $i++) {
        if ($Lines[$i] -cmatch '^#{2,4} ') {
            $end = $i
            break
        }
    }

    if ($start + 1 -ge $end) {
        return @()
    }

    return @($Lines[($start + 1)..($end - 1)])
}

function Get-SubsectionBlocks {
    param([string[]]$Lines)

    $blocks = [System.Collections.Generic.List[object]]::new()
    $current = $null
    foreach ($line in $Lines) {
        $match = [regex]::Match($line, '^#### `([^`]+)`')
        if ($match.Success) {
            $current = [pscustomobject]@{
                Name  = $match.Groups[1].Value
                Lines = [System.Collections.Generic.List[string]]::new()
            }
            $blocks.Add($current)
        }
        elseif ($null -ne $current) {
            $current.Lines.Add($line)
        }
    }

    return $blocks.ToArray()
}

function Split-MarkdownRow {
    param([string]$Line)

    $cells = [System.Collections.Generic.List[string]]::new()
    $builder = [System.Text.StringBuilder]::new()
    $inCode = $false
    $escaped = $false
    $trimmed = $Line.Trim()
    for ($i = 0; $i -lt $trimmed.Length; $i++) {
        $ch = $trimmed[$i]
        if ($escaped) {
            [void]$builder.Append($ch)
            $escaped = $false
            continue
        }

        if ($ch -eq [char]92) {
            $escaped = $true
            [void]$builder.Append($ch)
            continue
        }

        if ($ch -eq [char]96) {
            $inCode = -not $inCode
            [void]$builder.Append($ch)
            continue
        }

        if ($ch -eq [char]124 -and -not $inCode) {
            $cells.Add($builder.ToString().Trim())
            [void]$builder.Clear()
            continue
        }

        [void]$builder.Append($ch)
    }

    $cells.Add($builder.ToString().Trim())
    if ($cells.Count -gt 1 -and $cells[0] -eq '') {
        $cells.RemoveAt(0)
    }

    if ($cells.Count -gt 1 -and $cells[$cells.Count - 1] -eq '') {
        $cells.RemoveAt($cells.Count - 1)
    }

    return $cells.ToArray()
}

function Get-TableRowsSimple {
    param([string[]]$Lines)

    $rows = [System.Collections.Generic.List[string]]::new()
    foreach ($line in @($Lines)) {
        if ($line -notmatch '^\s*\|') {
            continue
        }

        $cells = @(Split-MarkdownRow -Line $line)
        if ($cells.Count -eq 0) {
            continue
        }

        $first = $cells[0].Trim()
        if ($first -ceq 'Key' -or $first -ceq 'Code' -or $first -ceq 'Rejection code' -or $first -match '^:?-{2,}:?$') {
            continue
        }

        $rows.Add($line)
    }

    return $rows.ToArray()
}

function Get-HandshakeKeyTable {
    param(
        [string[]]$Lines,
        [string]$SectionName
    )

    $table = [System.Collections.Generic.Dictionary[string, string[]]]::new([System.StringComparer]::Ordinal)
    $started = $false
    foreach ($line in @($Lines)) {
        if ($line -notmatch '^\s*\|') {
            if ($started) {
                break
            }

            continue
        }

        $started = $true
        $cells = @(Split-MarkdownRow -Line $line)
        if ($cells.Count -eq 0) {
            continue
        }

        $first = $cells[0].Trim()
        if ($first -ceq 'Key' -or $first -ceq 'Rejection code' -or $first -match '^:?-{2,}:?$') {
            continue
        }

        if ($cells.Count -ne 4) {
            Add-Failure ("Section 2.2 {0} table row has {1} columns (expected 4): {2}" -f $SectionName, $cells.Count, (Format-Excerpt -Value $line))
            continue
        }

        $keyMatch = [regex]::Match($cells[0], '^`([^`]+)`$')
        if (-not $keyMatch.Success) {
            Add-Failure ("Section 2.2 {0} table has malformed key cell '{1}'." -f $SectionName, $cells[0])
            continue
        }

        $key = $keyMatch.Groups[1].Value
        if ($table.ContainsKey($key)) {
            Add-Failure ("Section 2.2 {0} table lists key '{1}' more than once." -f $SectionName, $key)
            continue
        }

        $table[$key] = $cells
    }

    return $table
}

function Normalize-Description {
    param([string]$Value)

    if ($null -eq $Value) {
        return ''
    }

    $normalized = [System.Net.WebUtility]::HtmlDecode($Value)
    $normalized = $normalized.Replace([string][char]96, '')
    $normalized = [regex]::Replace($normalized, '\s+', ' ').Trim()
    $normalized = [regex]::Replace(
        $normalized,
        '^(Gets or sets|Gets|Sets)\s+',
        '',
        [System.Text.RegularExpressions.RegexOptions]::IgnoreCase)
    $normalized = [regex]::Replace(
        $normalized,
        '^(the|a|an)\s+',
        '',
        [System.Text.RegularExpressions.RegexOptions]::IgnoreCase)
    if ($normalized.Length -gt 0) {
        $normalized = $normalized.Substring(0, 1).ToUpperInvariant() + $normalized.Substring(1)
    }

    return $normalized
}

function Get-SetDiff {
    param(
        [string[]]$Expected,
        [string[]]$Actual
    )

    $expectedSet = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
    $actualSet = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
    foreach ($item in @($Expected)) {
        [void]$expectedSet.Add($item)
    }

    foreach ($item in @($Actual)) {
        [void]$actualSet.Add($item)
    }

    $missing = [System.Collections.Generic.List[string]]::new()
    $extra = [System.Collections.Generic.List[string]]::new()
    foreach ($item in $expectedSet) {
        if (-not $actualSet.Contains($item)) {
            $missing.Add($item)
        }
    }

    foreach ($item in $actualSet) {
        if (-not $expectedSet.Contains($item)) {
            $extra.Add($item)
        }
    }

    return [pscustomobject]@{
        Missing = @($missing | Sort-Object)
        Extra   = @($extra | Sort-Object)
    }
}

function Check-SetEqual {
    param(
        [string[]]$Expected,
        [string[]]$Actual,
        [string]$Context,
        [string]$ExpectedLabel = 'expected',
        [string]$ActualLabel = 'actual'
    )

    $diff = Get-SetDiff -Expected $Expected -Actual $Actual
    if ($diff.Missing.Count -gt 0) {
        Add-Failure ("{0}: missing from {1}: {2}" -f $Context, $ActualLabel, ($diff.Missing -join ', '))
    }

    if ($diff.Extra.Count -gt 0) {
        Add-Failure ("{0}: unexpected in {1}: {2}" -f $Context, $ActualLabel, ($diff.Extra -join ', '))
    }
}

$toolProject = Join-Path $Root "scripts/ProtocolMetadata/ProtocolMetadata.csproj"
$tempJson = Join-Path ([System.IO.Path]::GetTempPath()) ("3drpg-protocol-metadata-{0}.json" -f [Guid]::NewGuid().ToString("N"))
try {
    Write-Output "Collecting protocol metadata from Engine.Protocol..."
    & dotnet run --project $toolProject -c $Configuration -- --root $Root --output $tempJson
    if ($LASTEXITCODE -ne 0) {
        throw "ProtocolMetadata helper exited with code $LASTEXITCODE."
    }

    $meta = (Read-TextFile -Path $tempJson) | ConvertFrom-Json
}
catch {
    Write-Output ("Protocol documentation verification FAILED: could not collect protocol metadata: {0}" -f $_.Exception.Message)
    if (Test-Path -Path $tempJson) {
        Remove-Item -Path $tempJson -Force
    }

    exit 1
}
finally {
    if (Test-Path -Path $tempJson) {
        Remove-Item -Path $tempJson -Force
    }
}

$revision = [int]$meta.revision
$fingerprint = [string]$meta.fingerprint

# ---------------------------------------------------------------------------
# Protocol identity, manifest, and handshake metadata checks
# ---------------------------------------------------------------------------
if ($fingerprint -cnotmatch '^[0-9a-f]{64}$') {
    Add-Failure ("ProtocolVersion.SchemaFingerprint is not a 64-character lowercase hex digest: '{0}'" -f $fingerprint)
}

if ($meta.protocolSchemaFingerprint -cne $fingerprint) {
    Add-Failure ("ProtocolSchema.Fingerprint '{0}' differs from ProtocolVersion.SchemaFingerprint '{1}'." -f $meta.protocolSchemaFingerprint, $fingerprint)
}

if ($revision -lt 1) {
    Add-Failure ("ProtocolVersion.Revision must be >= 1 (actual {0})." -f $revision)
}

if ($meta.manifest.hasCarriageReturn) {
    Add-Failure "ProtocolSchema.Manifest contains CR characters; canonical manifest line endings must be LF only."
}

if (-not $meta.manifest.startsWithFormat) {
    Add-Failure ("ProtocolSchema.Manifest does not start with '{0}\n'." -f $meta.manifestFormat)
}

if (-not $meta.manifest.endsWithNewline) {
    Add-Failure "ProtocolSchema.Manifest does not end with a trailing LF."
}

if (-not $meta.manifest.hashMatchesFingerprint) {
    Add-Failure "SHA-256 of ProtocolSchema.Manifest does not equal ProtocolSchema.Fingerprint."
}

if (-not $meta.manifest.buildManifestMatches) {
    Add-Failure "ProtocolSchema.Manifest differs from ProtocolSchema.BuildManifest()."
}

if (-not $meta.manifest.computedFingerprintMatches) {
    Add-Failure "ProtocolSchema.ComputeFingerprint(...) does not reproduce ProtocolSchema.Fingerprint."
}

if (-not $meta.manifest.containsWireMessage) {
    Add-Failure "ProtocolSchema.Manifest does not include the WireMessage DTO."
}

if (@($meta.manifest.handshakeDtos).Count -gt 0) {
    Add-Failure ("ProtocolSchema.Manifest includes handshake DTO entries: {0}" -f (@($meta.manifest.handshakeDtos) -join ', '))
}

$dtoByName = [System.Collections.Generic.Dictionary[string, object]]::new([System.StringComparer]::Ordinal)
foreach ($dto in @($meta.dtos)) {
    if ($dtoByName.ContainsKey([string]$dto.name)) {
        Add-Failure ("Engine.Protocol contains duplicate DTO type name '{0}'." -f $dto.name)
    }
    else {
        $dtoByName[[string]$dto.name] = $dto
    }
}

$dtoFullNames = @($meta.dtos | ForEach-Object { [string]$_.fullName })
$manifestDtoSet = @($meta.manifest.dtoTypes)
Check-SetEqual -Expected $dtoFullNames -Actual $manifestDtoSet -Context "Schema manifest DTO coverage" -ExpectedLabel "Engine.Protocol DTO reflection" -ActualLabel "ProtocolSchema.Manifest"

$protocolEnumFullNames = @($meta.protocolEnums | ForEach-Object { [string]$_.fullName })
$manifestEnumSet = @($meta.manifest.enumTypes)
Check-SetEqual -Expected $protocolEnumFullNames -Actual $manifestEnumSet -Context "Schema manifest protocol enum coverage" -ExpectedLabel "Engine.Protocol public enums" -ActualLabel "ProtocolSchema.Manifest"

$wireEnumNames = @($meta.wireEnums | ForEach-Object { [string]$_.name })
$manifestWireEnums = @($meta.manifest.wireEnums)
Check-SetEqual -Expected $wireEnumNames -Actual $manifestWireEnums -Context "Schema manifest wire-enum contract coverage" -ExpectedLabel "ProtocolWireEnums contracts" -ActualLabel "ProtocolSchema.Manifest"

$expectedRegisteredTypes = @($meta.dtos | Where-Object { $_.name -cne 'WireMessage' } | ForEach-Object { [string]$_.fullName })
$registeredTypes = @($meta.registeredTypeNames)
Check-SetEqual -Expected $expectedRegisteredTypes -Actual $registeredTypes -Context "ProtocolPacketCodec DTO registry coverage" -ExpectedLabel "DTOs except WireMessage" -ActualLabel "RegisteredTypeNames"

$expectedConstants = [ordered]@{
    magic                       = '3drpg.handshake'
    bootstrapVersion            = 1
    maxFrameBytes               = 65536
    helloKind                   = 'hello'
    welcomeKind                 = 'welcome'
    rejectedKind                = 'rejected'
    maxMapEntries               = 256
    maxClientKindLength         = 32
    maxClientNameLength         = 80
    maxClientVersionLength      = 64
    maxServerVersionLength      = 64
    maxRejectionMessageLength   = 512
    maxCapabilityTokenLength    = 128
    maxCapabilityValueLength    = 256
    maxCapabilityEntries        = 32
    maxLimitEntries             = 32
    maxErrorCodeLength          = 64
    maxFrameBytesLimitKey       = 'maxFrameBytes'
    defaultTimeoutSeconds       = 10
}

$constants = $meta.handshake.constants
foreach ($name in $expectedConstants.Keys) {
    $actual = $constants.$name
    $expected = $expectedConstants[$name]
    if ($expected -is [string]) {
        if ([string]$actual -cne $expected) {
            Add-Failure ("Frozen handshake constant HandshakeProtocol.{0} changed: expected '{1}', actual '{2}'. Update bootstrap/guide checks deliberately if this is an intentional handshake schema change." -f $name, $expected, $actual)
        }
    }
    elseif ([double]$actual -ne [double]$expected) {
        Add-Failure ("Frozen handshake constant HandshakeProtocol.{0} changed: expected {1}, actual {2}." -f $name, $expected, $actual)
    }
}

$expectedErrorCodes = [ordered]@{
    protocolRevisionMismatch      = 'protocol_revision_mismatch'
    protocolSchemaMismatch        = 'protocol_schema_mismatch'
    handshakeRequired             = 'handshake_required'
    malformedHandshake            = 'malformed_handshake'
    handshakeTooLarge             = 'handshake_too_large'
    handshakeTimeout              = 'handshake_timeout'
    unsupportedBootstrapVersion   = 'unsupported_bootstrap_version'
    legacyServerResponse          = 'legacy_server_response'
    handshakeFailed               = 'handshake_failed'
}

$expectedServerCodeValues = @($expectedErrorCodes.Keys | Where-Object { $_ -notin @('legacyServerResponse', 'handshakeFailed') } | ForEach-Object { $expectedErrorCodes[$_] })

$errorCodes = $meta.handshake.errorCodes
foreach ($name in $expectedErrorCodes.Keys) {
    $actual = [string]$errorCodes.$name
    $expected = $expectedErrorCodes[$name]
    if ($actual -cne $expected) {
        Add-Failure ("Frozen handshake error code HandshakeErrorCodes.{0} changed: expected '{1}', actual '{2}'." -f $name, $expected, $actual)
    }
}

$expectedShapes = [ordered]@{
    HandshakeHello = [ordered]@{
        Kind = 'hello'
        Properties = @(
            'ProtocolRevision|int',
            'SchemaFingerprint|string',
            'ClientKind|string',
            'ClientName|string',
            'ClientVersion|string',
            'Capabilities|Dictionary<string, string>'
        )
    }
    HandshakeWelcome = [ordered]@{
        Kind = 'welcome'
        Properties = @(
            'ProtocolRevision|int',
            'SchemaFingerprint|string',
            'ServerVersion|string',
            'Capabilities|Dictionary<string, string>',
            'Limits|Dictionary<string, long>'
        )
    }
    HandshakeRejected = [ordered]@{
        Kind = 'rejected'
        Properties = @(
            'Code|string',
            'Message|string',
            'ServerVersion|string',
            'ExpectedProtocolRevision|int?',
            'ReceivedProtocolRevision|int?',
            'ExpectedSchemaFingerprint|string?',
            'ReceivedSchemaFingerprint|string?'
        )
    }
}

$shapeByName = [System.Collections.Generic.Dictionary[string, object]]::new([System.StringComparer]::Ordinal)
foreach ($shape in @($meta.handshake.messageShapes)) {
    $shapeByName[[string]$shape.name] = $shape
}

Check-SetEqual -Expected @($expectedShapes.Keys) -Actual @($shapeByName.Keys) -Context "Handshake message class set" -ExpectedLabel "frozen handshake classes" -ActualLabel "Engine.Protocol handshake classes"
foreach ($name in $expectedShapes.Keys) {
    if (-not $shapeByName.ContainsKey($name)) {
        continue
    }

    $shape = $shapeByName[$name]
    if ([string]$shape.baseType -cne 'HandshakeMessage') {
        Add-Failure ("Handshake message {0} must derive from HandshakeMessage (actual base '{1}')." -f $name, $shape.baseType)
    }

    if ($shape.hasMessagePackObject) {
        Add-Failure ("Handshake message {0} must not be a [MessagePackObject] DTO." -f $name)
    }

    if ([string]$shape.kind -cne [string]$expectedShapes[$name].Kind) {
        Add-Failure ("Handshake message {0} Kind mismatch: expected '{1}', actual '{2}'." -f $name, $expectedShapes[$name].Kind, $shape.kind)
    }

    $actualProperties = @($shape.properties | ForEach-Object { "{0}|{1}" -f $_.name, $_.type })
    Check-SetEqual -Expected @($expectedShapes[$name].Properties) -Actual $actualProperties -Context ("Handshake message {0} property shape" -f $name) -ExpectedLabel "frozen simple-key shape" -ActualLabel "C# properties"
}

$handshakeTypesInDtos = @($meta.handshake.inDtoTypes)
if ($handshakeTypesInDtos.Count -gt 0) {
    Add-Failure ("Handshake types found in [MessagePackObject] DTO list: {0}" -f ($handshakeTypesInDtos -join ', '))
}

$handshakeTypesInRegistry = @($meta.handshake.inRegisteredTypes)
if ($handshakeTypesInRegistry.Count -gt 0) {
    Add-Failure ("Handshake types found in ProtocolPacketCodec registry: {0}" -f ($handshakeTypesInRegistry -join ', '))
}

$handshakeTypesInManifest = @($meta.handshake.inManifestDtos)
if ($handshakeTypesInManifest.Count -gt 0) {
    Add-Failure ("Handshake types found in schema manifest DTO list: {0}" -f ($handshakeTypesInManifest -join ', '))
}

$expectedExceptionProperties = @(
    'Code|string',
    'ServerVersion|string?',
    'Rejection|HandshakeRejected?',
    'ExpectedProtocolRevision|int?',
    'ReceivedProtocolRevision|int?',
    'ExpectedSchemaFingerprint|string?',
    'ReceivedSchemaFingerprint|string?'
)
$exceptionContract = $meta.handshake.exception
if ([string]$exceptionContract.baseType -cne 'System.Exception') {
    Add-Failure ("ProtocolHandshakeException must derive from System.Exception (actual '{0}')." -f $exceptionContract.baseType)
}

$actualExceptionProperties = @($exceptionContract.properties | ForEach-Object { "{0}|{1}" -f $_.name, $_.type })
Check-SetEqual -Expected $expectedExceptionProperties -Actual $actualExceptionProperties -Context "ProtocolHandshakeException contract" -ExpectedLabel "frozen exception contract" -ActualLabel "C# properties"

$expectedCodecMethods = @(
    'Decode|HandshakeDecodeResult|byte[]',
    'Encode|byte[]|HandshakeMessage'
)
$actualCodecMethods = @($meta.handshake.codecMethods | ForEach-Object { "{0}|{1}|{2}" -f $_.name, $_.returnType, (@($_.parameters) -join ',') })
foreach ($method in $expectedCodecMethods) {
    if ($actualCodecMethods -cnotcontains $method) {
        Add-Failure ("HandshakeCodec is missing frozen method/signature '{0}'." -f $method)
    }
}

$expectedDecodeStatus = @(
    'Success|0',
    'HandshakeRequired|1',
    'Malformed|2',
    'TooLarge|3',
    'UnsupportedBootstrapVersion|4'
)
$actualDecodeStatus = @($meta.handshake.decodeStatusValues | ForEach-Object { "{0}|{1}" -f $_.name, $_.value })
if (($actualDecodeStatus -join ',') -cne ($expectedDecodeStatus -join ',')) {
    Add-Failure ("HandshakeDecodeStatus values changed: expected [{0}], actual [{1}]." -f ($expectedDecodeStatus -join ', '), ($actualDecodeStatus -join ', '))
}

# ---------------------------------------------------------------------------
# Protocol guide structure and protocol-specific checks
# ---------------------------------------------------------------------------
$protocolGuidePath = Join-Path $Root "docs/protocol-guide.md"
if (-not (Test-Path -Path $protocolGuidePath -PathType Leaf)) {
    Add-Failure "Missing docs/protocol-guide.md."
}
else {
    $guideLines = Read-DocLines -Path $protocolGuidePath
    $guideText = Read-TextFile -Path $protocolGuidePath

    # Section 20: complete DTO catalog
    $section20 = @(Get-SectionLines -Lines $guideLines -StartPattern '^## 20\. ' -EndPattern '^## 21\. ')
    if ($section20.Count -eq 0) {
        Add-Failure "docs/protocol-guide.md is missing Section 20 (Complete Message & Type Catalog)."
    }
    else {
        $catalog = [System.Collections.Generic.Dictionary[string, object]]::new([System.StringComparer]::Ordinal)
        foreach ($block in @(Get-SubsectionBlocks -Lines $section20)) {
            $name = [string]$block.Name
            if ($catalog.ContainsKey($name)) {
                Add-Failure ("DTO catalog lists '{0}' more than once." -f $name)
                continue
            }

            $description = ''
            $firstContent = -1
            for ($i = 0; $i -lt $block.Lines.Count; $i++) {
                if ($block.Lines[$i].Trim().Length -gt 0) {
                    $firstContent = $i
                    break
                }
            }

            if ($firstContent -ge 0) {
                $candidate = $block.Lines[$firstContent].Trim()
                if (-not $candidate.StartsWith('|') -and -not $candidate.StartsWith('#')) {
                    $description = $candidate
                }
            }

            $fields = [System.Collections.Generic.List[object]]::new()
            foreach ($line in $block.Lines) {
                if (-not $line.TrimStart().StartsWith('|')) {
                    continue
                }

                $cells = @(Split-MarkdownRow -Line $line)
                if ($cells.Count -eq 0) {
                    continue
                }

                $first = $cells[0].Trim()
                if ($first -ceq 'Key') {
                    continue
                }

                if ($first -match '^:?-{2,}:?$') {
                    continue
                }

                if ($cells.Count -ne 4) {
                    Add-Failure ("DTO catalog entry '{0}' has a table row with {1} columns (expected 4): {2}" -f $name, $cells.Count, (Format-Excerpt -Value $line))
                    continue
                }

                if ($first -notmatch '^(\d+)$') {
                    Add-Failure ("DTO catalog entry '{0}' has non-integer key cell '{1}'." -f $name, $first)
                    continue
                }

                $fieldMatch = [regex]::Match($cells[1], '^`([^`]+)`$')
                $typeMatch = [regex]::Match($cells[2], '^`([^`]+)`$')
                if (-not $fieldMatch.Success) {
                    Add-Failure ("DTO catalog entry '{0}' key {1} has malformed field cell '{2}'." -f $name, $first, $cells[1])
                    continue
                }

                if (-not $typeMatch.Success) {
                    Add-Failure ("DTO catalog entry '{0}' key {1} has malformed type cell '{2}'." -f $name, $first, $cells[2])
                    continue
                }

                $fields.Add([pscustomobject]@{
                    Key         = [int]$first
                    Field       = $fieldMatch.Groups[1].Value
                    Type        = $typeMatch.Groups[1].Value
                    Description = $cells[3]
                })
            }

            $catalog[$name] = [pscustomobject]@{
                Name        = $name
                Description = $description
                Fields      = $fields.ToArray()
            }
        }

        $expectedCatalogNames = @($meta.dtos | Where-Object { $_.name -cne 'WireMessage' } | ForEach-Object { [string]$_.name })
        Check-SetEqual -Expected $expectedCatalogNames -Actual @($catalog.Keys) -Context "DTO catalog completeness (Section 20)" -ExpectedLabel "Engine.Protocol [MessagePackObject] DTOs except WireMessage" -ActualLabel "protocol guide catalog"

        foreach ($dto in @($meta.dtos)) {
            $name = [string]$dto.name
            if ($name -ceq 'WireMessage') {
                continue
            }

            if (-not $catalog.ContainsKey($name)) {
                continue
            }

            $entry = $catalog[$name]
            $sourceDescription = Normalize-Description -Value ([string]$dto.description)
            $guideDescription = Normalize-Description -Value ([string]$entry.Description)
            if ($guideDescription -cne $sourceDescription) {
                Add-Failure ("DTO catalog '{0}' description mismatch: expected source summary '{1}', actual '{2}'." -f $name, (Format-Excerpt -Value $sourceDescription), (Format-Excerpt -Value $guideDescription))
            }

            $sourceMembers = [System.Collections.Generic.Dictionary[int, object]]::new()
            foreach ($member in @($dto.members)) {
                if ($null -eq $member.key) {
                    Add-Failure ("DTO '{0}' member '{1}' uses a non-integer [Key] (keyString '{2}'); catalog verification expects integer keys." -f $name, $member.name, $member.keyString)
                    continue
                }

                $key = [int]$member.key
                if ($sourceMembers.ContainsKey($key)) {
                    Add-Failure ("DTO '{0}' has duplicate [Key({1})] in Engine.Protocol." -f $name, $key)
                }
                else {
                    $sourceMembers[$key] = $member
                }
            }

            $guideMembers = [System.Collections.Generic.Dictionary[int, object]]::new()
            foreach ($field in @($entry.Fields)) {
                if ($guideMembers.ContainsKey([int]$field.Key)) {
                    Add-Failure ("DTO catalog '{0}' lists key {1} more than once." -f $name, $field.Key)
                }
                else {
                    $guideMembers[[int]$field.Key] = $field
                }
            }

            foreach ($key in @($sourceMembers.Keys | Sort-Object)) {
                $member = $sourceMembers[$key]
                if (-not $guideMembers.ContainsKey($key)) {
                    Add-Failure ("DTO catalog '{0}' is missing key {1} `{2}` (`{3}`)." -f $name, $key, $member.name, $member.type)
                    continue
                }

                $guideMember = $guideMembers[$key]
                if ([string]$guideMember.Field -cne [string]$member.name) {
                    Add-Failure ("DTO catalog '{0}' key {1} field name mismatch: expected '{2}', actual '{3}'." -f $name, $key, $member.name, $guideMember.Field)
                }

                if ([string]$guideMember.Type -cne [string]$member.type) {
                    Add-Failure ("DTO catalog '{0}' key {1} (`{2}`) type mismatch: expected '{3}', actual '{4}'." -f $name, $key, $member.name, $member.type, $guideMember.Type)
                }

                $memberSourceDescription = Normalize-Description -Value ([string]$member.description)
                $memberGuideDescription = Normalize-Description -Value ([string]$guideMember.Description)
                if ($memberGuideDescription -cne $memberSourceDescription) {
                    Add-Failure ("DTO catalog '{0}' key {1} (`{2}`) description mismatch: expected source summary '{3}', actual '{4}'." -f $name, $key, $member.name, (Format-Excerpt -Value $memberSourceDescription), (Format-Excerpt -Value $memberGuideDescription))
                }
            }

            foreach ($key in @($guideMembers.Keys | Sort-Object)) {
                if (-not $sourceMembers.ContainsKey($key)) {
                    $extra = $guideMembers[$key]
                    Add-Failure ("DTO catalog '{0}' lists key {1} `{2}` (`{3}`) which is not defined in Engine.Protocol." -f $name, $key, $extra.Field, $extra.Type)
                }
            }
        }

        # WireMessage is intentionally excluded from the catalog but documented in Section 2.3.
        if ($catalog.ContainsKey('WireMessage')) {
            Add-Failure "DTO catalog Section 20 must not list WireMessage; WireMessage is documented in Section 2.3."
        }

        $section23 = @(Get-SectionLines -Lines $guideLines -StartPattern '^### 2\.3 ' -EndPattern '^### 2\.4 ')
        if ($section23.Count -eq 0) {
            Add-Failure "docs/protocol-guide.md is missing Section 2.3 (WireMessage envelope)."
        }
        elseif ($dtoByName.ContainsKey('WireMessage')) {
            $wireMembers = @($dtoByName['WireMessage'].members | Sort-Object { $_.key })
            $wireRows = [System.Collections.Generic.Dictionary[int, object]]::new()
            foreach ($line in $section23) {
                if (-not $line.TrimStart().StartsWith('|')) {
                    continue
                }

                $cells = @(Split-MarkdownRow -Line $line)
                if ($cells.Count -ne 4 -or $cells[0] -cnotmatch '^(\d+)$') {
                    continue
                }

                $fieldMatch = [regex]::Match($cells[1], '^`([^`]+)`$')
                if ($fieldMatch.Success) {
                    $wireRows[[int]$cells[0]] = $fieldMatch.Groups[1].Value
                }
            }

            $expectedWireRows = @($wireMembers | ForEach-Object { "{0}|{1}" -f $_.key, $_.name })
            $actualWireRows = @($wireRows.Keys | Sort-Object | ForEach-Object { "{0}|{1}" -f $_, $wireRows[$_] })
            if (($actualWireRows -join ',') -cne ($expectedWireRows -join ',')) {
                Add-Failure ("WireMessage Section 2.3 envelope table mismatch: expected [{0}], actual [{1}]." -f ($expectedWireRows -join ', '), ($actualWireRows -join ', '))
            }
        }
    }

    # Section 19.1 wire-enum contracts against Engine.Core/Engine.Server/ProtocolWireEnums
    foreach ($wireEnum in @($meta.wireEnums)) {
        if (-not [bool]$wireEnum.matches) {
            $contractText = (@($wireEnum.contractValues) | ForEach-Object { "{0}={1}" -f $_.name, $_.value }) -join ', '
            $sourceText = if ($null -eq $wireEnum.sourceValues) {
                '<missing source enum>'
            }
            else {
                (@($wireEnum.sourceValues) | ForEach-Object { "{0}={1}" -f $_.name, $_.value }) -join ', '
            }
            Add-Failure ("ProtocolWireEnums contract '{0}' does not match source enum '{1}': contract [{2}], source [{3}]." -f $wireEnum.name, $wireEnum.sourceEnum, $contractText, $sourceText)
        }

        if ($null -eq $wireEnum.sourceEnum) {
            Add-Failure ("ProtocolWireEnums contract '{0}' has no source enum mapping in the verification helper." -f $wireEnum.name)
        }
    }

    $section191 = @(Get-SectionLines -Lines $guideLines -StartPattern '^### 19\.1 ' -EndPattern '^### 19\.2 ')
    if ($section191.Count -eq 0) {
        Add-Failure "docs/protocol-guide.md is missing Section 19.1 (Core/gameplay wire enums)."
    }
    else {
        $guideWireEnums = [System.Collections.Generic.Dictionary[string, object]]::new([System.StringComparer]::Ordinal)
        foreach ($block in @(Get-SubsectionBlocks -Lines $section191)) {
            $heading = [string]$block.Name
            if ($heading -ceq 'DurationType (Domain)') {
                $heading = 'DurationType'
            }

            if ($guideWireEnums.ContainsKey($heading)) {
                Add-Failure ("Section 19.1 lists enum '{0}' more than once." -f $heading)
                continue
            }

            $values = [System.Collections.Generic.List[string]]::new()
            foreach ($line in $block.Lines) {
                $match = [regex]::Match($line, '^\|\s*(-?\d+)\s*\|\s*`([^`]+)`\s*\|')
                if ($match.Success) {
                    $values.Add(("{0}|{1}" -f $match.Groups[1].Value, $match.Groups[2].Value))
                }
            }

            $guideWireEnums[$heading] = $values.ToArray()
        }

        $contractNames = @($meta.wireEnums | ForEach-Object { [string]$_.name })
        Check-SetEqual -Expected $contractNames -Actual @($guideWireEnums.Keys) -Context "Section 19.1 wire-enum table coverage" -ExpectedLabel "ProtocolWireEnums contracts" -ActualLabel "protocol guide 19.1 enum headings"
        foreach ($wireEnum in @($meta.wireEnums)) {
            $name = [string]$wireEnum.name
            if (-not $guideWireEnums.ContainsKey($name)) {
                continue
            }

            $expectedValues = @($wireEnum.contractValues | ForEach-Object { "{0}|{1}" -f $_.value, $_.name })
            $actualValues = @($guideWireEnums[$name])
            if (($actualValues -join ',') -cne ($expectedValues -join ',')) {
                Add-Failure ("Section 19.1 enum '{0}' values mismatch: expected [{1}], actual [{2}]." -f $name, ($expectedValues -join ', '), ($actualValues -join ', '))
            }
        }
    }

    # Section 19.3 protocol-declared enums
    $nonHandshakeEnums = @($meta.protocolEnums | Where-Object { -not $_.isHandshake })
    $section193 = @(Get-SectionLines -Lines $guideLines -StartPattern '^### 19\.3 ' -EndPattern '^### 19\.4 ')
    if ($section193.Count -eq 0) {
        Add-Failure "docs/protocol-guide.md is missing Section 19.3 (Protocol-declared enums)."
    }
    else {
        $guideProtocolEnums = [System.Collections.Generic.Dictionary[string, object]]::new([System.StringComparer]::Ordinal)
        foreach ($block in @(Get-SubsectionBlocks -Lines $section193)) {
            $heading = [string]$block.Name
            if ($guideProtocolEnums.ContainsKey($heading)) {
                Add-Failure ("Section 19.3 lists enum '{0}' more than once." -f $heading)
                continue
            }

            $values = [System.Collections.Generic.List[string]]::new()
            foreach ($line in $block.Lines) {
                $match = [regex]::Match($line, '^\|\s*(-?\d+)\s*\|\s*`([^`]+)`\s*\|')
                if ($match.Success) {
                    $values.Add(("{0}|{1}" -f $match.Groups[1].Value, $match.Groups[2].Value))
                }
            }

            $guideProtocolEnums[$heading] = $values.ToArray()
        }

        $enumNames = @($nonHandshakeEnums | ForEach-Object { [string]$_.name })
        Check-SetEqual -Expected $enumNames -Actual @($guideProtocolEnums.Keys) -Context "Section 19.3 protocol-declared enum coverage" -ExpectedLabel "Engine.Protocol public enums (excluding handshake enum)" -ActualLabel "protocol guide 19.3 enum headings"
        foreach ($enumType in $nonHandshakeEnums) {
            $name = [string]$enumType.name
            if (-not $guideProtocolEnums.ContainsKey($name)) {
                continue
            }

            $expectedValues = @($enumType.values | ForEach-Object { "{0}|{1}" -f $_.value, $_.name })
            $actualValues = @($guideProtocolEnums[$name])
            if (($actualValues -join ',') -cne ($expectedValues -join ',')) {
                Add-Failure ("Section 19.3 enum '{0}' values mismatch: expected [{1}], actual [{2}]." -f $name, ($expectedValues -join ', '), ($actualValues -join ', '))
            }
        }
    }

    # Section 18: Request/response matrix vs GameServerRuntime dispatch switch
    $runtimePath = Join-Path $Root "Engine.Server/GameServerRuntime.cs"
    if (-not (Test-Path -Path $runtimePath -PathType Leaf)) {
        Add-Failure "Missing Engine.Server/GameServerRuntime.cs (needed for dispatch matrix verification)."
    }
    else {
        $runtimeText = (Read-TextFile -Path $runtimePath).Replace("`r`n", "`n")
        $handleStart = $runtimeText.IndexOf('public async Task<object?> HandleAsync(', [System.StringComparison]::Ordinal)
        if ($handleStart -lt 0) {
            $handleStart = $runtimeText.IndexOf('public async Task<object?> HandleAsync', [System.StringComparison]::Ordinal)
        }

        if ($handleStart -lt 0) {
            Add-Failure "Could not locate GameServerRuntime.HandleAsync in Engine.Server/GameServerRuntime.cs."
        }
        else {
            $switchStart = $runtimeText.IndexOf('var response = message switch', $handleStart, [System.StringComparison]::Ordinal)
            $switchEnd = if ($switchStart -ge 0) { $runtimeText.IndexOf("`n        };", $switchStart, [System.StringComparison]::Ordinal) } else { -1 }
            if ($switchStart -lt 0 -or $switchEnd -lt 0) {
                Add-Failure "Could not locate the GameServerRuntime.HandleAsync dispatch switch."
            }
            else {
                $switchBlock = $runtimeText.Substring($switchStart, $switchEnd - $switchStart)
                $dispatched = [System.Collections.Generic.List[string]]::new()
                $dispatchedSet = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
                foreach ($match in [regex]::Matches($switchBlock, '(?m)^\s*([A-Za-z_]\w*)\s+[A-Za-z_]\w*\s*=>')) {
                    $typeName = $match.Groups[1].Value
                    if ($dispatchedSet.Add($typeName)) {
                        $dispatched.Add($typeName)
                    }
                }

                if ($dispatched.Count -eq 0) {
                    Add-Failure "No dispatched request types parsed from GameServerRuntime.HandleAsync switch."
                }

                foreach ($typeName in $dispatched) {
                    if (-not $dtoByName.ContainsKey($typeName)) {
                        Add-Failure ("GameServerRuntime dispatches unknown non-DTO type '{0}'." -f $typeName)
                    }
                }

                $section18 = @(Get-SectionLines -Lines $guideLines -StartPattern '^## 18\. ' -EndPattern '^## 19\. ')
                if ($section18.Count -eq 0) {
                    Add-Failure "docs/protocol-guide.md is missing Section 18 (Complete Request/Response Matrix)."
                }
                else {
                    $matrix = [System.Collections.Generic.Dictionary[string, object]]::new([System.StringComparer]::Ordinal)
                    foreach ($line in $section18) {
                        if (-not $line.TrimStart().StartsWith('|')) {
                            continue
                        }

                        $cells = @(Split-MarkdownRow -Line $line)
                        if ($cells.Count -eq 0) {
                            continue
                        }

                        if ($cells[0] -ceq 'Request') {
                            continue
                        }

                        if ($cells[0] -match '^:?-{2,}:?$') {
                            continue
                        }

                        if ($cells.Count -ne 3) {
                            Add-Failure ("Request/response matrix row has {0} columns (expected 3): {1}" -f $cells.Count, (Format-Excerpt -Value $line))
                            continue
                        }

                        $requestMatch = [regex]::Match($cells[0], '^`([^`]+)`(.*)$')
                        if (-not $requestMatch.Success) {
                            Add-Failure ("Request/response matrix has malformed request cell '{0}'." -f $cells[0])
                            continue
                        }

                        $requestName = $requestMatch.Groups[1].Value
                        if ($matrix.ContainsKey($requestName)) {
                            Add-Failure ("Request/response matrix lists '{0}' more than once." -f $requestName)
                            continue
                        }

                        $unwired = $requestMatch.Groups[2].Value -match '\(defined,\s*unwired\)'
                        $matrix[$requestName] = [pscustomobject]@{
                            Name    = $requestName
                            Unwired = $unwired
                            Success = $cells[1]
                            Failure = $cells[2]
                        }
                    }

                    $matrixNames = @($matrix.Keys)
                    $unwiredFromMatrix = @($matrix.Values | Where-Object { $_.Unwired } | ForEach-Object { [string]$_.Name })
                    $matrixUnwiredSet = [System.Collections.Generic.HashSet[string]]::new([string[]]$unwiredFromMatrix, [System.StringComparer]::Ordinal)
                    $dispatchedSetLookup = [System.Collections.Generic.HashSet[string]]::new([string[]]$dispatched, [System.StringComparer]::Ordinal)

                    foreach ($typeName in $dispatched) {
                        if (-not $matrix.ContainsKey($typeName)) {
                            Add-Failure ("Request/response matrix is missing dispatched request '{0}'." -f $typeName)
                        }
                        elseif ($matrix[$typeName].Unwired) {
                            Add-Failure ("Request/response matrix marks dispatched request '{0}' as defined/unwired." -f $typeName)
                        }
                    }

                    foreach ($rowName in $matrixNames) {
                        if (-not $dtoByName.ContainsKey($rowName)) {
                            Add-Failure ("Request/response matrix lists '{0}', which is not an Engine.Protocol DTO." -f $rowName)
                        }

                        if (-not $dispatchedSetLookup.Contains($rowName) -and -not $matrixUnwiredSet.Contains($rowName)) {
                            Add-Failure ("Request/response matrix row '{0}' is not dispatched and is not marked '(defined, unwired)'." -f $rowName)
                        }

                        if ($dispatchedSetLookup.Contains($rowName) -and $matrixUnwiredSet.Contains($rowName)) {
                            Add-Failure ("Request/response matrix row '{0}' is both dispatched and marked '(defined, unwired)'." -f $rowName)
                        }

                        $row = $matrix[$rowName]
                        foreach ($cell in @([string]$row.Success, [string]$row.Failure)) {
                            foreach ($tokenMatch in [regex]::Matches($cell, '`([^`]+)`')) {
                                foreach ($typeMatch in [regex]::Matches($tokenMatch.Groups[1].Value, '\b[A-Z][A-Za-z0-9]+(?:Response|Event|Message)\b')) {
                                    $referencedType = $typeMatch.Value
                                    if (-not $dtoByName.ContainsKey($referencedType)) {
                                        Add-Failure ("Request/response matrix row '{0}' references unknown protocol DTO '{1}'." -f $rowName, $referencedType)
                                    }
                                }
                            }
                        }
                    }

                    $requestDtos = @($meta.dtos | Where-Object { $_.name -cmatch 'Request$' } | ForEach-Object { [string]$_.name })
                    $definedUnwiredRequests = @($requestDtos | Where-Object { -not $dispatchedSetLookup.Contains($_) })
                    Check-SetEqual -Expected $definedUnwiredRequests -Actual $unwiredFromMatrix -Context "Request/response matrix defined-but-unwired request coverage" -ExpectedLabel "Request DTOs not dispatched by HandleAsync" -ActualLabel "rows marked '(defined, unwired)'"
                    foreach ($requestName in $definedUnwiredRequests) {
                        if (-not $matrix.ContainsKey($requestName)) {
                            Add-Failure ("Request/response matrix is missing defined-but-unwired request '{0}'." -f $requestName)
                        }
                    }

                    $countMatch = [regex]::Match($guideText, 'All\s+(\d+)\s+request DTOs currently dispatched')
                    if (-not $countMatch.Success) {
                        Add-Failure "Section 18 intro is missing the 'All N request DTOs currently dispatched' count sentence."
                    }
                    elseif ([int]$countMatch.Groups[1].Value -ne $dispatched.Count) {
                        Add-Failure ("Section 18 intro says {0} dispatched request DTOs, but GameServerRuntime.HandleAsync dispatches {1}." -f $countMatch.Groups[1].Value, $dispatched.Count)
                    }

                    $expectedMatrixCount = $dispatched.Count + $unwiredFromMatrix.Count
                    if ($matrix.Count -ne $expectedMatrixCount) {
                        Add-Failure ("Request/response matrix has {0} rows; expected {1} dispatched + {2} defined-unwired = {3}." -f $matrix.Count, $dispatched.Count, $unwiredFromMatrix.Count, $expectedMatrixCount)
                    }
                }
            }
        }
    }

    # Handshake documentation checks (Section 2.2, 17.4, and exclusions)
    $section22 = @(Get-SectionLines -Lines $guideLines -StartPattern '^### 2\.2 ' -EndPattern '^### 2\.3 ')
    $section174 = @(Get-SectionLines -Lines $guideLines -StartPattern '^### 17\.4 ' -EndPattern '^## 18\. ')
    $section20Intro = @(Get-SectionLines -Lines $guideLines -StartPattern '^## 20\. ' -EndPattern '^### 20\.1 ')
    if ($section22.Count -eq 0) {
        Add-Failure "docs/protocol-guide.md is missing Section 2.2 (Protocol Version Handshake)."
    }
    else {
        $section22Text = $section22 -join "`n"
        $coreKeys = [System.Collections.Generic.Dictionary[string, string[]]]::new([System.StringComparer]::Ordinal)
        $helloHeading = -1
        for ($i = 0; $i -lt $section22.Count; $i++) {
            if ($section22[$i] -cmatch '^#### `hello`') {
                $helloHeading = $i
                break
            }
        }

        $coreLines = if ($helloHeading -gt 0) { @($section22[0..($helloHeading - 1)]) } else { @() }
        foreach ($row in @(Get-TableRowsSimple -Lines $coreLines)) {
            $cells = @(Split-MarkdownRow -Line $row)
            if ($cells.Count -ne 3) {
                Add-Failure ("Section 2.2 core handshake table row has {0} columns (expected 3): {1}" -f $cells.Count, (Format-Excerpt -Value $row))
                continue
            }

            $keyMatch = [regex]::Match($cells[0], '^`([^`]+)`$')
            if ($keyMatch.Success) {
                $coreKeys[$keyMatch.Groups[1].Value] = $cells
            }
        }

        Check-SetEqual -Expected @('magic', 'bootstrap', 'kind') -Actual @($coreKeys.Keys) -Context "Section 2.2 core handshake key table" -ExpectedLabel "frozen core keys" -ActualLabel "documented core keys"
        if ($coreKeys.ContainsKey('magic') -and $coreKeys['magic'][2] -cnotmatch '3drpg\.handshake') {
            Add-Failure "Section 2.2 core table does not document magic '3drpg.handshake'."
        }

        if ($coreKeys.ContainsKey('bootstrap') -and $coreKeys['bootstrap'][2] -cnotmatch '\b1\b') {
            Add-Failure "Section 2.2 core table does not document bootstrap version 1."
        }

        if ($coreKeys.ContainsKey('kind') -and ($coreKeys['kind'][2] -cnotmatch 'hello' -or $coreKeys['kind'][2] -cnotmatch 'welcome' -or $coreKeys['kind'][2] -cnotmatch 'rejected')) {
            Add-Failure "Section 2.2 core table does not document hello/welcome/rejected kinds."
        }

        $expectedHelloKeys = @('magic', 'bootstrap', 'kind', 'protocolRevision', 'schemaFingerprint', 'clientKind', 'clientName', 'clientVersion', 'capabilities')
        $expectedWelcomeKeys = @('magic', 'bootstrap', 'kind', 'protocolRevision', 'schemaFingerprint', 'serverVersion', 'capabilities', 'limits')
        $expectedRejectedKeys = @('magic', 'bootstrap', 'kind', 'code', 'message', 'serverVersion', 'expectedProtocolRevision', 'receivedProtocolRevision', 'expectedSchemaFingerprint', 'receivedSchemaFingerprint')

        $helloLines = @(Get-BlockAfterHeading -Lines $section22 -HeadingPattern '^#### `hello`')
        $welcomeLines = @(Get-BlockAfterHeading -Lines $section22 -HeadingPattern '^#### `welcome`')
        $rejectedLines = @(Get-BlockAfterHeading -Lines $section22 -HeadingPattern '^#### `rejected`')

        $helloTable = Get-HandshakeKeyTable -Lines $helloLines -SectionName 'hello'
        $welcomeTable = Get-HandshakeKeyTable -Lines $welcomeLines -SectionName 'welcome'
        $rejectedTable = Get-HandshakeKeyTable -Lines $rejectedLines -SectionName 'rejected'

        Check-SetEqual -Expected $expectedHelloKeys -Actual @($helloTable.Keys) -Context "Section 2.2 hello table keys" -ExpectedLabel "frozen hello schema" -ActualLabel "documented hello keys"
        Check-SetEqual -Expected $expectedWelcomeKeys -Actual @($welcomeTable.Keys) -Context "Section 2.2 welcome table keys" -ExpectedLabel "frozen welcome schema" -ActualLabel "documented welcome keys"
        Check-SetEqual -Expected $expectedRejectedKeys -Actual @($rejectedTable.Keys) -Context "Section 2.2 rejected table keys" -ExpectedLabel "frozen rejected schema" -ActualLabel "documented rejected keys"

        $section22RejectionCodes = [System.Collections.Generic.List[string]]::new()
        foreach ($line in @($rejectedLines)) {
            if ($line -notmatch '^\s*\|') {
                continue
            }

            $cells = @(Split-MarkdownRow -Line $line)
            if ($cells.Count -ne 3) {
                continue
            }

            $codeMatch = [regex]::Match($cells[0], '^`([^`]+)`$')
            if ($codeMatch.Success) {
                $section22RejectionCodes.Add($codeMatch.Groups[1].Value)
            }
        }

        Check-SetEqual -Expected $expectedServerCodeValues -Actual $section22RejectionCodes.ToArray() -Context "Section 2.2 rejection-code table" -ExpectedLabel "server rejection error codes" -ActualLabel "documented rejection codes in Section 2.2"

        foreach ($key in $expectedHelloKeys) {
            if ($helloTable.ContainsKey($key)) {
                $expectedRequired = if ($key -eq 'capabilities') { 'No' } else { 'Yes' }
                if ($helloTable[$key][2] -cne $expectedRequired) {
                    Add-Failure ("Section 2.2 hello.{0} Required column is '{1}' (expected '{2}')." -f $key, $helloTable[$key][2], $expectedRequired)
                }
            }
        }

        foreach ($key in $expectedWelcomeKeys) {
            if ($welcomeTable.ContainsKey($key)) {
                $expectedRequired = if ($key -in @('capabilities', 'limits')) { 'No' } else { 'Yes' }
                if ($welcomeTable[$key][2] -cne $expectedRequired) {
                    Add-Failure ("Section 2.2 welcome.{0} Required column is '{1}' (expected '{2}')." -f $key, $welcomeTable[$key][2], $expectedRequired)
                }
            }
        }

        foreach ($key in $expectedRejectedKeys) {
            if ($rejectedTable.ContainsKey($key)) {
                if ($key -in @('expectedProtocolRevision', 'receivedProtocolRevision', 'expectedSchemaFingerprint', 'receivedSchemaFingerprint')) {
                    if ($rejectedTable[$key][2] -cnotmatch '^Written \(parser accepts absent/nil\)$') {
                        Add-Failure ("Section 2.2 rejected.{0} presence column is '{1}' (expected 'Written (parser accepts absent/nil)')." -f $key, $rejectedTable[$key][2])
                    }
                }
                elseif ($rejectedTable[$key][2] -cne 'Yes') {
                    Add-Failure ("Section 2.2 rejected.{0} Required column is '{1}' (expected 'Yes')." -f $key, $rejectedTable[$key][2])
                }
            }
        }

        $constants = $meta.handshake.constants
        $boundChecks = @(
            @{ TableName = 'hello'; Table = $helloTable; Key = 'clientKind'; Token = [string]$constants.maxClientKindLength },
            @{ TableName = 'hello'; Table = $helloTable; Key = 'clientName'; Token = [string]$constants.maxClientNameLength },
            @{ TableName = 'hello'; Table = $helloTable; Key = 'clientVersion'; Token = [string]$constants.maxClientVersionLength },
            @{ TableName = 'hello'; Table = $helloTable; Key = 'capabilities'; Token = [string]$constants.maxCapabilityTokenLength },
            @{ TableName = 'hello'; Table = $helloTable; Key = 'capabilities'; Token = [string]$constants.maxCapabilityValueLength },
            @{ TableName = 'hello'; Table = $helloTable; Key = 'capabilities'; Token = [string]$constants.maxCapabilityEntries },
            @{ TableName = 'welcome'; Table = $welcomeTable; Key = 'serverVersion'; Token = [string]$constants.maxServerVersionLength },
            @{ TableName = 'welcome'; Table = $welcomeTable; Key = 'capabilities'; Token = [string]$constants.maxCapabilityEntries },
            @{ TableName = 'welcome'; Table = $welcomeTable; Key = 'limits'; Token = [string]$constants.maxCapabilityTokenLength },
            @{ TableName = 'welcome'; Table = $welcomeTable; Key = 'limits'; Token = [string]$constants.maxLimitEntries },
            @{ TableName = 'welcome'; Table = $welcomeTable; Key = 'limits'; Token = [string]$constants.maxFrameBytesLimitKey },
            @{ TableName = 'rejected'; Table = $rejectedTable; Key = 'code'; Token = [string]$constants.maxErrorCodeLength },
            @{ TableName = 'rejected'; Table = $rejectedTable; Key = 'message'; Token = [string]$constants.maxRejectionMessageLength }
        )
        foreach ($check in $boundChecks) {
            $table = $check.Table
            $key = $check.Key
            if ($table.ContainsKey($key) -and $table[$key][3] -notmatch [regex]::Escape($check.Token)) {
                Add-Failure ("Section 2.2 {0}.{1} documentation does not mention handshake bound '{2}'." -f $check.TableName, $key, $check.Token)
            }
        }

        $maxFrameDisplay = ([int]$constants.maxFrameBytes).ToString('N0', [System.Globalization.CultureInfo]::InvariantCulture)
        if ($section22Text -notmatch [regex]::Escape($maxFrameDisplay) -or $section22Text -notmatch '64 KiB') {
            Add-Failure ("Section 2.2 does not document the 64 KiB handshake cap ({0} bytes)." -f $maxFrameDisplay)
        }

        $timeoutSeconds = [string]$constants.defaultTimeoutSeconds
        if ($section22Text -notmatch ('\b' + [regex]::Escape($timeoutSeconds) + '\b\s*(seconds|s)\b')) {
            Add-Failure ("Section 2.2 does not document the default handshake timeout of {0} seconds." -f $timeoutSeconds)
        }

        if ($section22Text -notmatch 'excluded from the Section 20 catalog' -or $section22Text -notmatch 'not `\[MessagePackObject\]` DTOs') {
            Add-Failure "Section 2.2 must document that handshake messages are not [MessagePackObject] DTOs and are excluded from the Section 20 catalog."
        }

        if (($section20Intro -join "`n") -notmatch '(?i)handshake.*intentionally \*\*not\*\* `\[MessagePackObject\]` DTOs.*not in this catalog') {
            Add-Failure "Section 20 intro must document that frozen handshake messages are intentionally not [MessagePackObject] DTOs or catalog entries."
        }

        if ($section22Text -notmatch '"protocolRevision"\s*:\s*' + $revision + '\b' -or $section22Text -notmatch '"schemaFingerprint"\s*:\s*"' + [regex]::Escape($fingerprint) + '"') {
            Add-Failure "Section 2.2 example hello map does not match the current ProtocolRevision/SchemaFingerprint values."
        }

        if ($section22Text -notmatch ('starting at \*\*' + $revision + '\*\*')) {
            Add-Failure ("Section 2.2 version identity bullet does not document starting ProtocolRevision {0}." -f $revision)
        }

        if ($section22Text -notmatch ('Current value: `' + [regex]::Escape($fingerprint) + '`')) {
            Add-Failure "Section 2.2 does not document the current SchemaFingerprint value."
        }

        foreach ($propertyName in @('Code', 'ServerVersion', 'Rejection')) {
            if ($section22Text -notmatch ('`' + [regex]::Escape($propertyName) + '`')) {
                Add-Failure ("Section 2.2 client behavior does not document ProtocolHandshakeException.{0}." -f $propertyName)
            }
        }

        if ($section174.Count -eq 0) {
            Add-Failure "docs/protocol-guide.md is missing Section 17.4 (Handshake rejection codes)."
        }
        else {
            $section174Text = $section174 -join "`n"
            $documentedCodes = [System.Collections.Generic.List[string]]::new()
            foreach ($row in @(Get-TableRowsSimple -Lines $section174)) {
                $cells = @(Split-MarkdownRow -Line $row)
                if ($cells.Count -ne 3) {
                    Add-Failure ("Section 17.4 table row has {0} columns (expected 3): {1}" -f $cells.Count, (Format-Excerpt -Value $row))
                    continue
                }

                $codeMatch = [regex]::Match($cells[0], '^`([^`]+)`$')
                if ($codeMatch.Success) {
                    $documentedCodes.Add($codeMatch.Groups[1].Value)
                }
            }

            $serverCodeValues = $expectedServerCodeValues
            Check-SetEqual -Expected $serverCodeValues -Actual $documentedCodes.ToArray() -Context "Section 17.4 handshake rejection code table" -ExpectedLabel "server rejection error codes" -ActualLabel "documented rejection codes"

            foreach ($codeValue in $expectedErrorCodes.Values) {
                if ($section174Text -notmatch [regex]::Escape($codeValue)) {
                    Add-Failure ("Section 17.4 does not mention handshake error code '{0}'." -f $codeValue)
                }
            }

            if ($section174Text -notmatch 'ProtocolHandshakeException\.Code') {
                Add-Failure "Section 17.4 must document ProtocolHandshakeException.Code for client-local codes."
            }
        }
    }
}

# ---------------------------------------------------------------------------
# Current revision/fingerprint consistency across docs and tests
# ---------------------------------------------------------------------------
$identityDocs = [ordered]@{
    'docs/protocol-guide.md'                 = Join-Path $Root 'docs/protocol-guide.md'
    'docs/adr/0006-network-protocol-schema.md' = Join-Path $Root 'docs/adr/0006-network-protocol-schema.md'
    'GLOSSARY.md'                            = Join-Path $Root 'GLOSSARY.md'
}
$docTexts = @{}
foreach ($relativePath in $identityDocs.Keys) {
    $path = $identityDocs[$relativePath]
    if (-not (Test-Path -Path $path -PathType Leaf)) {
        Add-Failure ("Missing {0} needed for ProtocolRevision/SchemaFingerprint consistency checks." -f $relativePath)
        continue
    }

    $text = Read-TextFile -Path $path
    $docTexts[$relativePath] = $text
    $staleFingerprints = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
    foreach ($match in [regex]::Matches($text, '(?<![0-9a-f])[0-9a-f]{64}(?![0-9a-f])')) {
        if ($match.Value -cne $fingerprint -and $staleFingerprints.Add($match.Value)) {
            Add-Failure ("{0} references stale schema fingerprint '{1}' (current '{2}')." -f $relativePath, $match.Value, $fingerprint)
        }
    }
}

if ($docTexts.ContainsKey('docs/protocol-guide.md')) {
    $guideText = $docTexts['docs/protocol-guide.md']
    if ($guideText -notmatch ('`ProtocolRevision = ' + $revision + '`')) {
        Add-Failure ("docs/protocol-guide.md status line does not document ProtocolRevision = {0}." -f $revision)
    }

    if ($guideText -notmatch ('`SchemaFingerprint = ' + [regex]::Escape($fingerprint) + '`')) {
        Add-Failure "docs/protocol-guide.md status line does not document the current SchemaFingerprint."
    }

    if ($guideText -notmatch ('`ProtocolRevision` \(`' + $revision + '`\)')) {
        Add-Failure ("docs/protocol-guide.md quick-start table does not document ProtocolRevision ({0})." -f $revision)
    }

    $shortFingerprintMatch = [regex]::Match($guideText, '`SchemaFingerprint` \(`([0-9a-f]+)\.\.\.`\)')
    if (-not $shortFingerprintMatch.Success) {
        Add-Failure "docs/protocol-guide.md quick-start table is missing the abbreviated SchemaFingerprint."
    }
    elseif (-not $fingerprint.StartsWith($shortFingerprintMatch.Groups[1].Value, [System.StringComparison]::Ordinal)) {
        Add-Failure ("docs/protocol-guide.md quick-start table abbreviates SchemaFingerprint as '{0}...', which does not match current '{1}'." -f $shortFingerprintMatch.Groups[1].Value, $fingerprint)
    }

    if ($guideText -notmatch ('`ProtocolRevision` \(currently `' + $revision + '`\)')) {
        Add-Failure ("docs/protocol-guide.md Section 2.2 hello.protocolRevision row does not document current revision {0}." -f $revision)
    }

    $section22All = @(Get-SectionLines -Lines (Read-DocLines -Path $identityDocs['docs/protocol-guide.md']) -StartPattern '^## 22\. ' -EndPattern '^\*End of protocol guide')
    if (($section22All -join "`n") -notmatch 'verify-protocol-docs\.ps1') {
        Add-Failure "docs/protocol-guide.md Section 22 does not reference scripts/verify-protocol-docs.ps1."
    }
}

if ($docTexts.ContainsKey('docs/adr/0006-network-protocol-schema.md')) {
    $adrText = $docTexts['docs/adr/0006-network-protocol-schema.md']
    if ($adrText -notmatch ('ProtocolVersion\.Revision = ' + $revision + '\b')) {
        Add-Failure ("docs/adr/0006-network-protocol-schema.md does not document ProtocolVersion.Revision = {0}." -f $revision)
    }

    if ($adrText -notmatch ('Current fingerprint: `' + [regex]::Escape($fingerprint) + '`')) {
        Add-Failure "docs/adr/0006-network-protocol-schema.md does not document the current SchemaFingerprint."
    }
}

if ($docTexts.ContainsKey('GLOSSARY.md')) {
    $glossaryText = $docTexts['GLOSSARY.md']
    if ($glossaryText -notmatch ('ProtocolVersion\.Revision = ' + $revision + '\b')) {
        Add-Failure ("GLOSSARY.md does not document ProtocolVersion.Revision = {0}." -f $revision)
    }

    if ($glossaryText -notmatch ('Current value: `' + [regex]::Escape($fingerprint) + '`')) {
        Add-Failure "GLOSSARY.md does not document the current SchemaFingerprint value."
    }
}

$contributingPath = Join-Path $Root 'CONTRIBUTING.md'
if (-not (Test-Path -Path $contributingPath -PathType Leaf)) {
    Add-Failure "Missing CONTRIBUTING.md."
}
else {
    $contributingText = Read-TextFile -Path $contributingPath
    if ($contributingText -notmatch 'verify-protocol-docs\.ps1') {
        Add-Failure "CONTRIBUTING.md does not reference scripts/verify-protocol-docs.ps1 in the PR/workflow guidance."
    }
}

$handshakeTestsPath = Join-Path $Root 'Engine.Server.Tests/ProtocolHandshakeTests.cs'
if (-not (Test-Path -Path $handshakeTestsPath -PathType Leaf)) {
    Add-Failure "Missing Engine.Server.Tests/ProtocolHandshakeTests.cs."
}
else {
    $testsText = Read-TextFile -Path $handshakeTestsPath
    $expectedFingerprintMatch = [regex]::Match($testsText, 'ExpectedFingerprint\s*=\s*"([0-9a-f]{64})"')
    if (-not $expectedFingerprintMatch.Success) {
        Add-Failure "ProtocolHandshakeTests.cs is missing ExpectedFingerprint constant."
    }
    elseif ($expectedFingerprintMatch.Groups[1].Value -cne $fingerprint) {
        Add-Failure ("ProtocolHandshakeTests.ExpectedFingerprint is stale: test has '{0}', generator has '{1}'." -f $expectedFingerprintMatch.Groups[1].Value, $fingerprint)
    }
}

$ciPath = Join-Path $Root '.github/workflows/ci.yml'
if (Test-Path -Path $ciPath -PathType Leaf) {
    $ciText = Read-TextFile -Path $ciPath
    if ($ciText -notmatch 'verify-protocol-docs\.ps1') {
        Add-Failure ".github/workflows/ci.yml does not run scripts/verify-protocol-docs.ps1."
    }
}

# ---------------------------------------------------------------------------
# Markdown structure, links, tables, fences, and anchors
# ---------------------------------------------------------------------------
function Get-CodeMaskedLines {
    param([string[]]$Lines)

    $visible = [System.Collections.Generic.List[object]]::new()
    $inFence = $false
    $fenceChar = [char]0
    $fenceLength = 0
    $fenceStart = 0
    for ($i = 0; $i -lt $Lines.Count; $i++) {
        $line = $Lines[$i]
        $trimmedStart = $line.TrimStart()
        if (-not $inFence) {
            $openMatch = [regex]::Match($line, '^\s*(`{3,}|~{3,})')
            if ($openMatch.Success) {
                $marker = $openMatch.Groups[1].Value
                $inFence = $true
                $fenceChar = $marker[0]
                $fenceLength = $marker.Length
                $fenceStart = $i + 1
                continue
            }

            $visible.Add([pscustomobject]@{ LineNumber = $i + 1; Text = $line })
        }
        else {
            $closePattern = '^\s*' + [regex]::Escape([string]$fenceChar) + '{' + $fenceLength + ',}\s*$'
            if ($line -match $closePattern) {
                $inFence = $false
                $fenceChar = [char]0
                $fenceLength = 0
            }
        }
    }

    return [pscustomobject]@{
        Visible       = $visible.ToArray()
        UnclosedFence = if ($inFence) { $fenceStart } else { 0 }
    }
}

function ConvertTo-MarkdownSlug {
    param([string]$HeadingText)

    $text = [System.Net.WebUtility]::HtmlDecode($HeadingText.Trim()).ToLowerInvariant()
    $text = [regex]::Replace($text, '\[([^\]]+)\]\([^)]+\)', '$1')
    $text = [regex]::Replace($text, '[^\w\s-]', '')
    $text = [regex]::Replace($text, '\s', '-')
    return $text
}

function Get-MarkdownHeadings {
    param([object[]]$VisibleLines)

    $headings = [System.Collections.Generic.List[object]]::new()
    $slugCounts = [System.Collections.Generic.Dictionary[string, int]]::new([System.StringComparer]::Ordinal)
    foreach ($entry in $VisibleLines) {
        $match = [regex]::Match([string]$entry.Text, '^(#{1,6})\s+(.*?)\s*#*\s*$')
        if (-not $match.Success) {
            continue
        }

        $baseSlug = ConvertTo-MarkdownSlug -HeadingText $match.Groups[2].Value
        $count = 0
        if ($slugCounts.ContainsKey($baseSlug)) {
            $count = $slugCounts[$baseSlug]
        }

        $slugCounts[$baseSlug] = $count + 1
        $anchor = if ($count -eq 0) { $baseSlug } else { "{0}-{1}" -f $baseSlug, $count }
        $headings.Add([pscustomobject]@{
            Level      = $match.Groups[1].Value.Length
            Text       = $match.Groups[2].Value.Trim()
            Anchor     = $anchor
            LineNumber = [int]$entry.LineNumber
        })
    }

    return $headings.ToArray()
}

$anchorCache = @{}
function Get-AnchorsForFile {
    param([string]$Path)

    $cacheKey = [System.IO.Path]::GetFullPath($Path)
    if ($anchorCache.ContainsKey($cacheKey)) {
        return $anchorCache[$cacheKey]
    }

    $lines = Read-DocLines -Path $Path
    $masked = Get-CodeMaskedLines -Lines $lines
    $headings = @(Get-MarkdownHeadings -VisibleLines $masked.Visible)
    $anchors = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
    foreach ($heading in $headings) {
        [void]$anchors.Add([string]$heading.Anchor)
    }

    $result = [pscustomobject]@{
        Visible  = $masked.Visible
        Headings = $headings
        Anchors  = $anchors
        UnclosedFence = $masked.UnclosedFence
    }
    $anchorCache[$cacheKey] = $result
    return $result
}

function Test-MarkdownDocument {
    param(
        [string]$Path,
        [string]$Label,
        [bool]$CheckTrailingWhitespace = $true
    )

    $lines = Read-DocLines -Path $Path
    $masked = Get-CodeMaskedLines -Lines $lines
    if ($masked.UnclosedFence -gt 0) {
        Add-Failure ("{0}: unclosed code fence opened at line {1}." -f $Label, $masked.UnclosedFence)
    }

    if ($CheckTrailingWhitespace) {
        for ($i = 0; $i -lt $lines.Count; $i++) {
            if ($lines[$i] -cmatch '[ \t]+$') {
                Add-Failure ("{0}: trailing whitespace at line {1}." -f $Label, ($i + 1))
            }
        }
    }

    $visible = @($masked.Visible)
    $tableLines = [System.Collections.Generic.List[object]]::new()
    $flushTable = {
        if ($tableLines.Count -ge 2) {
            $counts = @($tableLines | ForEach-Object { @(Split-MarkdownRow -Line ([string]$_.Text)).Count })
            $firstCount = $counts[0]
            for ($idx = 1; $idx -lt $counts.Count; $idx++) {
                if ($counts[$idx] -ne $firstCount) {
                    Add-Failure ("{0}: table starting at line {1} has inconsistent column counts: line {2} has {3} columns, header has {4}." -f $Label, $tableLines[0].LineNumber, $tableLines[$idx].LineNumber, $counts[$idx], $firstCount)
                }
            }
        }

        $tableLines.Clear()
    }

    foreach ($entry in $visible) {
        $text = [string]$entry.Text
        if ($text.TrimStart().StartsWith('|')) {
            $tableLines.Add($entry)
        }
        else {
            & $flushTable
        }
    }

    & $flushTable

    $headings = @(Get-MarkdownHeadings -VisibleLines $visible)
    $anchors = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
    foreach ($heading in $headings) {
        [void]$anchors.Add([string]$heading.Anchor)
    }

    foreach ($entry in $visible) {
        $lineNumber = [int]$entry.LineNumber
        $text = [string]$entry.Text
        foreach ($match in [regex]::Matches($text, '!?\[[^\]]*\]\(([^)]+)\)')) {
            $target = $match.Groups[1].Value.Trim()
            if ($target.Length -eq 0) {
                continue
            }

            if ($target -match '^(https?://|mailto:)') {
                continue
            }

            if ($target.StartsWith('#')) {
                $fragment = $target.Substring(1)
                if (-not $anchors.Contains($fragment)) {
                    Add-Failure ("{0}: broken internal anchor '#{1}' at line {2}." -f $Label, $fragment, $lineNumber)
                }

                continue
            }

            $targetPath = $target
            $fragment = ''
            $hashIndex = $target.IndexOf('#')
            if ($hashIndex -ge 0) {
                $targetPath = $target.Substring(0, $hashIndex)
                $fragment = $target.Substring($hashIndex + 1)
            }

            $targetPath = $targetPath.Trim('<', '>')
            if ($targetPath.Length -eq 0) {
                continue
            }

            $resolvedPath = [System.IO.Path]::GetFullPath((Join-Path (Split-Path -Parent $Path) $targetPath))
            if (-not (Test-Path -Path $resolvedPath)) {
                Add-Failure ("{0}: broken relative link '{1}' at line {2} (resolved to '{3}')." -f $Label, $target, $lineNumber, $resolvedPath)
                continue
            }

            if ($fragment.Length -gt 0 -and $resolvedPath -match '\.md$' -and (Test-Path -Path $resolvedPath -PathType Leaf)) {
                $targetAnchors = Get-AnchorsForFile -Path $resolvedPath
                if (-not $targetAnchors.Anchors.Contains($fragment)) {
                    Add-Failure ("{0}: broken anchor '#{1}' in link '{2}' at line {3}." -f $Label, $fragment, $target, $lineNumber)
                }
            }
        }
    }

    $tocIndex = -1
    for ($i = 0; $i -lt $headings.Count; $i++) {
        if ($headings[$i].Level -eq 2 -and $headings[$i].Text.Trim() -ceq 'Table of Contents') {
            $tocIndex = $i
            break
        }
    }

    if ($tocIndex -ge 0) {
        $tocHeadingLine = [int]$headings[$tocIndex].LineNumber
        $nextSectionLine = [int]$lines.Count + 1
        foreach ($heading in $headings) {
            if ($heading.Level -eq 2 -and $heading.LineNumber -gt $tocHeadingLine) {
                $nextSectionLine = [int]$heading.LineNumber
                break
            }
        }

        $tocTargets = [System.Collections.Generic.List[string]]::new()
        foreach ($entry in $visible) {
            if ($entry.LineNumber -le $tocHeadingLine -or $entry.LineNumber -ge $nextSectionLine) {
                continue
            }

            foreach ($match in [regex]::Matches([string]$entry.Text, '\[[^\]]*\]\(#([^)]+)\)')) {
                $tocTargets.Add($match.Groups[1].Value)
            }
        }

        $sectionTargets = [System.Collections.Generic.List[string]]::new()
        foreach ($heading in $headings) {
            if ($heading.Level -eq 2 -and $heading.LineNumber -gt $tocHeadingLine) {
                $sectionTargets.Add([string]$heading.Anchor)
            }
        }

        if (($tocTargets -join '|') -cne ($sectionTargets -join '|')) {
            Add-Failure ("{0}: Table of Contents links do not match level-2 section headings in order (TOC [{1}] vs headings [{2}])." -f $Label, ($tocTargets -join ', '), ($sectionTargets -join ', '))
        }
    }
}

$markdownDocs = [System.Collections.Generic.List[string]]::new()
$markdownSeen = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
$candidateDocs = @('README.md', 'CONTRIBUTING.md', 'GLOSSARY.md', 'AGENTS.md', 'DEPENDENCIES.md')
foreach ($name in $candidateDocs) {
    $candidate = Join-Path $Root $name
    if (Test-Path -Path $candidate -PathType Leaf) {
        $full = [System.IO.Path]::GetFullPath($candidate)
        if ($markdownSeen.Add($full)) {
            $markdownDocs.Add($full)
        }
    }
}

$docsDir = Join-Path $Root 'docs'
if (Test-Path -Path $docsDir -PathType Container) {
    foreach ($file in @(Get-ChildItem -Path $docsDir -Recurse -Filter '*.md' -File | Sort-Object FullName)) {
        $full = [System.IO.Path]::GetFullPath($file.FullName)
        $relative = [System.IO.Path]::GetRelativePath($Root, $full).Replace('\', '/')
        if ($relative -ceq 'docs/adr/template.md') {
            continue
        }

        if ($markdownSeen.Add($full)) {
            $markdownDocs.Add($full)
        }
    }
}

foreach ($docPath in $markdownDocs) {
    $relative = [System.IO.Path]::GetRelativePath($Root, $docPath).Replace('\', '/')
    $isTopLevelDoc = -not $relative.Contains('/') -or ($relative.StartsWith('docs/') -and $relative.IndexOf('/', 5) -lt 0)
    Test-MarkdownDocument -Path $docPath -Label $relative -CheckTrailingWhitespace $isTopLevelDoc
}

if ($failures.Count -gt 0) {
    Write-Output ""
    Write-Output ("Protocol documentation verification FAILED with {0} issue(s):" -f $failures.Count)
    foreach ($failure in $failures) {
        Write-Output ("  - {0}" -f $failure)
    }

    exit 1
}

Write-Output ("Protocol documentation verification PASSED: revision {0}, fingerprint {1}, {2} DTOs, {3} wire enums, {4} protocol enums, {5} markdown documents checked." -f $revision, $fingerprint, $dtoByName.Count, $wireEnumNames.Count, $meta.protocolEnums.Count, $markdownDocs.Count)
exit 0
