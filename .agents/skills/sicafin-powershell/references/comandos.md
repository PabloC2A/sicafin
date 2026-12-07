# Cmdlets y temas de PowerShell 7.7

Generado desde `reference/7.7` de https://github.com/MicrosoftDocs/PowerShell-Docs. Para cada uno: `Get-Help <nombre>` o `https://learn.microsoft.com/en-us/powershell/module/<módulo>/<nombre>?view=powershell-7.7`.

En Windows 11 existen todos salvo `Switch-Process` (solo no Windows). `Clear-Host` y `TabExpansion2` son funciones sin módulo.

## Cmdlets y funciones por módulo

### CimCmdlets (12)
`Get-CimAssociatedInstance`, `Get-CimClass`, `Get-CimInstance`, `Get-CimSession`, `Invoke-CimMethod`, `New-CimInstance`, `New-CimSession`, `New-CimSessionOption`, `Register-CimIndicationEvent`, `Remove-CimInstance`, `Remove-CimSession`, `Set-CimInstance`

### Microsoft.PowerShell.Archive (2)
`Compress-Archive`, `Expand-Archive`

### Microsoft.PowerShell.Core (63)
`Add-History`, `Clear-History`, `Clear-Host`, `Connect-PSSession`, `Debug-Job`, `Disable-ExperimentalFeature`, `Disable-PSRemoting`, `Disable-PSSessionConfiguration`, `Disconnect-PSSession`, `Enable-ExperimentalFeature`, `Enable-PSRemoting`, `Enable-PSSessionConfiguration`, `Enter-PSHostProcess`, `Enter-PSSession`, `Exit-PSHostProcess`, `Exit-PSSession`, `Export-ModuleMember`, `ForEach-Object`, `Get-Command`, `Get-ExperimentalFeature`, `Get-Help`, `Get-History`, `Get-Job`, `Get-Module`, `Get-PSHostProcessInfo`, `Get-PSSession`, `Get-PSSessionCapability`, `Get-PSSessionConfiguration`, `Get-PSSubsystem`, `Import-Module`, `Invoke-Command`, `Invoke-History`, `New-Module`, `New-ModuleManifest`, `New-PSRoleCapabilityFile`, `New-PSSession`, `New-PSSessionConfigurationFile`, `New-PSSessionOption`, `New-PSTransportOption`, `Out-Default`, `Out-Host`, `Out-Null`, `Receive-Job`, `Receive-PSSession`, `Register-ArgumentCompleter`, `Register-PSSessionConfiguration`, `Remove-Job`, `Remove-Module`, `Remove-PSSession`, `Save-Help`, `Set-PSDebug`, `Set-PSSessionConfiguration`, `Set-StrictMode`, `Start-Job`, `Stop-Job`, `Switch-Process`, `TabExpansion2`, `Test-ModuleManifest`, `Test-PSSessionConfigurationFile`, `Unregister-PSSessionConfiguration`, `Update-Help`, `Wait-Job`, `Where-Object`

### Microsoft.PowerShell.Diagnostics (3)
`Get-Counter`, `Get-WinEvent`, `New-WinEvent`

### Microsoft.PowerShell.Host (2)
`Start-Transcript`, `Stop-Transcript`

### Microsoft.PowerShell.Management (61)
`Add-Content`, `Clear-Content`, `Clear-Item`, `Clear-ItemProperty`, `Clear-RecycleBin`, `Convert-Path`, `Copy-Item`, `Copy-ItemProperty`, `Debug-Process`, `Get-ChildItem`, `Get-Clipboard`, `Get-ComputerInfo`, `Get-Content`, `Get-HotFix`, `Get-Item`, `Get-ItemProperty`, `Get-ItemPropertyValue`, `Get-Location`, `Get-Process`, `Get-PSDrive`, `Get-PSProvider`, `Get-Service`, `Get-TimeZone`, `Invoke-Item`, `Join-Path`, `Move-Item`, `Move-ItemProperty`, `New-Item`, `New-ItemProperty`, `New-PSDrive`, `New-Service`, `Pop-Location`, `Push-Location`, `Remove-Item`, `Remove-ItemProperty`, `Remove-PSDrive`, `Remove-Service`, `Rename-Computer`, `Rename-Item`, `Rename-ItemProperty`, `Resolve-Path`, `Restart-Computer`, `Restart-Service`, `Resume-Service`, `Set-Clipboard`, `Set-Content`, `Set-Item`, `Set-ItemProperty`, `Set-Location`, `Set-Service`, `Set-TimeZone`, `Split-Path`, `Start-Process`, `Start-Service`, `Stop-Computer`, `Stop-Process`, `Stop-Service`, `Suspend-Service`, `Test-Connection`, `Test-Path`, `Wait-Process`

