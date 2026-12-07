# Microsoft.PowerShell.Security

Sintaxis generada con `Get-Command` en PowerShell 7.7.0, Windows 11, ubicación `C:\`. Parámetros comunes y convenciones: `../sintaxis.md`.

Comandos (15): ConvertFrom-SecureString, ConvertTo-SecureString, Get-Acl, Get-AuthenticodeSignature, Get-CmsMessage, Get-Credential, Get-ExecutionPolicy, Get-PfxCertificate, New-FileCatalog, Protect-CmsMessage, Set-Acl, Set-AuthenticodeSignature, Set-ExecutionPolicy, Test-FileCatalog, Unprotect-CmsMessage

## ConvertFrom-SecureString

```
ConvertFrom-SecureString [-SecureString] <securestring> [[-SecureKey] <securestring>] [<CommonParameters>]
ConvertFrom-SecureString [-SecureString] <securestring> [-AsPlainText] [<CommonParameters>]
ConvertFrom-SecureString [-SecureString] <securestring> [-Key <byte[]>] [<CommonParameters>]
```

## ConvertTo-SecureString

```
ConvertTo-SecureString [-String] <string> [[-SecureKey] <securestring>] [<CommonParameters>]
ConvertTo-SecureString [-String] <string> [-AsPlainText] [-Force] [<CommonParameters>]
ConvertTo-SecureString [-String] <string> [-Key <byte[]>] [<CommonParameters>]
```

## Get-Acl

```
Get-Acl [[-Path] <string[]>] [-Audit] [-Filter <string>] [-Include <string[]>] [-Exclude <string[]>] [<CommonParameters>]
Get-Acl -InputObject <psobject> [-Audit] [-Filter <string>] [-Include <string[]>] [-Exclude <string[]>] [<CommonParameters>]
Get-Acl [-LiteralPath <string[]>] [-Audit] [-Filter <string>] [-Include <string[]>] [-Exclude <string[]>] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP

## Get-AuthenticodeSignature

```
Get-AuthenticodeSignature [-FilePath] <string[]> [<CommonParameters>]
Get-AuthenticodeSignature -LiteralPath <string[]> [<CommonParameters>]
Get-AuthenticodeSignature -SourcePathOrExtension <string[]> -Content <byte[]> [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP

## Get-CmsMessage

```
Get-CmsMessage [-Content] <string> [<CommonParameters>]
Get-CmsMessage [-Path] <string> [<CommonParameters>]
Get-CmsMessage [-LiteralPath] <string> [<CommonParameters>]
```

## Get-Credential

```
Get-Credential [[-Credential] <pscredential>] [<CommonParameters>]
Get-Credential [[-UserName] <string>] [-Message <string>] [-Title <string>] [<CommonParameters>]
```

## Get-ExecutionPolicy

```
Get-ExecutionPolicy [[-Scope] <ExecutionPolicyScope>] [-List] [<CommonParameters>]
```

## Get-PfxCertificate

```
Get-PfxCertificate [-FilePath] <string[]> [-Password <securestring>] [-NoPromptForPassword] [<CommonParameters>]
Get-PfxCertificate -LiteralPath <string[]> [-Password <securestring>] [-NoPromptForPassword] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP

## New-FileCatalog

```
New-FileCatalog [-CatalogFilePath] <string> [[-Path] <string[]>] [-CatalogVersion <int>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

## Protect-CmsMessage

```
Protect-CmsMessage [-To] <CmsMessageRecipient[]> [-Content] <psobject> [[-OutFile] <string>] [<CommonParameters>]
Protect-CmsMessage [-To] <CmsMessageRecipient[]> [-Path] <string> [[-OutFile] <string>] [<CommonParameters>]
Protect-CmsMessage [-To] <CmsMessageRecipient[]> [-LiteralPath] <string> [[-OutFile] <string>] [<CommonParameters>]
```

## Set-Acl

```
Set-Acl [-Path] <string[]> [-AclObject] <Object> [-ClearCentralAccessPolicy] [-Passthru] [-Filter <string>] [-Include <string[]>] [-Exclude <string[]>] [-WhatIf] [-Confirm] [<CommonParameters>]
Set-Acl [-InputObject] <psobject> [-AclObject] <Object> [-Passthru] [-Filter <string>] [-Include <string[]>] [-Exclude <string[]>] [-WhatIf] [-Confirm] [<CommonParameters>]
Set-Acl [-AclObject] <Object> -LiteralPath <string[]> [-ClearCentralAccessPolicy] [-Passthru] [-Filter <string>] [-Include <string[]>] [-Exclude <string[]>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP

## Set-AuthenticodeSignature

```
Set-AuthenticodeSignature [-FilePath] <string[]> [-Certificate] <X509Certificate2> [-IncludeChain <string>] [-TimestampServer <string>] [-HashAlgorithm <string>] [-Force] [-WhatIf] [-Confirm] [<CommonParameters>]
Set-AuthenticodeSignature [-Certificate] <X509Certificate2> -LiteralPath <string[]> [-IncludeChain <string>] [-TimestampServer <string>] [-HashAlgorithm <string>] [-Force] [-WhatIf] [-Confirm] [<CommonParameters>]
Set-AuthenticodeSignature [-Certificate] <X509Certificate2> -SourcePathOrExtension <string[]> -Content <byte[]> [-IncludeChain <string>] [-TimestampServer <string>] [-HashAlgorithm <string>] [-Force] [-WhatIf] [-Confirm] [<CommonParameters>]
```

Alias de parámetros: -LiteralPath: PSPath, LP

## Set-ExecutionPolicy

```
Set-ExecutionPolicy [-ExecutionPolicy] <ExecutionPolicy> [[-Scope] <ExecutionPolicyScope>] [-Force] [-WhatIf] [-Confirm] [<CommonParameters>]
```

## Test-FileCatalog

```
Test-FileCatalog [-CatalogFilePath] <string> [[-Path] <string[]>] [-Detailed] [-FilesToSkip <string[]>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

## Unprotect-CmsMessage

```
Unprotect-CmsMessage [-EventLogRecord] <EventLogRecord> [[-To] <CmsMessageRecipient[]>] [-IncludeContext] [<CommonParameters>]
Unprotect-CmsMessage [-Content] <string> [[-To] <CmsMessageRecipient[]>] [-IncludeContext] [<CommonParameters>]
Unprotect-CmsMessage [-Path] <string> [[-To] <CmsMessageRecipient[]>] [-IncludeContext] [<CommonParameters>]
Unprotect-CmsMessage [-LiteralPath] <string> [[-To] <CmsMessageRecipient[]>] [-IncludeContext] [<CommonParameters>]
```
