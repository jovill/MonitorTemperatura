<#
    Assina digitalmente um arquivo (.exe ou .msi) com um certificado de assinatura de código.

    Chamado automaticamente pela compilação quando a variável de ambiente MONITOR_CERT_THUMBPRINT
    contém a impressão digital (thumbprint) de um certificado instalado no Windows:
        setx MONITOR_CERT_THUMBPRINT 0123456789ABCDEF...

    O certificado precisa estar em "Pessoal" (Cert:\CurrentUser\My ou Cert:\LocalMachine\My),
    com chave privada. Funciona com certificados comprados (OV/EV) e com o certificado interno
    criado por criar-certificado-interno.ps1.

    O carimbo de tempo (timestamp) mantém a assinatura válida mesmo depois que o certificado vencer.
#>
param(
    [Parameter(Mandatory = $true)][string]$Arquivo,
    [Parameter(Mandatory = $true)][string]$Thumbprint,
    [string]$ServidorCarimbo = 'http://timestamp.digicert.com'
)

$Thumbprint = ($Thumbprint -replace '\s', '').ToUpperInvariant()
$cert = Get-ChildItem Cert:\CurrentUser\My, Cert:\LocalMachine\My -CodeSigningCert -ErrorAction SilentlyContinue |
    Where-Object { $_.Thumbprint -eq $Thumbprint -and $_.HasPrivateKey } |
    Select-Object -First 1

if (-not $cert) {
    Write-Error "Certificado de assinatura $Thumbprint não encontrado (ou sem chave privada) em Pessoal."
    exit 1
}
if (-not (Test-Path $Arquivo)) {
    Write-Error "Arquivo não encontrado: $Arquivo"
    exit 1
}

$resultado = $null
try {
    $resultado = Set-AuthenticodeSignature -FilePath $Arquivo -Certificate $cert -HashAlgorithm SHA256 `
        -TimestampServer $ServidorCarimbo -ErrorAction Stop
} catch {
    Write-Warning "Carimbo de tempo indisponível ($ServidorCarimbo); assinando sem carimbo."
}
if (-not $resultado -or -not $resultado.SignerCertificate) {
    $resultado = Set-AuthenticodeSignature -FilePath $Arquivo -Certificate $cert -HashAlgorithm SHA256
}

if (-not $resultado.SignerCertificate) {
    Write-Error "Falha ao assinar ${Arquivo}: $($resultado.StatusMessage)"
    exit 1
}

# Status "Valid" = certificado confiável neste computador; "UnknownError" = assinado, mas a cadeia
# do certificado não é confiável aqui (normal para certificado interno ainda não distribuído).
Write-Host "Assinado: $Arquivo  [$($resultado.Status)]  $($cert.Subject)"
exit 0
