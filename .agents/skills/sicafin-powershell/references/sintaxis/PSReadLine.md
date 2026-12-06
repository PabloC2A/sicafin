# PSReadLine

Sintaxis generada con `Get-Command` en PowerShell 7.7.0, Windows 11, ubicación `C:\`. Parámetros comunes y convenciones: `../sintaxis.md`.

Comandos (6): Get-PSReadLineKeyHandler, Get-PSReadLineOption, PSConsoleHostReadLine, Remove-PSReadLineKeyHandler, Set-PSReadLineKeyHandler, Set-PSReadLineOption

## Get-PSReadLineKeyHandler

```
Get-PSReadLineKeyHandler [-Bound] [-Unbound] [<CommonParameters>]
Get-PSReadLineKeyHandler [-Chord] <string[]> [<CommonParameters>]
```

Alias de parámetros: -Chord: Key

## Get-PSReadLineOption

```
Get-PSReadLineOption [<CommonParameters>]
```

## PSConsoleHostReadLine

```
PSConsoleHostReadLine
```

## Remove-PSReadLineKeyHandler

```
Remove-PSReadLineKeyHandler [-Chord] <string[]> [-ViMode <ViMode>] [<CommonParameters>]
```

Alias de parámetros: -Chord: Key

## Set-PSReadLineKeyHandler

```
Set-PSReadLineKeyHandler [-Chord] <string[]> [-ScriptBlock] <scriptblock> [-BriefDescription <string>] [-Description <string>] [-ViMode <ViMode>] [<CommonParameters>]
Set-PSReadLineKeyHandler [-Chord] <string[]> [-Function] <string> [-ViMode <ViMode>] [<CommonParameters>]
```

Alias de parámetros: -Description: LongDescription; -Chord: Key

## Set-PSReadLineOption

```
Set-PSReadLineOption [-EditMode <EditMode>] [-ContinuationPrompt <string>] [-HistoryNoDuplicates] [-AddToHistoryHandler <Func[string,Object]>] [-CommandValidationHandler <Action[CommandAst]>] [-HistorySearchCursorMovesToEnd] [-MaximumHistoryCount <int>] [-MaximumKillRingCount <int>] [-ShowToolTips] [-ExtraPromptLineCount <int>] [-DingTone <int>] [-DingDuration <int>] [-BellStyle <BellStyle>] [-CompletionQueryItems <int>] [-WordDelimiters <string>] [-HistorySearchCaseSensitive] [-HistorySaveStyle <HistorySaveStyle>] [-HistorySavePath <string>] [-AnsiEscapeTimeout <int>] [-PromptText <string[]>] [-ViModeIndicator <ViModeStyle>] [-ViModeChangeHandler <scriptblock>] [-PredictionSource <PredictionSource>] [-PredictionViewStyle <PredictionViewStyle>] [-Colors <hashtable>] [-TerminateOrphanedConsoleApps] [-EnableScreenReaderMode] [<CommonParameters>]
```
