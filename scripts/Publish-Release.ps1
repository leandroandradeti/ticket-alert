param(
    [string]$Version = "1.0.0",
    [string]$CertificateThumbprint,
    [string]$SignToolPath
)

$ErrorActionPreference = "Stop"
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repositoryRoot "ticket-alert\ticket-alert.csproj"
$publishPath = Join-Path $repositoryRoot "artifacts\publish\win-x64"
$releasePath = Join-Path $repositoryRoot "artifacts\releases"
$installerScript = Join-Path $repositoryRoot "installer\ticket-alert.iss"
$msiSource = Join-Path $repositoryRoot "installer\ticket-alert.Msi.wxs"

function Sign-ReleaseFile([string]$filePath) {
    if ([string]::IsNullOrWhiteSpace($CertificateThumbprint)) {
        return
    }

    $certificate = Get-ChildItem Cert:\CurrentUser\My,Cert:\LocalMachine\My |
        Where-Object { $_.Thumbprint -eq $CertificateThumbprint -and $_.HasPrivateKey } |
        Select-Object -First 1
    if ($null -eq $certificate) {
        throw "Certificado de assinatura não encontrado ou sem chave privada: $CertificateThumbprint"
    }

    if ($filePath.EndsWith(".ps1", [StringComparison]::OrdinalIgnoreCase)) {
        $signature = Set-AuthenticodeSignature -FilePath $filePath -Certificate $certificate
        if ($signature.Status -ne "Valid") {
            throw "Falha ao assinar o script: $filePath"
        }
        return
    }

    if ([string]::IsNullOrWhiteSpace($SignToolPath) -or -not (Test-Path $SignToolPath)) {
        throw "Para assinar EXE/MSI informe -SignToolPath apontando para signtool.exe."
    }

    & $SignToolPath sign /sha1 $certificate.Thumbprint /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 $filePath
    if ($LASTEXITCODE -ne 0) {
        throw "Falha ao assinar o arquivo: $filePath"
    }
}

$iscc = Get-Command ISCC.exe -ErrorAction SilentlyContinue
if ($null -eq $iscc) {
    $localIsccPath = Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"
    if (Test-Path $localIsccPath) {
        $iscc = Get-Item $localIsccPath
    }
}
if ($null -eq $iscc) {
    throw "Inno Setup nao foi encontrado. Instale-o e garanta que ISCC.exe esteja no PATH."
}
$isccPath = if ($iscc.PSObject.Properties.Name -contains "Source") { $iscc.Source } else { $iscc.FullName }

if (Test-Path $publishPath) {
    Remove-Item $publishPath -Recurse -Force
}
New-Item $releasePath -ItemType Directory -Force | Out-Null

dotnet publish $projectPath `
    --configuration Release `
    --runtime win-x64 `
    --self-contained true `
    --output $publishPath `
    -p:Version=$Version `
    -p:AssemblyVersion="$Version.0" `
    -p:FileVersion="$Version.0"

Sign-ReleaseFile (Join-Path $publishPath "ticket-alert.exe")
& $isccPath "/DAppVersion=$Version" $installerScript

$installerPath = Join-Path $releasePath "IT-Support-Monitor-$Version-Setup.exe"
$msiPath = Join-Path $releasePath "IT-Support-Monitor-$Version.msi"
$wix = Get-Command wix.exe -ErrorAction SilentlyContinue
if ($null -eq $wix) {
    $wix = Join-Path $env:USERPROFILE ".dotnet\tools\wix.exe"
}
$wixPath = if ($wix.PSObject.Properties.Name -contains "Source") { $wix.Source } else { [string]$wix }
if (-not (Test-Path $wixPath)) {
    throw "WiX Toolset nao foi encontrado. Instale com: dotnet tool install --global wix --version 6.0.2"
}
& $wixPath build $msiSource "-d" "AppVersion=$Version" "-d" "PublishDir=$publishPath" "-pdbtype" "none" "-o" $msiPath
Sign-ReleaseFile $installerPath
Sign-ReleaseFile $msiPath
Write-Host "Instaladores gerados em $releasePath"
Write-Host "EXE: $installerPath"
Write-Host "MSI: $msiPath"
Write-Host "Configure TICKET_ALERT_UPDATE_MANIFEST_URL para ativar um endpoint público de atualização."