# PowerShell 7. The key stays outside the repository and release folder.
param([Parameter(Mandatory)][string]$KeyPath,[Parameter(Mandatory)][string]$ZipPath,[Parameter(Mandatory)][version]$Version)
$ErrorActionPreference='Stop'
$key=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes((Resolve-Path $KeyPath)), $null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
$rsa=[Security.Cryptography.RSA]::Create()
try{
 $n=0
 $rsa.ImportRSAPrivateKey($key,[ref]$n)
 $hash=(Get-FileHash -LiteralPath $ZipPath -Algorithm SHA256).Hash.ToLowerInvariant()
 $message=$Version.ToString(3)+' '+$hash
 $signature=$rsa.SignData([Text.Encoding]::ASCII.GetBytes('v2client/windows-x64 '+$message),[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
 Set-Content -LiteralPath (Join-Path (Split-Path (Resolve-Path $ZipPath)) 'update.txt') -Value ($message+' '+[Convert]::ToBase64String($signature)) -Encoding ascii
}finally{[Array]::Clear($key,0,$key.Length);$rsa.Dispose()}

