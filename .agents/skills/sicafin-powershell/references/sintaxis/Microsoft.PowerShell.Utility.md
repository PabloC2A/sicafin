# Microsoft.PowerShell.Utility

Sintaxis generada con `Get-Command` en PowerShell 7.7.0, Windows 11, ubicación `C:\`. Parámetros comunes y convenciones: `../sintaxis.md`.

Comandos (119): Add-Member, Add-Type, Clear-Variable, Compare-Object, ConvertFrom-CliXml, ConvertFrom-Csv, ConvertFrom-Json, ConvertFrom-Markdown, ConvertFrom-SddlString, ConvertFrom-StringData, ConvertTo-CliXml, ConvertTo-Csv, ConvertTo-Html, ConvertTo-Json, ConvertTo-Xml, Debug-Runspace, Disable-PSBreakpoint, Disable-RunspaceDebug, Enable-PSBreakpoint, Enable-RunspaceDebug, Export-Alias, Export-Clixml, Export-Csv, Export-FormatData, Export-PSSession, Format-Custom, Format-Hex, Format-List, Format-Table, Format-Wide, Get-Alias, Get-Culture, Get-Date, Get-Error, Get-Event, Get-EventSubscriber, Get-FileHash, Get-FormatData, Get-Host, Get-MarkdownOption, Get-Member, Get-PSBreakpoint, Get-PSCallStack, Get-Random, Get-Runspace, Get-RunspaceDebug, Get-SecureRandom, Get-TraceSource, Get-TypeData, Get-UICulture, Get-Unique, Get-Uptime, Get-Variable, Get-Verb, Group-Object, Import-Alias, Import-Clixml, Import-Csv, Import-LocalizedData, Import-PowerShellDataFile, Import-PSSession, Invoke-Expression, Invoke-RestMethod, Invoke-WebRequest, Join-String, Measure-Command, Measure-Object, New-Alias, New-Event, New-Guid, New-Object, New-TemporaryDirectory, New-TemporaryFile, New-TimeSpan, New-Variable, Out-File, Out-GridView, Out-Printer, Out-String, Read-Host, Register-EngineEvent, Register-ObjectEvent, Remove-Alias, Remove-Event, Remove-PSBreakpoint, Remove-TypeData, Remove-Variable, Select-Object, Select-String, Select-Xml, Send-MailMessage, Set-Alias, Set-Date, Set-MarkdownOption, Set-PSBreakpoint, Set-TraceSource, Set-Variable, Show-Command, Show-Markdown, Sort-Object, Start-Sleep, Tee-Object, Test-Json, Trace-Command, Unblock-File, Unregister-Event, Update-FormatData, Update-List, Update-TypeData, Wait-Debugger, Wait-Event, Write-Debug, Write-Error, Write-Host, Write-Information, Write-Output, Write-Progress, Write-Verbose, Write-Warning

## Add-Member

```
Add-Member -InputObject <psobject> -TypeName <string> [-PassThru] [<CommonParameters>]
Add-Member [-MemberType] <PSMemberTypes> [-Name] <string> [[-Value] <Object>] [[-SecondValue] <Object>] -InputObject <psobject> [-TypeName <string>] [-Force] [-PassThru] [<CommonParameters>]
Add-Member [-NotePropertyName] <string> [-NotePropertyValue] <Object> -InputObject <psobject> [-TypeName <string>] [-Force] [-PassThru] [<CommonParameters>]
Add-Member [-NotePropertyMembers] <IDictionary> -InputObject <psobject> [-TypeName <string>] [-Force] [-PassThru] [<CommonParameters>]
```

Alias de parámetros: -MemberType: Type

## Add-Type

```
Add-Type [-TypeDefinition] <string> [-Language <Language>] [-ReferencedAssemblies <string[]>] [-OutputAssembly <string>] [-OutputType <OutputAssemblyType>] [-PassThru] [-IgnoreWarnings] [-CompilerOptions <string[]>] [<CommonParameters>]
Add-Type [-Name] <string> [-MemberDefinition] <string[]> [-Namespace <string>] [-UsingNamespace <string[]>] [-Language <Language>] [-ReferencedAssemblies <string[]>] [-OutputAssembly <string>] [-OutputType <OutputAssemblyType>] [-PassThru] [-IgnoreWarnings] [-CompilerOptions <string[]>] [<CommonParameters>]
Add-Type [-Path] <string[]> [-ReferencedAssemblies <string[]>] [-OutputAssembly <string>] [-OutputType <OutputAssemblyType>] [-PassThru] [-IgnoreWarnings] [-CompilerOptions <string[]>] [<CommonParameters>]
Add-Type -LiteralPath <string[]> [-ReferencedAssemblies <string[]>] [-OutputAssembly <string>] [-OutputType <OutputAssemblyType>] [-PassThru] [-IgnoreWarnings] [-CompilerOptions <string[]>] [<CommonParameters>]
Add-Type -AssemblyName <string[]> [-PassThru] [<CommonParameters>]
```

Alias de parámetros: -Namespace: NS; -UsingNamespace: Using; -LiteralPath: PSPath, LP; -AssemblyName: AN; -ReferencedAssemblies: RA; -OutputAssembly: OA; -OutputType: OT

## Clear-Variable

Alias: `clv`

```
Clear-Variable [-Name] <string[]> [-Include <string[]>] [-Exclude <string[]>] [-Force] [-PassThru] [-Scope <string>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

## Compare-Object

Alias: `compare`, `diff`

```
Compare-Object [-ReferenceObject] <psobject[]> [-DifferenceObject] <psobject[]> [-SyncWindow <int>] [-Property <Object[]>] [-ExcludeDifferent] [-IncludeEqual] [-PassThru] [-Culture <string>] [-CaseSensitive] [<CommonParameters>]
```

## ConvertFrom-CliXml

```
ConvertFrom-CliXml [-InputObject] <string> [<CommonParameters>]
```

## ConvertFrom-Csv

```
ConvertFrom-Csv [-InputObject] <psobject[]> [[-Delimiter] <char>] [-Header <string[]>] [<CommonParameters>]
ConvertFrom-Csv [-InputObject] <psobject[]> -UseCulture [-Header <string[]>] [<CommonParameters>]
```

## ConvertFrom-Json

```
ConvertFrom-Json [-InputObject] <string> [-AsHashtable] [-Depth <int>] [-NoEnumerate] [-DateKind <JsonDateKind>] [<CommonParameters>]
```

## ConvertFrom-Markdown

```
ConvertFrom-Markdown [-Path] <string[]> [-AsVT100EncodedString] [<CommonParameters>]
ConvertFrom-Markdown -LiteralPath <string[]> [-AsVT100EncodedString] [<CommonParameters>]
ConvertFrom-Markdown -InputObject <psobject> [-AsVT100EncodedString] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP

## ConvertFrom-SddlString

```
ConvertFrom-SddlString [-Sddl] <string> [-Type <ConvertFromSddlStringCommand+AccessRightTypeNames>] [<CommonParameters>]
```

## ConvertFrom-StringData

```
ConvertFrom-StringData [-StringData] <string> [[-Delimiter] <char>] [<CommonParameters>]
```

## ConvertTo-CliXml

```
ConvertTo-CliXml [-InputObject] <psobject> [-Depth <int>] [<CommonParameters>]
```

## ConvertTo-Csv

```
ConvertTo-Csv [-InputObject] <psobject> [[-Delimiter] <char>] [-IncludeTypeInformation] [-NoTypeInformation] [-QuoteFields <string[]>] [-UseQuotes <BaseCsvWritingCommand+QuoteKind>] [-NoHeader] [<CommonParameters>]
ConvertTo-Csv [-InputObject] <psobject> [-UseCulture] [-IncludeTypeInformation] [-NoTypeInformation] [-QuoteFields <string[]>] [-UseQuotes <BaseCsvWritingCommand+QuoteKind>] [-NoHeader] [<CommonParameters>]
```

Alias de parámetros: -IncludeTypeInformation: ITI; -NoTypeInformation: NTI; -QuoteFields: QF; -UseQuotes: UQ

## ConvertTo-Html

```
ConvertTo-Html [[-Property] <Object[]>] [[-Head] <string[]>] [[-Title] <string>] [[-Body] <string[]>] [-InputObject <psobject>] [-As <string>] [-CssUri <uri>] [-PostContent <string[]>] [-PreContent <string[]>] [-Meta <hashtable>] [-Charset <string>] [-Transitional] [<CommonParameters>]
ConvertTo-Html [[-Property] <Object[]>] [-InputObject <psobject>] [-As <string>] [-Fragment] [-PostContent <string[]>] [-PreContent <string[]>] [<CommonParameters>]
```

Alias de parámetros: -CssUri: cu, uri

## ConvertTo-Json

```
ConvertTo-Json [-InputObject] <Object> [-Depth <int>] [-Compress] [-EnumsAsStrings] [-AsArray] [-EscapeHandling <StringEscapeHandling>] [<CommonParameters>]
```

## ConvertTo-Xml

```
ConvertTo-Xml [-InputObject] <psobject> [-Depth <int>] [-NoTypeInformation] [-As <string>] [<CommonParameters>]
```

## Debug-Runspace

```
Debug-Runspace [-Runspace] <runspace> [-BreakAll] [-WhatIf] [-Confirm] [<CommonParameters>]
Debug-Runspace [-Name] <string> [-BreakAll] [-WhatIf] [-Confirm] [<CommonParameters>]
Debug-Runspace [-Id] <int> [-BreakAll] [-WhatIf] [-Confirm] [<CommonParameters>]
Debug-Runspace [-InstanceId] <guid> [-BreakAll] [-WhatIf] [-Confirm] [<CommonParameters>]
```

## Disable-PSBreakpoint

Alias: `dbp`

```
Disable-PSBreakpoint [-Breakpoint] <Breakpoint[]> [-PassThru] [-WhatIf] [-Confirm] [<CommonParameters>]
Disable-PSBreakpoint [-Id] <int[]> [-PassThru] [-Runspace <runspace>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

Alias de parámetros: -Runspace: RunspaceId

## Disable-RunspaceDebug

```
Disable-RunspaceDebug [[-RunspaceName] <string[]>] [<CommonParameters>]
Disable-RunspaceDebug [-Runspace] <runspace[]> [<CommonParameters>]
Disable-RunspaceDebug [-RunspaceId] <int[]> [<CommonParameters>]
Disable-RunspaceDebug [-RunspaceInstanceId] <guid[]> [<CommonParameters>]
Disable-RunspaceDebug [[-ProcessName] <string>] [[-AppDomainName] <string[]>] [<CommonParameters>]
```

## Enable-PSBreakpoint

Alias: `ebp`

```
Enable-PSBreakpoint [-Breakpoint] <Breakpoint[]> [-PassThru] [-WhatIf] [-Confirm] [<CommonParameters>]
Enable-PSBreakpoint [-Id] <int[]> [-PassThru] [-Runspace <runspace>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

Alias de parámetros: -Runspace: RunspaceId

## Enable-RunspaceDebug

```
Enable-RunspaceDebug [[-RunspaceName] <string[]>] [-BreakAll] [<CommonParameters>]
Enable-RunspaceDebug [-Runspace] <runspace[]> [-BreakAll] [<CommonParameters>]
Enable-RunspaceDebug [-RunspaceId] <int[]> [-BreakAll] [<CommonParameters>]
Enable-RunspaceDebug [-RunspaceInstanceId] <guid[]> [<CommonParameters>]
Enable-RunspaceDebug [[-ProcessName] <string>] [[-AppDomainName] <string[]>] [<CommonParameters>]
```

## Export-Alias

Alias: `epal`

```
Export-Alias [-Path] <string> [[-Name] <string[]>] [-PassThru] [-As <ExportAliasFormat>] [-Append] [-Force] [-NoClobber] [-Description <string>] [-Scope <string>] [-WhatIf] [-Confirm] [<CommonParameters>]
Export-Alias [[-Name] <string[]>] -LiteralPath <string> [-PassThru] [-As <ExportAliasFormat>] [-Append] [-Force] [-NoClobber] [-Description <string>] [-Scope <string>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP; -NoClobber: NoOverwrite

## Export-Clixml

```
Export-Clixml [-Path] <string> -InputObject <psobject> [-Depth <int>] [-Force] [-NoClobber] [-Encoding <Encoding>] [-WhatIf] [-Confirm] [<CommonParameters>]
Export-Clixml -LiteralPath <string> -InputObject <psobject> [-Depth <int>] [-Force] [-NoClobber] [-Encoding <Encoding>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP; -NoClobber: NoOverwrite

## Export-Csv

Alias: `epcsv`

```
Export-Csv [[-Path] <string>] [[-Delimiter] <char>] -InputObject <psobject> [-LiteralPath <string>] [-Force] [-NoClobber] [-Encoding <Encoding>] [-Append] [-IncludeTypeInformation] [-NoTypeInformation] [-QuoteFields <string[]>] [-UseQuotes <BaseCsvWritingCommand+QuoteKind>] [-NoHeader] [-WhatIf] [-Confirm] [<CommonParameters>]
Export-Csv [[-Path] <string>] -InputObject <psobject> [-LiteralPath <string>] [-Force] [-NoClobber] [-Encoding <Encoding>] [-Append] [-UseCulture] [-IncludeTypeInformation] [-NoTypeInformation] [-QuoteFields <string[]>] [-UseQuotes <BaseCsvWritingCommand+QuoteKind>] [-NoHeader] [-WhatIf] [-Confirm] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP; -NoClobber: NoOverwrite; -IncludeTypeInformation: ITI; -NoTypeInformation: NTI; -QuoteFields: QF; -UseQuotes: UQ

## Export-FormatData

```
Export-FormatData -InputObject <ExtendedTypeDefinition[]> -Path <string> [-Force] [-NoClobber] [-IncludeScriptBlock] [<CommonParameters>]
Export-FormatData -InputObject <ExtendedTypeDefinition[]> -LiteralPath <string> [-Force] [-NoClobber] [-IncludeScriptBlock] [<CommonParameters>]
```

Alias de parámetros: -Path: FilePath; -LiteralPath: PSPath, LP; -NoClobber: NoOverwrite

## Export-PSSession

```
Export-PSSession [-Session] <PSSession> [-OutputModule] <string> [[-CommandName] <string[]>] [[-FormatTypeName] <string[]>] [-Force] [-Encoding <Encoding>] [-AllowClobber] [-ArgumentList <Object[]>] [-CommandType <CommandTypes>] [-Module <string[]>] [-FullyQualifiedModule <ModuleSpecification[]>] [-Certificate <X509Certificate2>] [<CommonParameters>]
```

Alias de parámetros: -OutputModule: PSPath, ModuleName; -CommandName: Name; -ArgumentList: Args; -CommandType: Type; -Module: PSSnapin

## Format-Custom

Alias: `fc`

```
Format-Custom [[-Property] <Object[]>] [-ExcludeProperty <string[]>] [-Depth <int>] [-GroupBy <Object>] [-View <string>] [-ShowError] [-DisplayError] [-Force] [-Expand <string>] [-InputObject <psobject>] [<CommonParameters>]
```

## Format-Hex

Alias: `fhx`

```
Format-Hex [-Path] <string[]> [-Count <long>] [-Offset <long>] [<CommonParameters>]
Format-Hex -LiteralPath <string[]> [-Count <long>] [-Offset <long>] [<CommonParameters>]
Format-Hex -InputObject <psobject> [-Encoding <Encoding>] [-Count <long>] [-Offset <long>] [-Raw] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP

## Format-List

Alias: `fl`

```
Format-List [[-Property] <Object[]>] [-ExcludeProperty <string[]>] [-GroupBy <Object>] [-View <string>] [-ShowError] [-DisplayError] [-Force] [-Expand <string>] [-InputObject <psobject>] [<CommonParameters>]
```

## Format-Table

Alias: `ft`

```
Format-Table [[-Property] <Object[]>] [-AutoSize] [-RepeatHeader] [-HideTableHeaders] [-Wrap] [-ExcludeProperty <string[]>] [-GroupBy <Object>] [-View <string>] [-ShowError] [-DisplayError] [-Force] [-Expand <string>] [-InputObject <psobject>] [<CommonParameters>]
```

## Format-Wide

Alias: `fw`

```
Format-Wide [[-Property] <Object>] [-ExcludeProperty <string[]>] [-AutoSize] [-Column <int>] [-GroupBy <Object>] [-View <string>] [-ShowError] [-DisplayError] [-Force] [-Expand <string>] [-InputObject <psobject>] [<CommonParameters>]
```

## Get-Alias

Alias: `gal`

```
Get-Alias [[-Name] <string[]>] [-Exclude <string[]>] [-Scope <string>] [<CommonParameters>]
Get-Alias [-Exclude <string[]>] [-Scope <string>] [-Definition <string[]>] [<CommonParameters>]
```

## Get-Culture

```
Get-Culture [-NoUserOverrides] [<CommonParameters>]
Get-Culture [[-Name] <string[]>] [-NoUserOverrides] [<CommonParameters>]
Get-Culture [-ListAvailable] [<CommonParameters>]
```

## Get-Date

```
Get-Date [[-Date] <datetime>] [-Year <int>] [-Month <int>] [-Day <int>] [-Hour <int>] [-Minute <int>] [-Second <int>] [-Millisecond <int>] [-DisplayHint <DisplayHintType>] [-Format <string>] [-AsUTC] [<CommonParameters>]
Get-Date [[-Date] <datetime>] -UFormat <string> [-Year <int>] [-Month <int>] [-Day <int>] [-Hour <int>] [-Minute <int>] [-Second <int>] [-Millisecond <int>] [-DisplayHint <DisplayHintType>] [-AsUTC] [<CommonParameters>]
Get-Date -UnixTimeSeconds <long> [-Year <int>] [-Month <int>] [-Day <int>] [-Hour <int>] [-Minute <int>] [-Second <int>] [-Millisecond <int>] [-DisplayHint <DisplayHintType>] [-Format <string>] [-AsUTC] [<CommonParameters>]
Get-Date -UnixTimeSeconds <long> -UFormat <string> [-Year <int>] [-Month <int>] [-Day <int>] [-Hour <int>] [-Minute <int>] [-Second <int>] [-Millisecond <int>] [-DisplayHint <DisplayHintType>] [-AsUTC] [<CommonParameters>]
```

Alias de parámetros: -Date: LastWriteTime; -UnixTimeSeconds: UnixTime

## Get-Error

Alias: `gerr`

```
Get-Error [-Newest <int>] [<CommonParameters>]
Get-Error [[-InputObject] <psobject>] [<CommonParameters>]
```

Alias de parámetros: -Newest: Last

## Get-Event

```
Get-Event [[-SourceIdentifier] <string>] [<CommonParameters>]
Get-Event [-EventIdentifier] <int> [<CommonParameters>]
```

Alias de parámetros: -EventIdentifier: Id

## Get-EventSubscriber

```
Get-EventSubscriber [[-SourceIdentifier] <string>] [-Force] [<CommonParameters>]
Get-EventSubscriber [-SubscriptionId] <int> [-Force] [<CommonParameters>]
```

Alias de parámetros: -SubscriptionId: Id

## Get-FileHash

```
Get-FileHash [-Path] <string[]> [[-Algorithm] <string>] [<CommonParameters>]
Get-FileHash [-LiteralPath] <string[]> [[-Algorithm] <string>] [<CommonParameters>]
Get-FileHash [-InputStream] <Stream> [[-Algorithm] <string>] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP

## Get-FormatData

```
Get-FormatData [[-TypeName] <string[]>] [-PowerShellVersion <version>] [<CommonParameters>]
```

## Get-Host

```
Get-Host [<CommonParameters>]
```

## Get-MarkdownOption

```
Get-MarkdownOption [<CommonParameters>]
```

## Get-Member

Alias: `gm`

```
Get-Member [[-Name] <string[]>] [-InputObject <psobject>] [-MemberType <PSMemberTypes>] [-View <PSMemberViewTypes>] [-Static] [-Force] [<CommonParameters>]
```

Alias de parámetros: -MemberType: Type

## Get-PSBreakpoint

Alias: `gbp`

```
Get-PSBreakpoint [[-Script] <string[]>] [-Runspace <runspace>] [<CommonParameters>]
Get-PSBreakpoint -Command <string[]> [-Script <string[]>] [-Runspace <runspace>] [<CommonParameters>]
Get-PSBreakpoint -Variable <string[]> [-Script <string[]>] [-Runspace <runspace>] [<CommonParameters>]
Get-PSBreakpoint [-Type] <BreakpointType[]> [-Script <string[]>] [-Runspace <runspace>] [<CommonParameters>]
Get-PSBreakpoint [-Id] <int[]> [-Runspace <runspace>] [<CommonParameters>]
```

## Get-PSCallStack

Alias: `gcs`

```
Get-PSCallStack [<CommonParameters>]
```

## Get-Random

```
Get-Random [[-Maximum] <Object>] [-SetSeed <int>] [-Minimum <Object>] [-Count <int>] [<CommonParameters>]
Get-Random [-InputObject] <Object[]> [-SetSeed <int>] [-Count <int>] [<CommonParameters>]
Get-Random [-InputObject] <Object[]> -Shuffle [-SetSeed <int>] [<CommonParameters>]
```

## Get-Runspace

```
Get-Runspace [[-Name] <string[]>] [<CommonParameters>]
Get-Runspace [-Id] <int[]> [<CommonParameters>]
Get-Runspace [-InstanceId] <guid[]> [<CommonParameters>]
```

## Get-RunspaceDebug

```
Get-RunspaceDebug [[-RunspaceName] <string[]>] [<CommonParameters>]
Get-RunspaceDebug [-Runspace] <runspace[]> [<CommonParameters>]
Get-RunspaceDebug [-RunspaceId] <int[]> [<CommonParameters>]
Get-RunspaceDebug [-RunspaceInstanceId] <guid[]> [<CommonParameters>]
Get-RunspaceDebug [[-ProcessName] <string>] [[-AppDomainName] <string[]>] [<CommonParameters>]
```

## Get-SecureRandom

```
Get-SecureRandom [[-Maximum] <Object>] [-Minimum <Object>] [-Count <int>] [<CommonParameters>]
Get-SecureRandom [-InputObject] <Object[]> [-Count <int>] [<CommonParameters>]
Get-SecureRandom [-InputObject] <Object[]> -Shuffle [<CommonParameters>]
```

## Get-TraceSource

```
Get-TraceSource [[-Name] <string[]>] [<CommonParameters>]
```

## Get-TypeData

```
Get-TypeData [[-TypeName] <string[]>] [<CommonParameters>]
```

## Get-UICulture

```
Get-UICulture [<CommonParameters>]
```

## Get-Unique

Alias: `gu`

```
Get-Unique [-InputObject <psobject>] [-AsString] [-CaseInsensitive] [<CommonParameters>]
Get-Unique [-InputObject <psobject>] [-OnType] [-CaseInsensitive] [<CommonParameters>]
```

## Get-Uptime

```
Get-Uptime [<CommonParameters>]
Get-Uptime [-Since] [<CommonParameters>]
```

## Get-Variable

Alias: `gv`

```
Get-Variable [[-Name] <string[]>] [-ValueOnly] [-Include <string[]>] [-Exclude <string[]>] [-Scope <string>] [<CommonParameters>]
```

## Get-Verb

```
Get-Verb [[-Verb] <string[]>] [[-Group] <string[]>] [<CommonParameters>]
```

## Group-Object

Alias: `group`

```
Group-Object [[-Property] <Object[]>] [-NoElement] [-AsHashTable] [-AsString] [-InputObject <psobject>] [-Culture <string>] [-CaseSensitive] [<CommonParameters>]
```

Alias de parámetros: -AsHashTable: AHT

## Import-Alias

Alias: `ipal`

```
Import-Alias [-Path] <string> [-Scope <string>] [-PassThru] [-Force] [-WhatIf] [-Confirm] [<CommonParameters>]
Import-Alias -LiteralPath <string> [-Scope <string>] [-PassThru] [-Force] [-WhatIf] [-Confirm] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP

## Import-Clixml

```
Import-Clixml [-Path] <string[]> [-IncludeTotalCount] [-Skip <ulong>] [-First <ulong>] [<CommonParameters>]
Import-Clixml -LiteralPath <string[]> [-IncludeTotalCount] [-Skip <ulong>] [-First <ulong>] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP

## Import-Csv

Alias: `ipcsv`

```
Import-Csv [-Path] <string[]> [[-Delimiter] <char>] [-Header <string[]>] [-Encoding <Encoding>] [<CommonParameters>]
Import-Csv [[-Delimiter] <char>] -LiteralPath <string[]> [-Header <string[]>] [-Encoding <Encoding>] [<CommonParameters>]
Import-Csv [-Path] <string[]> -UseCulture [-Header <string[]>] [-Encoding <Encoding>] [<CommonParameters>]
Import-Csv -LiteralPath <string[]> -UseCulture [-Header <string[]>] [-Encoding <Encoding>] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP

## Import-LocalizedData

```
Import-LocalizedData [[-BindingVariable] <string>] [[-UICulture] <string>] [-BaseDirectory <string>] [-FileName <string>] [-SupportedCommand <string[]>] [<CommonParameters>]
```

Alias de parámetros: -BindingVariable: Variable

## Import-PowerShellDataFile

```
Import-PowerShellDataFile [-Path] <string[]> [-SkipLimitCheck] [<CommonParameters>]
Import-PowerShellDataFile [-LiteralPath] <string[]> [-SkipLimitCheck] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP

## Import-PSSession

```
Import-PSSession [-Session] <PSSession> [[-CommandName] <string[]>] [[-FormatTypeName] <string[]>] [-Prefix <string>] [-DisableNameChecking] [-AllowClobber] [-ArgumentList <Object[]>] [-CommandType <CommandTypes>] [-Module <string[]>] [-FullyQualifiedModule <ModuleSpecification[]>] [-Certificate <X509Certificate2>] [<CommonParameters>]
```

Alias de parámetros: -CommandName: Name; -ArgumentList: Args; -CommandType: Type; -Module: PSSnapin

## Invoke-Expression

Alias: `iex`

```
Invoke-Expression [-Command] <string> [<CommonParameters>]
```

## Invoke-RestMethod

Alias: `irm`

```
Invoke-RestMethod [-Uri] <uri> [-FollowRelLink] [-MaximumFollowRelLink <int>] [-ResponseHeadersVariable <string>] [-StatusCodeVariable <string>] [-UseBasicParsing] [-HttpVersion <version>] [-WebSession <WebRequestSession>] [-SessionVariable <string>] [-AllowUnencryptedAuthentication] [-Authentication <WebAuthenticationType>] [-Credential <pscredential>] [-UseDefaultCredentials] [-CertificateThumbprint <string>] [-Certificate <X509Certificate>] [-SkipCertificateCheck] [-SslProtocol <WebSslProtocol>] [-Token <securestring>] [-UserAgent <string>] [-DisableKeepAlive] [-ConnectionTimeoutSeconds <int>] [-OperationTimeoutSeconds <int>] [-Headers <IDictionary>] [-SkipHeaderValidation] [-AllowInsecureRedirect] [-MaximumRedirection <int>] [-MaximumRetryCount <int>] [-PreserveAuthorizationOnRedirect] [-RetryIntervalSec <int>] [-Method <WebRequestMethod>] [-PreserveHttpMethodOnRedirect] [-UnixSocket <UnixDomainSocketEndPoint>] [-Proxy <uri>] [-ProxyCredential <pscredential>] [-ProxyUseDefaultCredentials] [-Body <Object>] [-Form <IDictionary>] [-ContentType <string>] [-TransferEncoding <string>] [-InFile <string>] [-OutFile <string>] [-PassThru] [-Resume] [-SkipHttpErrorCheck] [<CommonParameters>]
Invoke-RestMethod [-Uri] <uri> -NoProxy [-FollowRelLink] [-MaximumFollowRelLink <int>] [-ResponseHeadersVariable <string>] [-StatusCodeVariable <string>] [-UseBasicParsing] [-HttpVersion <version>] [-WebSession <WebRequestSession>] [-SessionVariable <string>] [-AllowUnencryptedAuthentication] [-Authentication <WebAuthenticationType>] [-Credential <pscredential>] [-UseDefaultCredentials] [-CertificateThumbprint <string>] [-Certificate <X509Certificate>] [-SkipCertificateCheck] [-SslProtocol <WebSslProtocol>] [-Token <securestring>] [-UserAgent <string>] [-DisableKeepAlive] [-ConnectionTimeoutSeconds <int>] [-OperationTimeoutSeconds <int>] [-Headers <IDictionary>] [-SkipHeaderValidation] [-AllowInsecureRedirect] [-MaximumRedirection <int>] [-MaximumRetryCount <int>] [-PreserveAuthorizationOnRedirect] [-RetryIntervalSec <int>] [-Method <WebRequestMethod>] [-PreserveHttpMethodOnRedirect] [-UnixSocket <UnixDomainSocketEndPoint>] [-Body <Object>] [-Form <IDictionary>] [-ContentType <string>] [-TransferEncoding <string>] [-InFile <string>] [-OutFile <string>] [-PassThru] [-Resume] [-SkipHttpErrorCheck] [<CommonParameters>]
Invoke-RestMethod [-Uri] <uri> -CustomMethod <string> [-FollowRelLink] [-MaximumFollowRelLink <int>] [-ResponseHeadersVariable <string>] [-StatusCodeVariable <string>] [-UseBasicParsing] [-HttpVersion <version>] [-WebSession <WebRequestSession>] [-SessionVariable <string>] [-AllowUnencryptedAuthentication] [-Authentication <WebAuthenticationType>] [-Credential <pscredential>] [-UseDefaultCredentials] [-CertificateThumbprint <string>] [-Certificate <X509Certificate>] [-SkipCertificateCheck] [-SslProtocol <WebSslProtocol>] [-Token <securestring>] [-UserAgent <string>] [-DisableKeepAlive] [-ConnectionTimeoutSeconds <int>] [-OperationTimeoutSeconds <int>] [-Headers <IDictionary>] [-SkipHeaderValidation] [-AllowInsecureRedirect] [-MaximumRedirection <int>] [-MaximumRetryCount <int>] [-PreserveAuthorizationOnRedirect] [-RetryIntervalSec <int>] [-PreserveHttpMethodOnRedirect] [-UnixSocket <UnixDomainSocketEndPoint>] [-Proxy <uri>] [-ProxyCredential <pscredential>] [-ProxyUseDefaultCredentials] [-Body <Object>] [-Form <IDictionary>] [-ContentType <string>] [-TransferEncoding <string>] [-InFile <string>] [-OutFile <string>] [-PassThru] [-Resume] [-SkipHttpErrorCheck] [<CommonParameters>]
Invoke-RestMethod [-Uri] <uri> -CustomMethod <string> -NoProxy [-FollowRelLink] [-MaximumFollowRelLink <int>] [-ResponseHeadersVariable <string>] [-StatusCodeVariable <string>] [-UseBasicParsing] [-HttpVersion <version>] [-WebSession <WebRequestSession>] [-SessionVariable <string>] [-AllowUnencryptedAuthentication] [-Authentication <WebAuthenticationType>] [-Credential <pscredential>] [-UseDefaultCredentials] [-CertificateThumbprint <string>] [-Certificate <X509Certificate>] [-SkipCertificateCheck] [-SslProtocol <WebSslProtocol>] [-Token <securestring>] [-UserAgent <string>] [-DisableKeepAlive] [-ConnectionTimeoutSeconds <int>] [-OperationTimeoutSeconds <int>] [-Headers <IDictionary>] [-SkipHeaderValidation] [-AllowInsecureRedirect] [-MaximumRedirection <int>] [-MaximumRetryCount <int>] [-PreserveAuthorizationOnRedirect] [-RetryIntervalSec <int>] [-PreserveHttpMethodOnRedirect] [-UnixSocket <UnixDomainSocketEndPoint>] [-Body <Object>] [-Form <IDictionary>] [-ContentType <string>] [-TransferEncoding <string>] [-InFile <string>] [-OutFile <string>] [-PassThru] [-Resume] [-SkipHttpErrorCheck] [<CommonParameters>]
```

Alias de parámetros: -FollowRelLink: FL; -MaximumFollowRelLink: ML; -ResponseHeadersVariable: RHV; -SessionVariable: SV; -ConnectionTimeoutSeconds: TimeoutSec; -CustomMethod: CM

## Invoke-WebRequest

Alias: `iwr`

```
Invoke-WebRequest [-Uri] <uri> [-UseBasicParsing] [-HttpVersion <version>] [-WebSession <WebRequestSession>] [-SessionVariable <string>] [-AllowUnencryptedAuthentication] [-Authentication <WebAuthenticationType>] [-Credential <pscredential>] [-UseDefaultCredentials] [-CertificateThumbprint <string>] [-Certificate <X509Certificate>] [-SkipCertificateCheck] [-SslProtocol <WebSslProtocol>] [-Token <securestring>] [-UserAgent <string>] [-DisableKeepAlive] [-ConnectionTimeoutSeconds <int>] [-OperationTimeoutSeconds <int>] [-Headers <IDictionary>] [-SkipHeaderValidation] [-AllowInsecureRedirect] [-MaximumRedirection <int>] [-MaximumRetryCount <int>] [-PreserveAuthorizationOnRedirect] [-RetryIntervalSec <int>] [-Method <WebRequestMethod>] [-PreserveHttpMethodOnRedirect] [-UnixSocket <UnixDomainSocketEndPoint>] [-Proxy <uri>] [-ProxyCredential <pscredential>] [-ProxyUseDefaultCredentials] [-Body <Object>] [-Form <IDictionary>] [-ContentType <string>] [-TransferEncoding <string>] [-InFile <string>] [-OutFile <string>] [-PassThru] [-Resume] [-SkipHttpErrorCheck] [<CommonParameters>]
Invoke-WebRequest [-Uri] <uri> -NoProxy [-UseBasicParsing] [-HttpVersion <version>] [-WebSession <WebRequestSession>] [-SessionVariable <string>] [-AllowUnencryptedAuthentication] [-Authentication <WebAuthenticationType>] [-Credential <pscredential>] [-UseDefaultCredentials] [-CertificateThumbprint <string>] [-Certificate <X509Certificate>] [-SkipCertificateCheck] [-SslProtocol <WebSslProtocol>] [-Token <securestring>] [-UserAgent <string>] [-DisableKeepAlive] [-ConnectionTimeoutSeconds <int>] [-OperationTimeoutSeconds <int>] [-Headers <IDictionary>] [-SkipHeaderValidation] [-AllowInsecureRedirect] [-MaximumRedirection <int>] [-MaximumRetryCount <int>] [-PreserveAuthorizationOnRedirect] [-RetryIntervalSec <int>] [-Method <WebRequestMethod>] [-PreserveHttpMethodOnRedirect] [-UnixSocket <UnixDomainSocketEndPoint>] [-Body <Object>] [-Form <IDictionary>] [-ContentType <string>] [-TransferEncoding <string>] [-InFile <string>] [-OutFile <string>] [-PassThru] [-Resume] [-SkipHttpErrorCheck] [<CommonParameters>]
Invoke-WebRequest [-Uri] <uri> -CustomMethod <string> [-UseBasicParsing] [-HttpVersion <version>] [-WebSession <WebRequestSession>] [-SessionVariable <string>] [-AllowUnencryptedAuthentication] [-Authentication <WebAuthenticationType>] [-Credential <pscredential>] [-UseDefaultCredentials] [-CertificateThumbprint <string>] [-Certificate <X509Certificate>] [-SkipCertificateCheck] [-SslProtocol <WebSslProtocol>] [-Token <securestring>] [-UserAgent <string>] [-DisableKeepAlive] [-ConnectionTimeoutSeconds <int>] [-OperationTimeoutSeconds <int>] [-Headers <IDictionary>] [-SkipHeaderValidation] [-AllowInsecureRedirect] [-MaximumRedirection <int>] [-MaximumRetryCount <int>] [-PreserveAuthorizationOnRedirect] [-RetryIntervalSec <int>] [-PreserveHttpMethodOnRedirect] [-UnixSocket <UnixDomainSocketEndPoint>] [-Proxy <uri>] [-ProxyCredential <pscredential>] [-ProxyUseDefaultCredentials] [-Body <Object>] [-Form <IDictionary>] [-ContentType <string>] [-TransferEncoding <string>] [-InFile <string>] [-OutFile <string>] [-PassThru] [-Resume] [-SkipHttpErrorCheck] [<CommonParameters>]
Invoke-WebRequest [-Uri] <uri> -CustomMethod <string> -NoProxy [-UseBasicParsing] [-HttpVersion <version>] [-WebSession <WebRequestSession>] [-SessionVariable <string>] [-AllowUnencryptedAuthentication] [-Authentication <WebAuthenticationType>] [-Credential <pscredential>] [-UseDefaultCredentials] [-CertificateThumbprint <string>] [-Certificate <X509Certificate>] [-SkipCertificateCheck] [-SslProtocol <WebSslProtocol>] [-Token <securestring>] [-UserAgent <string>] [-DisableKeepAlive] [-ConnectionTimeoutSeconds <int>] [-OperationTimeoutSeconds <int>] [-Headers <IDictionary>] [-SkipHeaderValidation] [-AllowInsecureRedirect] [-MaximumRedirection <int>] [-MaximumRetryCount <int>] [-PreserveAuthorizationOnRedirect] [-RetryIntervalSec <int>] [-PreserveHttpMethodOnRedirect] [-UnixSocket <UnixDomainSocketEndPoint>] [-Body <Object>] [-Form <IDictionary>] [-ContentType <string>] [-TransferEncoding <string>] [-InFile <string>] [-OutFile <string>] [-PassThru] [-Resume] [-SkipHttpErrorCheck] [<CommonParameters>]
```

Alias de parámetros: -SessionVariable: SV; -ConnectionTimeoutSeconds: TimeoutSec; -CustomMethod: CM

## Join-String

```
Join-String [[-Property] <pspropertyexpression>] [[-Separator] <string>] [-OutputPrefix <string>] [-OutputSuffix <string>] [-UseCulture] [-InputObject <psobject[]>] [<CommonParameters>]
Join-String [[-Property] <pspropertyexpression>] [[-Separator] <string>] [-OutputPrefix <string>] [-OutputSuffix <string>] [-SingleQuote] [-UseCulture] [-InputObject <psobject[]>] [<CommonParameters>]
Join-String [[-Property] <pspropertyexpression>] [[-Separator] <string>] [-OutputPrefix <string>] [-OutputSuffix <string>] [-DoubleQuote] [-UseCulture] [-InputObject <psobject[]>] [<CommonParameters>]
Join-String [[-Property] <pspropertyexpression>] [[-Separator] <string>] [-OutputPrefix <string>] [-OutputSuffix <string>] [-FormatString <string>] [-UseCulture] [-InputObject <psobject[]>] [<CommonParameters>]
```

Alias de parámetros: -OutputPrefix: op; -OutputSuffix: os

## Measure-Command

```
Measure-Command [-Expression] <scriptblock> [-InputObject <psobject>] [<CommonParameters>]
```

## Measure-Object

Alias: `measure`

```
Measure-Object [[-Property] <pspropertyexpression[]>] [-InputObject <psobject>] [-StandardDeviation] [-Sum] [-AllStats] [-Average] [-Maximum] [-Minimum] [<CommonParameters>]
Measure-Object [[-Property] <pspropertyexpression[]>] [-InputObject <psobject>] [-Line] [-Word] [-Character] [-IgnoreWhiteSpace] [<CommonParameters>]
```

## New-Alias

Alias: `nal`

```
New-Alias [-Name] <string> [-Value] <string> [-Description <string>] [-Option <ScopedItemOptions>] [-PassThru] [-Scope <string>] [-Force] [-WhatIf] [-Confirm] [<CommonParameters>]
```

## New-Event

```
New-Event [-SourceIdentifier] <string> [[-Sender] <psobject>] [[-EventArguments] <psobject[]>] [[-MessageData] <psobject>] [<CommonParameters>]
```

## New-Guid

```
New-Guid [<CommonParameters>]
New-Guid [-Empty] [<CommonParameters>]
New-Guid [[-InputObject] <string>] [<CommonParameters>]
```

## New-Object

```
New-Object [-TypeName] <string> [[-ArgumentList] <Object[]>] [-Property <IDictionary>] [<CommonParameters>]
New-Object [-ComObject] <string> [-Strict] [-Property <IDictionary>] [<CommonParameters>]
```

Alias de parámetros: -ArgumentList: Args

## New-TemporaryDirectory

```
New-TemporaryDirectory [-Prefix <string>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

## New-TemporaryFile

```
New-TemporaryFile [-WhatIf] [-Confirm] [<CommonParameters>]
```

## New-TimeSpan

```
New-TimeSpan [[-Start] <datetime>] [[-End] <datetime>] [<CommonParameters>]
New-TimeSpan [-Days <int>] [-Hours <int>] [-Minutes <int>] [-Seconds <int>] [-Milliseconds <int>] [<CommonParameters>]
```

Alias de parámetros: -Start: LastWriteTime

## New-Variable

Alias: `nv`

```
New-Variable [-Name] <string> [[-Value] <Object>] [-Description <string>] [-Option <ScopedItemOptions>] [-Visibility <SessionStateEntryVisibility>] [-Force] [-PassThru] [-Scope <string>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

## Out-File

```
Out-File [-FilePath] <string> [[-Encoding] <Encoding>] [-Append] [-Force] [-NoClobber] [-Width <int>] [-NoNewline] [-InputObject <psobject>] [-WhatIf] [-Confirm] [<CommonParameters>]
Out-File [[-Encoding] <Encoding>] -LiteralPath <string> [-Append] [-Force] [-NoClobber] [-Width <int>] [-NoNewline] [-InputObject <psobject>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

Alias de parámetros: -FilePath: Path; -LiteralPath: PSPath, LP; -NoClobber: NoOverwrite

## Out-GridView

Alias: `ogv`

```
Out-GridView [-InputObject <psobject>] [-Title <string>] [-PassThru] [<CommonParameters>]
Out-GridView [-InputObject <psobject>] [-Title <string>] [-Wait] [<CommonParameters>]
Out-GridView [-InputObject <psobject>] [-Title <string>] [-OutputMode <OutputModeOption>] [<CommonParameters>]
```

## Out-Printer

```
Out-Printer [[-Name] <string>] [-InputObject <psobject>] [<CommonParameters>]
```

Alias de parámetros: -Name: PrinterName

## Out-String

```
Out-String [-Width <int>] [-NoNewline] [-InputObject <psobject>] [<CommonParameters>]
Out-String [-Stream] [-Width <int>] [-InputObject <psobject>] [<CommonParameters>]
```

## Read-Host

```
Read-Host [[-Prompt] <Object>] [-MaskInput] [<CommonParameters>]
Read-Host [[-Prompt] <Object>] [-AsSecureString] [<CommonParameters>]
```

## Register-EngineEvent

```
Register-EngineEvent [-SourceIdentifier] <string> [[-Action] <scriptblock>] [-MessageData <psobject>] [-SupportEvent] [-Forward] [-MaxTriggerCount <int>] [<CommonParameters>]
```

## Register-ObjectEvent

```
Register-ObjectEvent [-InputObject] <psobject> [-EventName] <string> [[-SourceIdentifier] <string>] [[-Action] <scriptblock>] [-MessageData <psobject>] [-SupportEvent] [-Forward] [-MaxTriggerCount <int>] [<CommonParameters>]
```

## Remove-Alias

```
Remove-Alias [-Name] <string[]> [-Scope <string>] [-Force] [<CommonParameters>]
```

## Remove-Event

```
Remove-Event [-SourceIdentifier] <string> [-WhatIf] [-Confirm] [<CommonParameters>]
Remove-Event [-EventIdentifier] <int> [-WhatIf] [-Confirm] [<CommonParameters>]
```

## Remove-PSBreakpoint

Alias: `rbp`

```
Remove-PSBreakpoint [-Breakpoint] <Breakpoint[]> [-WhatIf] [-Confirm] [<CommonParameters>]
Remove-PSBreakpoint [-Id] <int[]> [-Runspace <runspace>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

Alias de parámetros: -Runspace: RunspaceId

## Remove-TypeData

```
Remove-TypeData -TypeData <TypeData> [-WhatIf] [-Confirm] [<CommonParameters>]
Remove-TypeData [-TypeName] <string> [-WhatIf] [-Confirm] [<CommonParameters>]
Remove-TypeData -Path <string[]> [-WhatIf] [-Confirm] [<CommonParameters>]
```

## Remove-Variable

Alias: `rv`

```
Remove-Variable [-Name] <string[]> [-Include <string[]>] [-Exclude <string[]>] [-Force] [-Scope <string>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

## Select-Object

Alias: `select`

```
Select-Object [[-Property] <Object[]>] [-InputObject <psobject>] [-ExcludeProperty <string[]>] [-ExpandProperty <string>] [-Unique] [-CaseInsensitive] [-Last <int>] [-First <int>] [-Skip <int>] [-Wait] [<CommonParameters>]
Select-Object [[-Property] <Object[]>] [-InputObject <psobject>] [-ExcludeProperty <string[]>] [-ExpandProperty <string>] [-Unique] [-CaseInsensitive] [-Skip <int>] [-SkipLast <int>] [<CommonParameters>]
Select-Object [-InputObject <psobject>] [-Unique] [-CaseInsensitive] [-Wait] [-Index <int[]>] [<CommonParameters>]
Select-Object [-InputObject <psobject>] [-Unique] [-CaseInsensitive] [-SkipIndex <int[]>] [<CommonParameters>]
```

## Select-String

Alias: `sls`

```
Select-String [-Pattern] <string[]> [-Path] <string[]> [-Culture <string>] [-SimpleMatch] [-CaseSensitive] [-Quiet] [-List] [-NoEmphasis] [-Include <string[]>] [-Exclude <string[]>] [-NotMatch] [-AllMatches] [-Encoding <Encoding>] [-Context <int[]>] [<CommonParameters>]
Select-String [-Pattern] <string[]> -InputObject <psobject> [-Culture <string>] [-SimpleMatch] [-CaseSensitive] [-Quiet] [-List] [-NoEmphasis] [-Include <string[]>] [-Exclude <string[]>] [-NotMatch] [-AllMatches] [-Encoding <Encoding>] [-Context <int[]>] [<CommonParameters>]
Select-String [-Pattern] <string[]> -InputObject <psobject> -Raw [-Culture <string>] [-SimpleMatch] [-CaseSensitive] [-List] [-NoEmphasis] [-Include <string[]>] [-Exclude <string[]>] [-NotMatch] [-AllMatches] [-Encoding <Encoding>] [-Context <int[]>] [<CommonParameters>]
Select-String [-Pattern] <string[]> [-Path] <string[]> -Raw [-Culture <string>] [-SimpleMatch] [-CaseSensitive] [-List] [-NoEmphasis] [-Include <string[]>] [-Exclude <string[]>] [-NotMatch] [-AllMatches] [-Encoding <Encoding>] [-Context <int[]>] [<CommonParameters>]
Select-String [-Pattern] <string[]> -LiteralPath <string[]> [-Culture <string>] [-SimpleMatch] [-CaseSensitive] [-Quiet] [-List] [-NoEmphasis] [-Include <string[]>] [-Exclude <string[]>] [-NotMatch] [-AllMatches] [-Encoding <Encoding>] [-Context <int[]>] [<CommonParameters>]
Select-String [-Pattern] <string[]> -LiteralPath <string[]> -Raw [-Culture <string>] [-SimpleMatch] [-CaseSensitive] [-List] [-NoEmphasis] [-Include <string[]>] [-Exclude <string[]>] [-NotMatch] [-AllMatches] [-Encoding <Encoding>] [-Context <int[]>] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP

## Select-Xml

```
Select-Xml [-XPath] <string> [-Xml] <XmlNode[]> [-Namespace <hashtable>] [<CommonParameters>]
Select-Xml [-XPath] <string> [-Path] <string[]> [-Namespace <hashtable>] [<CommonParameters>]
Select-Xml [-XPath] <string> -LiteralPath <string[]> [-Namespace <hashtable>] [<CommonParameters>]
Select-Xml [-XPath] <string> -Content <string[]> [-Namespace <hashtable>] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP; -Xml: Node

## Send-MailMessage

```
Send-MailMessage [-To] <string[]> [[-Subject] <string>] [[-Body] <string>] [[-SmtpServer] <string>] -From <string> [-Attachments <string[]>] [-Bcc <string[]>] [-BodyAsHtml] [-Encoding <Encoding>] [-Cc <string[]>] [-DeliveryNotificationOption <DeliveryNotificationOptions>] [-Priority <MailPriority>] [-ReplyTo <string[]>] [-Credential <pscredential>] [-UseSsl] [-Port <int>] [<CommonParameters>]
```

Alias de parámetros: -Attachments: PsPath; -BodyAsHtml: BAH; -Encoding: BE; -DeliveryNotificationOption: DNO; -SmtpServer: ComputerName; -Subject: sub

## Set-Alias

Alias: `sal`

```
Set-Alias [-Name] <string> [-Value] <string> [-Description <string>] [-Option <ScopedItemOptions>] [-PassThru] [-Scope <string>] [-Force] [-WhatIf] [-Confirm] [<CommonParameters>]
```

## Set-Date

```
Set-Date [-Date] <datetime> [-DisplayHint <DisplayHintType>] [-WhatIf] [-Confirm] [<CommonParameters>]
Set-Date [-Adjust] <timespan> [-DisplayHint <DisplayHintType>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

## Set-MarkdownOption

```
Set-MarkdownOption [-Header1Color <string>] [-Header2Color <string>] [-Header3Color <string>] [-Header4Color <string>] [-Header5Color <string>] [-Header6Color <string>] [-Code <string>] [-ImageAltTextForegroundColor <string>] [-LinkForegroundColor <string>] [-ItalicsForegroundColor <string>] [-BoldForegroundColor <string>] [-PassThru] [<CommonParameters>]
Set-MarkdownOption -Theme <string> [-PassThru] [<CommonParameters>]
Set-MarkdownOption [-InputObject] <psobject> [-PassThru] [<CommonParameters>]
```

## Set-PSBreakpoint

Alias: `sbp`

```
Set-PSBreakpoint [-Script] <string[]> [-Line] <int[]> [[-Column] <int>] [-Action <scriptblock>] [-Runspace <runspace>] [<CommonParameters>]
Set-PSBreakpoint [[-Script] <string[]>] -Command <string[]> [-Action <scriptblock>] [-Runspace <runspace>] [<CommonParameters>]
Set-PSBreakpoint [[-Script] <string[]>] -Variable <string[]> [-Action <scriptblock>] [-Mode <VariableAccessMode>] [-Runspace <runspace>] [<CommonParameters>]
```

Alias de parámetros: -Command: C; -Variable: V

## Set-TraceSource

```
Set-TraceSource [-Name] <string[]> [[-Option] <PSTraceSourceOptions>] [-ListenerOption <TraceOptions>] [-FilePath <string>] [-Force] [-Debugger] [-PSHost] [-PassThru] [<CommonParameters>]
Set-TraceSource [-Name] <string[]> [-RemoveListener <string[]>] [<CommonParameters>]
Set-TraceSource [-Name] <string[]> [-RemoveFileListener <string[]>] [<CommonParameters>]
```

Alias de parámetros: -FilePath: PSPath, Path

## Set-Variable

Alias: `set`, `sv`

```
Set-Variable [-Name] <string[]> [[-Value] <Object>] [-Include <string[]>] [-Exclude <string[]>] [-Description <string>] [-Option <ScopedItemOptions>] [-Force] [-Visibility <SessionStateEntryVisibility>] [-PassThru] [-Append] [-Scope <string>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

## Show-Command

Alias: `shcm`

```
Show-Command [[-Name] <string>] [-Height <double>] [-Width <double>] [-NoCommonParameter] [-ErrorPopup] [-PassThru] [<CommonParameters>]
```

Alias de parámetros: -Name: CommandName

## Show-Markdown

```
Show-Markdown [-Path] <string[]> [-UseBrowser] [<CommonParameters>]
Show-Markdown -InputObject <psobject> [-UseBrowser] [<CommonParameters>]
Show-Markdown -LiteralPath <string[]> [-UseBrowser] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP

## Sort-Object

Alias: `sort`

```
Sort-Object [[-Property] <Object[]>] [-Stable] [-Descending] [-Unique] [-InputObject <psobject>] [-Culture <string>] [-CaseSensitive] [<CommonParameters>]
Sort-Object [[-Property] <Object[]>] -Top <int> [-Descending] [-Unique] [-InputObject <psobject>] [-Culture <string>] [-CaseSensitive] [<CommonParameters>]
Sort-Object [[-Property] <Object[]>] -Bottom <int> [-Descending] [-Unique] [-InputObject <psobject>] [-Culture <string>] [-CaseSensitive] [<CommonParameters>]
```

## Start-Sleep

Alias: `sleep`

```
Start-Sleep [-Seconds] <double> [<CommonParameters>]
Start-Sleep -Milliseconds <int> [<CommonParameters>]
Start-Sleep [-Duration] <timespan> [<CommonParameters>]
```

Alias de parámetros: -Milliseconds: ms; -Duration: ts

## Tee-Object

Alias: `tee`

```
Tee-Object [-FilePath] <string> [-InputObject <psobject>] [-Append] [-Encoding <Encoding>] [<CommonParameters>]
Tee-Object -LiteralPath <string> [-InputObject <psobject>] [-Encoding <Encoding>] [<CommonParameters>]
Tee-Object -Variable <string> [-InputObject <psobject>] [<CommonParameters>]
```

Alias de parámetros: -FilePath: Path; -LiteralPath: PSPath, LP

## Test-Json

```
Test-Json [-Json] <string> [-Options <string[]>] [-FetchExternalReference] [<CommonParameters>]
Test-Json [-Json] <string> [-Schema] <string> [-Options <string[]>] [-FetchExternalReference] [<CommonParameters>]
Test-Json [-Json] <string> [-SchemaFile] <string> [-Options <string[]>] [-FetchExternalReference] [<CommonParameters>]
Test-Json [-Path] <string> [-Options <string[]>] [-FetchExternalReference] [<CommonParameters>]
Test-Json [-Path] <string> [-Schema] <string> [-Options <string[]>] [-FetchExternalReference] [<CommonParameters>]
Test-Json [-Path] <string> [-SchemaFile] <string> [-Options <string[]>] [-FetchExternalReference] [<CommonParameters>]
Test-Json [-LiteralPath] <string> [-Options <string[]>] [-FetchExternalReference] [<CommonParameters>]
Test-Json [-LiteralPath] <string> [-Schema] <string> [-Options <string[]>] [-FetchExternalReference] [<CommonParameters>]
Test-Json [-LiteralPath] <string> [-SchemaFile] <string> [-Options <string[]>] [-FetchExternalReference] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP

## Trace-Command

```
Trace-Command [-Name] <string[]> [-Expression] <scriptblock> [[-Option] <PSTraceSourceOptions>] [-InputObject <psobject>] [-ListenerOption <TraceOptions>] [-FilePath <string>] [-Force] [-Debugger] [-PSHost] [<CommonParameters>]
Trace-Command [-Name] <string[]> [-Command] <string> [[-Option] <PSTraceSourceOptions>] [-InputObject <psobject>] [-ArgumentList <Object[]>] [-ListenerOption <TraceOptions>] [-FilePath <string>] [-Force] [-Debugger] [-PSHost] [<CommonParameters>]
```

Alias de parámetros: -ArgumentList: Args; -FilePath: PSPath, Path

## Unblock-File

```
Unblock-File [-Path] <string[]> [-WhatIf] [-Confirm] [<CommonParameters>]
Unblock-File -LiteralPath <string[]> [-WhatIf] [-Confirm] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP

## Unregister-Event

```
Unregister-Event [-SourceIdentifier] <string> [-Force] [-WhatIf] [-Confirm] [<CommonParameters>]
Unregister-Event [-SubscriptionId] <int> [-Force] [-WhatIf] [-Confirm] [<CommonParameters>]
```

## Update-FormatData

```
Update-FormatData [[-AppendPath] <string[]>] [-PrependPath <string[]>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

Alias de parámetros: -AppendPath: PSPath, Path

## Update-List

```
Update-List [[-Property] <string>] [-Add <Object[]>] [-Remove <Object[]>] [-InputObject <psobject>] [<CommonParameters>]
Update-List [[-Property] <string>] -Replace <Object[]> [-InputObject <psobject>] [<CommonParameters>]
```

## Update-TypeData

```
Update-TypeData [[-AppendPath] <string[]>] [-PrependPath <string[]>] [-WhatIf] [-Confirm] [<CommonParameters>]
Update-TypeData -TypeName <string> [-MemberType <PSMemberTypes>] [-MemberName <string>] [-Value <Object>] [-SecondValue <Object>] [-TypeConverter <type>] [-TypeAdapter <type>] [-SerializationMethod <string>] [-TargetTypeForDeserialization <type>] [-SerializationDepth <int>] [-DefaultDisplayProperty <string>] [-InheritPropertySerializationSet <bool>] [-StringSerializationSource <string>] [-DefaultDisplayPropertySet <string[]>] [-DefaultKeyPropertySet <string[]>] [-PropertySerializationSet <string[]>] [-Force] [-WhatIf] [-Confirm] [<CommonParameters>]
Update-TypeData [-TypeData] <TypeData[]> [-Force] [-WhatIf] [-Confirm] [<CommonParameters>]
```

Alias de parámetros: -AppendPath: PSPath, Path

## Wait-Debugger

```
Wait-Debugger [<CommonParameters>]
```

## Wait-Event

```
Wait-Event [[-SourceIdentifier] <string>] [-Timeout <int>] [<CommonParameters>]
```

Alias de parámetros: -Timeout: TimeoutSec

## Write-Debug

```
Write-Debug [-Message] <string> [<CommonParameters>]
```

Alias de parámetros: -Message: Msg

## Write-Error

```
Write-Error [-Message] <string> [-Category <ErrorCategory>] [-ErrorId <string>] [-TargetObject <Object>] [-RecommendedAction <string>] [-CategoryActivity <string>] [-CategoryReason <string>] [-CategoryTargetName <string>] [-CategoryTargetType <string>] [<CommonParameters>]
Write-Error [-Exception] <Exception> [-Message <string>] [-Category <ErrorCategory>] [-ErrorId <string>] [-TargetObject <Object>] [-RecommendedAction <string>] [-CategoryActivity <string>] [-CategoryReason <string>] [-CategoryTargetName <string>] [-CategoryTargetType <string>] [<CommonParameters>]
Write-Error [-ErrorRecord] <ErrorRecord> [-RecommendedAction <string>] [-CategoryActivity <string>] [-CategoryReason <string>] [-CategoryTargetName <string>] [-CategoryTargetType <string>] [<CommonParameters>]
```

Alias de parámetros: -Message: Msg; -CategoryActivity: Activity; -CategoryReason: Reason; -CategoryTargetName: TargetName; -CategoryTargetType: TargetType

## Write-Host

```
Write-Host [[-Object] <Object>] [-NoNewline] [-Separator <Object>] [-ForegroundColor <ConsoleColor>] [-BackgroundColor <ConsoleColor>] [<CommonParameters>]
```

Alias de parámetros: -Object: Msg, Message

## Write-Information

```
Write-Information [-MessageData] <Object> [[-Tags] <string[]>] [<CommonParameters>]
```

Alias de parámetros: -MessageData: Msg, Message

## Write-Output

Alias: `echo`, `write`

```
Write-Output [-InputObject] <psobject> [-NoEnumerate] [<CommonParameters>]
```

## Write-Progress

```
Write-Progress [[-Activity] <string>] [[-Status] <string>] [[-Id] <int>] [-PercentComplete <int>] [-SecondsRemaining <int>] [-CurrentOperation <string>] [-ParentId <int>] [-Completed] [-SourceId <int>] [<CommonParameters>]
```

## Write-Verbose

```
Write-Verbose [-Message] <string> [<CommonParameters>]
```

Alias de parámetros: -Message: Msg

## Write-Warning

```
Write-Warning [-Message] <string> [<CommonParameters>]
```

Alias de parámetros: -Message: Msg