### Microsoft.PowerShell.Security (15)
`ConvertFrom-SecureString`, `ConvertTo-SecureString`, `Get-Acl`, `Get-AuthenticodeSignature`, `Get-CmsMessage`, `Get-Credential`, `Get-ExecutionPolicy`, `Get-PfxCertificate`, `New-FileCatalog`, `Protect-CmsMessage`, `Set-Acl`, `Set-AuthenticodeSignature`, `Set-ExecutionPolicy`, `Test-FileCatalog`, `Unprotect-CmsMessage`

### Microsoft.PowerShell.ThreadJob (1)
`Start-ThreadJob`

### Microsoft.PowerShell.Utility (119)
`Add-Member`, `Add-Type`, `Clear-Variable`, `Compare-Object`, `ConvertFrom-CliXml`, `ConvertFrom-Csv`, `ConvertFrom-Json`, `ConvertFrom-Markdown`, `ConvertFrom-SddlString`, `ConvertFrom-StringData`, `ConvertTo-CliXml`, `ConvertTo-Csv`, `ConvertTo-Html`, `ConvertTo-Json`, `ConvertTo-Xml`, `Debug-Runspace`, `Disable-PSBreakpoint`, `Disable-RunspaceDebug`, `Enable-PSBreakpoint`, `Enable-RunspaceDebug`, `Export-Alias`, `Export-Clixml`, `Export-Csv`, `Export-FormatData`, `Export-PSSession`, `Format-Custom`, `Format-Hex`, `Format-List`, `Format-Table`, `Format-Wide`, `Get-Alias`, `Get-Culture`, `Get-Date`, `Get-Error`, `Get-Event`, `Get-EventSubscriber`, `Get-FileHash`, `Get-FormatData`, `Get-Host`, `Get-MarkdownOption`, `Get-Member`, `Get-PSBreakpoint`, `Get-PSCallStack`, `Get-Random`, `Get-Runspace`, `Get-RunspaceDebug`, `Get-SecureRandom`, `Get-TraceSource`, `Get-TypeData`, `Get-UICulture`, `Get-Unique`, `Get-Uptime`, `Get-Variable`, `Get-Verb`, `Group-Object`, `Import-Alias`, `Import-Clixml`, `Import-Csv`, `Import-LocalizedData`, `Import-PowerShellDataFile`, `Import-PSSession`, `Invoke-Expression`, `Invoke-RestMethod`, `Invoke-WebRequest`, `Join-String`, `Measure-Command`, `Measure-Object`, `New-Alias`, `New-Event`, `New-Guid`, `New-Object`, `New-TemporaryDirectory`, `New-TemporaryFile`, `New-TimeSpan`, `New-Variable`, `Out-File`, `Out-GridView`, `Out-Printer`, `Out-String`, `Read-Host`, `Register-EngineEvent`, `Register-ObjectEvent`, `Remove-Alias`, `Remove-Event`, `Remove-PSBreakpoint`, `Remove-TypeData`, `Remove-Variable`, `Select-Object`, `Select-String`, `Select-Xml`, `Send-MailMessage`, `Set-Alias`, `Set-Date`, `Set-MarkdownOption`, `Set-PSBreakpoint`, `Set-TraceSource`, `Set-Variable`, `Show-Command`, `Show-Markdown`, `Sort-Object`, `Start-Sleep`, `Tee-Object`, `Test-Json`, `Trace-Command`, `Unblock-File`, `Unregister-Event`, `Update-FormatData`, `Update-List`, `Update-TypeData`, `Wait-Debugger`, `Wait-Event`, `Write-Debug`, `Write-Error`, `Write-Host`, `Write-Information`, `Write-Output`, `Write-Progress`, `Write-Verbose`, `Write-Warning`

