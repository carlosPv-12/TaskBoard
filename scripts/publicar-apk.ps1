<#
.SYNOPSIS
  Compila el APK de release y lo publica en TaskBoard.
.DESCRIPTION
  Necesita TASKBOARD_PUBLISH_TOKEN (token con el permiso «Publicar la app», Ajustes -> Conexiones)
  y android\keystore.properties relleno. Antes, sube versionCode y versionName en android\app\build.gradle y APP_VERSION en src\environments\version.ts (el script comprueba que coincidan).
.EXAMPLE
  .\scripts\publicar-apk.ps1
#>
param(
    [string]$Url = 'https://taskboard.capeva26.com'
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'   # en PowerShell 5.1 la barra frena la subida
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

$token = $env:TASKBOARD_PUBLISH_TOKEN
if (-not $token) { throw 'Falta la variable de entorno TASKBOARD_PUBLISH_TOKEN (README, «Publicar una versión»).' }

$Url = $Url.TrimEnd('/')
$address = [Uri]$Url
if ($address.Scheme -ne 'https' -and -not $address.IsLoopback) { throw 'El token solo se envía por https.' }

$web = Join-Path $PSScriptRoot '..\TaskBoard.Web'
$android = Join-Path $web 'android'

# Antes de compilar: ¿la versión es nueva?
$gradle = Get-Content (Join-Path $android 'app\build.gradle') -Raw
if ($gradle -notmatch '(?m)^\s*versionCode\s+(\d+)') { throw 'No encuentro versionCode en build.gradle.' }
$code = [int]$Matches[1]

# La web y el APK tienen que decir lo mismo: version.ts (lo que ve Ajustes en la web) y versionName de Gradle
if ($gradle -notmatch '(?m)^\s*versionName\s+"([^"]+)"') { throw 'No encuentro versionName en build.gradle.' }
$gradleName = $Matches[1]
$webVersionFile = Get-Content (Join-Path $web 'src\environments\version.ts') -Raw
if ($webVersionFile -notmatch "APP_VERSION\s*=\s*'([^']+)'") { throw 'No encuentro APP_VERSION en src\environments\version.ts.' }
if ($Matches[1] -ne $gradleName) {
    throw "La versión no coincide: version.ts dice $($Matches[1]) y build.gradle dice $gradleName. Ponlas igual."
}
$published = (Invoke-RestMethod "$Url/api/app/version").versionCode
if ($code -le $published) {
    throw "El versionCode $code no es mayor que el publicado ($published). Súbelo en android\app\build.gradle."
}

if (-not $env:JAVA_HOME) { $env:JAVA_HOME = 'C:\Program Files\Android\Android Studio\jbr' }

Push-Location $web
try {
    # npm y Gradle escriben avisos por stderr; en PowerShell 5.1 eso no es un fallo: manda el código de salida
    $ErrorActionPreference = 'Continue'
    npm run build:android
    if ($LASTEXITCODE -ne 0) { throw 'Falló la compilación de la web.' }
    Set-Location $android
    .\gradlew.bat assembleRelease
    if ($LASTEXITCODE -ne 0) { throw 'Falló la compilación del APK.' }
}
finally {
    Pop-Location
    $ErrorActionPreference = 'Stop'
}

# Lo que se sube es lo que dice Gradle que ha generado
$output = Join-Path $android 'app\build\outputs\apk\release'
$element = (Get-Content (Join-Path $output 'output-metadata.json') -Raw | ConvertFrom-Json).elements[0]
$apk = Join-Path $output $element.outputFile
if ($element.versionName -ne $gradleName -or $element.versionCode -ne $code) {
    throw "El APK generado es la $($element.versionName) ($($element.versionCode)) y se esperaba la $gradleName ($code)."
}
Write-Host "Subiendo la versión $($element.versionName) (versionCode $($element.versionCode)) a $Url..."

try {
    $release = Invoke-RestMethod -Method Post -Uri "$Url/api/app/releases" -InFile $apk `
        -ContentType 'application/vnd.android.package-archive' `
        -Headers @{ Authorization = "Bearer $token" } -TimeoutSec 600
}
catch {
    $reason = $_.ErrorDetails.Message
    # PowerShell 5.1 no siempre rellena ErrorDetails al subir un archivo: se lee la respuesta
    if (-not $reason -and $_.Exception.Response) {
        $stream = $_.Exception.Response.GetResponseStream()
        if ($stream.CanSeek) { $stream.Position = 0 }
        $reason = (New-Object IO.StreamReader($stream)).ReadToEnd()
    }
    if (-not $reason) { $reason = $_.Exception.Message }
    throw "No se ha publicado: $reason"
}

Write-Host "Publicada la $($release.versionName) (versionCode $($release.versionCode))."
Write-Host "Descarga: $($release.url)"
