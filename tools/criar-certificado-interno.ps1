<#
    Cria um certificado de assinatura de código INTERNO (autoassinado) para a sua empresa/rede.

    Para que serve:
      - assinar o MonitorTemperatura.exe e o MSI com o seu nome;
      - nas máquinas onde o arquivo .cer gerado for instalado como confiável (manualmente ou por GPO),
        o Windows mostra o editor como verificado.

    Limitação importante:
      - NÃO remove o aviso do SmartScreen em computadores que não confiem nesse certificado.
        Para isso é preciso um certificado emitido por uma autoridade certificadora pública
        (ver a documentação técnica, seção "Assinatura digital").

    Uso (PowerShell como administrador):
      .\criar-certificado-interno.ps1 -Nome "Minha Empresa"
      .\criar-certificado-interno.ps1 -Nome "Minha Empresa" -ConfiarNesteComputador
#>
param(
    [Parameter(Mandatory = $true)][string]$Nome,
    [int]$Anos = 5,
    [switch]$ConfiarNesteComputador
)

$cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject "CN=$Nome" -KeyAlgorithm RSA -KeyLength 3072 `
    -HashAlgorithm SHA256 -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddYears($Anos)

$pasta = Split-Path -Parent $MyInvocation.MyCommand.Path
$cer = Join-Path $pasta "$($Nome -replace '[^\w\-]', '_')_assinatura.cer"
Export-Certificate -Cert $cert -FilePath $cer -Type CERT | Out-Null

if ($ConfiarNesteComputador) {
    # Autoridades raiz confiáveis + Editores confiáveis da máquina
    Import-Certificate -FilePath $cer -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
    Import-Certificate -FilePath $cer -CertStoreLocation Cert:\LocalMachine\TrustedPublisher | Out-Null
}

[Environment]::SetEnvironmentVariable('MONITOR_CERT_THUMBPRINT', $cert.Thumbprint, 'User')

Write-Host ""
Write-Host "Certificado criado:  $($cert.Subject)"
Write-Host "Thumbprint:          $($cert.Thumbprint)"
Write-Host "Válido até:          $($cert.NotAfter)"
Write-Host "Arquivo público:     $cer"
Write-Host ""
Write-Host "A variável MONITOR_CERT_THUMBPRINT foi definida: as próximas compilações já saem assinadas"
Write-Host "(feche e abra de novo o VS Code ou o terminal)."
Write-Host "Para outras máquinas confiarem, instale o .cer em 'Autoridades de Certificação Raiz Confiáveis'"
Write-Host "e 'Editores Confiáveis' (manualmente ou por GPO)."
