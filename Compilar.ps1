$ErrorActionPreference = "Stop"
Set-Location -LiteralPath $PSScriptRoot
$framework = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$kit = Get-ChildItem "\Program Files (x86)\Windows Kits\10\UnionMetadata\10.*\Windows.winmd" | Sort-Object FullName -Descending | Select-Object -First 1
if (!$kit) { throw "Instala Windows 10/11 SDK para compilar." }
$refs = @("/r:$($kit.FullName)", "/r:$framework\System.Runtime.WindowsRuntime.dll")
foreach ($assembly in @('System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Threading.Tasks','System.IO','System.Runtime.Extensions')) {
    $ref = Get-ChildItem "$env:windir\Microsoft.NET\assembly\GAC_MSIL\$assembly\*\$assembly.dll" | Select-Object -First 1
    $refs += "/r:$($ref.FullName)"
}
& "$framework\csc.exe" /nologo /target:winexe /codepage:65001 /optimize+ /win32icon:PokeBall.ico /out:CafecitoDex.exe /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll $refs CafecitoDex.cs Lectura.cs PanelJuego.cs Interfaz.cs IconosPokemon.cs Encuentros.cs Combate.cs IconosBalls.cs SpritesRom.cs Avisos.cs BarrasRivales.cs EstadoVisual.cs Identidad.cs Safari.cs EntrenamientoEvs.cs Idioma.cs OpcionHorda.cs
exit $LASTEXITCODE







