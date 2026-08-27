param(
    [string]$OutputPath = (Join-Path $PSScriptRoot '..\tools\Puzzline.CardEditor\effect-catalog.json')
)

$cardEffectPath = Join-Path $PSScriptRoot 'decompiled\Room\CardEffect.cs'
$source = Get-Content -Raw -LiteralPath $cardEffectPath
$effectMatches = [regex]::Matches(
    $source,
    'public static CardEffect\s+(?<field>\w+)\s*=\s*new CardEffect',
    [System.Text.RegularExpressions.RegexOptions]::Multiline)

$effects = [System.Collections.Generic.List[object]]::new()
for ($index = 0; $index -lt $effectMatches.Count; $index++) {
    $start = $effectMatches[$index].Index
    $end = if ($index + 1 -lt $effectMatches.Count) { $effectMatches[$index + 1].Index } else { $source.IndexOf('public CardEffect()', $start) }
    if ($end -lt 0) { $end = $source.Length }
    $block = $source.Substring($start, $end - $start)
    $idMatch = [regex]::Match($block, '(?m)^\s*ID\s*=\s*"(?<id>[^"]+)"')
    if (-not $idMatch.Success) { continue }

    $timings = [regex]::Matches($block, 'Timing\.([A-Za-z0-9_]+)') |
        ForEach-Object { $_.Groups[1].Value } |
        Sort-Object -Unique
    $operationKinds = @(
        if ($block -match 'TriggeredEffect\s*=') { 'Triggered' }
        if ($block -match 'EventEffect\s*=') { 'Event' }
        if ($block -match 'ReplacementEffect\s*=') { 'Replacement' }
        if ($block -match 'IndependentEffect\s*=') { 'Independent' }
    )

    $warnings = [System.Collections.Generic.List[string]]::new()
    if ($effectMatches[$index].Groups['field'].Value -match '^Debug') {
        $warnings.Add('调试效果，不建议用于普通卡牌')
    }
    if ($block -match '\.NameTerm\s*==|NameTerm\s*==|RefCard|FindCard\(') {
        $warnings.Add('依赖原卡名称或引用卡；组合到新卡上可能不完整')
    }
    if ($block -match 'FieldCard|IsFieldCard|Board\.Field') {
        $warnings.Add('涉及场地卡或场地状态')
    }
    if ($block -match 'ChooseCards|ChooseEffects|ChoosePlayer|ChooseCard') {
        $warnings.Add('包含玩家选择流程，联机时需所有玩家配置一致')
    }

    $effects.Add([ordered]@{
        id = $idMatch.Groups['id'].Value
        sourceField = $effectMatches[$index].Groups['field'].Value
        timings = @($timings)
        operationKinds = @($operationKinds)
        warnings = @($warnings)
        custom = $false
    })
}

$effects.Add([ordered]@{
    id = 'CodexDraw2Self'
    sourceField = 'Puzzline.MoreCards'
    timings = @('OnPlay')
    operationKinds = @('Triggered')
    warnings = @()
    custom = $true
})

$timingValues = @(
    'AfterPlayCard', 'Cleanup', 'GoNextPlayer', 'SetOnPlayTriggerCount', 'OnGoing',
    'OnPassTurn', 'OnPlay', 'OnDiscard', 'OnBoard', 'OnPassed', 'StartOfGame',
    'StartOfTurn', 'EndOfTurn', 'CheckWinCondition', 'OnDraw'
)

$catalog = [ordered]@{
    version = 1
    generatedFrom = 'Assembly-CSharp/Room/CardEffect.cs'
    ordinaryCardEffectCount = $effectMatches.Count
    selectableEffectCount = $effects.Count
    tutorialEffectCount = 7
    globalEffectCount = 5
    timingCount = $timingValues.Count
    timings = $timingValues
    effects = $effects
}

$parent = Split-Path -Parent $OutputPath
New-Item -ItemType Directory -Force -Path $parent | Out-Null
$catalog | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $OutputPath -Encoding UTF8
Write-Output "Generated $($effects.Count) selectable effects at $OutputPath"
