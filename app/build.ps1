param([string]$OutputDir = (Join-Path $PSScriptRoot 'bin'))
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$src = Join-Path $root 'src'
$bin = [IO.Path]::GetFullPath($OutputDir)
$deps = Join-Path $root 'deps'
New-Item -ItemType Directory -Force -Path $bin,$deps | Out-Null

# Restore a pinned WebView2 SDK. Do not publish a cache of arbitrary local DLLs.
$version = '1.0.2903.40'
$archive = Join-Path $deps "webview2-$version.zip"
$expected = 'EF128016DD1E51C59178C827ED5B8AA3322C57AFA8675D930F8109505542AD74'
if (!(Test-Path $archive)) {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -UseBasicParsing -Uri "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg" -OutFile $archive
}
if ((Get-FileHash $archive -Algorithm SHA256).Hash -ne $expected) { throw 'WebView2 SDK checksum mismatch' }
$sdk = Join-Path $deps "webview2-$version"
Expand-Archive -LiteralPath $archive -DestinationPath $sdk -Force
$lib = Join-Path $sdk 'lib/net462'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$refs = @('System','System.Core','System.Drawing','System.Windows.Forms','System.Web.Extensions','System.Xml') | ForEach-Object { "/r:$_.dll" }
foreach ($name in 'Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll') {
    $file = Join-Path $lib $name
    $refs += "/r:$file"
    Copy-Item $file $bin -Force
}
Copy-Item "$sdk/runtimes/win-x64/native/WebView2Loader.dll" $bin -Force
$files = (Get-ChildItem $src -Filter *.cs).FullName
$exe = Join-Path $bin 'AjazzControl.exe'
& $csc /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ "/out:$exe" $refs $files
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
$ui = Join-Path $bin 'ui'
New-Item -ItemType Directory -Force -Path "$ui/img" | Out-Null
Copy-Item "$root/ui/*.html","$root/ui/*.js","$root/ui/*.css","$root/ui/*.json" $ui -Force
Copy-Item "$root/ui/img/panel-*.svg" "$ui/img" -Force
Copy-Item "$root/../LICENSE","$root/../README.md","$root/../SECURITY.md" $bin -Force
Copy-Item "$root/../notices" $bin -Recurse -Force
Write-Host "Built $exe"
