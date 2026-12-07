# PSDiagnostics

Sintaxis generada con `Get-Command` en PowerShell 7.7.0, Windows 11, ubicación `C:\`. Parámetros comunes y convenciones: `../sintaxis.md`.

Comandos (10): Disable-PSTrace, Disable-PSWSManCombinedTrace, Disable-WSManTrace, Enable-PSTrace, Enable-PSWSManCombinedTrace, Enable-WSManTrace, Get-LogProperties, Set-LogProperties, Start-Trace, Stop-Trace

## Disable-PSTrace

```
Disable-PSTrace [-AnalyticOnly]
```

## Disable-PSWSManCombinedTrace

```
Disable-PSWSManCombinedTrace
```

## Disable-WSManTrace

```
Disable-WSManTrace
```

## Enable-PSTrace

```
Enable-PSTrace [-Force] [-AnalyticOnly]
```

## Enable-PSWSManCombinedTrace

```
Enable-PSWSManCombinedTrace [-DoNotOverwriteExistingTrace]
```

## Enable-WSManTrace

```
Enable-WSManTrace
```

## Get-LogProperties

```
Get-LogProperties [-Name] <Object> [<CommonParameters>]
```

## Set-LogProperties

```
Set-LogProperties [-LogDetails] <LogDetails> [-Force] [<CommonParameters>]
```

## Start-Trace

```
Start-Trace [-SessionName] <string> [[-OutputFilePath] <string>] [[-ProviderFilePath] <string>] [-ETS] [-Format <Object>] [-MinBuffers <int>] [-MaxBuffers <int>] [-BufferSizeInKB <int>] [-MaxLogFileSizeInMB <int>] [<CommonParameters>]
```

## Stop-Trace

```
Stop-Trace [-SessionName] <Object> [-ETS] [<CommonParameters>]
```