### Microsoft.WSMan.Management (13)
`Connect-WSMan`, `Disable-WSManCredSSP`, `Disconnect-WSMan`, `Enable-WSManCredSSP`, `Get-WSManCredSSP`, `Get-WSManInstance`, `Invoke-WSManAction`, `New-WSManInstance`, `New-WSManSessionOption`, `Remove-WSManInstance`, `Set-WSManInstance`, `Set-WSManQuickConfig`, `Test-WSMan`

### PSDiagnostics (10)
`Disable-PSTrace`, `Disable-PSWSManCombinedTrace`, `Disable-WSManTrace`, `Enable-PSTrace`, `Enable-PSWSManCombinedTrace`, `Enable-WSManTrace`, `Get-LogProperties`, `Set-LogProperties`, `Start-Trace`, `Stop-Trace`

### PSReadLine (6)
`Get-PSReadLineKeyHandler`, `Get-PSReadLineOption`, `PSConsoleHostReadLine`, `Remove-PSReadLineKeyHandler`, `Set-PSReadLineKeyHandler`, `Set-PSReadLineOption`

## Temas `about_` (153)

### Lenguaje: valores y tipos
Arrays, Booleans, Hash_Tables, Numeric_Literals, Objects, Object_Creation, PSCustomObject, Properties, Methods, Intrinsic_Members, Member-Access_Enumeration, Calculated_Properties, Calling_Generic_Methods, Type_Accelerators, Type_Conversion, Types.ps1xml, Format.ps1xml, Enum, Variables, Automatic_Variables, Preference_Variables, Environment_Variables, PSItem, Scopes, Ref, Hidden

### Operadores y sintaxis
Operators, Operator_Precedence, Arithmetic_Operators, Assignment_Operators, Comparison_Operators, Logical_Operators, Type_Operators, Pipeline_Chain_Operators, Redirection, Split, Join, Wildcards, Regular_Expressions, Quoting_Rules, Special_Characters, Parsing, Comments, Reserved_Words, Language_Keywords, Case-Sensitivity, Path_Syntax, Command_Syntax, Simplified_Syntax, Command_Precedence, Splatting

### Control de flujo y errores
If, Switch, For, Foreach, While, Do, Break, Continue, Return, Throw, Try_Catch_Finally, Trap, Error_Handling, Pipelines, Output_Streams, Debuggers

### Funciones, clases y scripts
Functions, Functions_Advanced, Functions_Advanced_Methods, Functions_Advanced_Parameters, Functions_Argument_Completion, Functions_CmdletBindingAttribute, Functions_OutputTypeAttribute, Parameters, Parameters_Default_Values, Parameter_Binding, Parameter_Sets, CommonParameters, Script_Blocks, Scripts, Requires, Using, Comment_Based_Help, Script_Internationalization, Data_Files, Data_Sections, Classes, Classes_Constructors, Classes_Inheritance, Classes_Methods, Classes_Properties, Modules, Module_Manifests, PSModulePath, Built-in_Functions, Signing

### Proveedores
Providers, Alias_Provider, Certificate_Provider, Environment_Provider, FileSystem_Provider, Function_Provider, Registry_Provider, Variable_Provider, WSMan_Provider, Locations, Core_Commands

### Trabajos y remoto
Jobs, Job_Details, Thread_Jobs, Remote, Remote_Requirements, Remote_Troubleshooting, Remote_Variables, Remote_Output, Remote_Jobs, Remote_Disconnected_Sessions, PSSessions, PSSession_Details, Session_Configurations, Session_Configuration_Files, CimSession, WMI, WQL, WS-Management_Cmdlets

### Consola, configuración y entorno
Pwsh, PowerShell_Config, PowerShell_Editions, Windows_PowerShell_Compatibility, Profiles, Prompts, History, Aliases, Tab_Expansion, Line_Editing, PSReadLine, PSReadLine_Functions, PSReadLine_Release_Notes, PSConsoleHostReadLine, ANSI_Terminals, Character_Encoding, Execution_Policies, Language_Modes, Group_Policy_Settings, Logging_Windows, Logging_Non-Windows, Telemetry, Update_Notifications, Updatable_Help, Experimental_Features, PackageManagement, Run_With_PowerShell
