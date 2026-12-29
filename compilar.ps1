# Compila o Pulso com o compilador que já vem no Windows. Não baixa nada.
param([switch]$Teste, [switch]$Instalador)
$ErrorActionPreference = 'Stop'
$raiz = $PSScriptRoot; $fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$saida = Join-Path $raiz 'dist'; New-Item -ItemType Directory -Force $saida | Out-Null
$refs = 'System.dll','System.Core.dll','System.Xaml.dll','System.Xml.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Management.dll','Microsoft.VisualBasic.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll' | ForEach-Object { "/r:$fw\$_" }

# As letras vão dentro do programa.
function Letras($programa) {
  $f = "$saida\$programa.g.resources"; $w = New-Object Resources.ResourceWriter $f
  $abertos = foreach ($t in Get-ChildItem "$raiz\fontes\*.ttf") { $s = [IO.File]::OpenRead($t.FullName); $w.AddResource(("fontes/" + $t.Name.ToLowerInvariant()), $s); $s }
  $w.Generate(); $w.Close(); $abertos | ForEach-Object Close
  "/resource:$f,$programa.g.resources"
}

function Compila($nome, $alvo, $principal, $fontes, $dentro = @()) {
  $extra = @("/resource:$raiz\src\Tema.xaml,Tema.xaml", "/resource:$raiz\arte\inicio.jpg,inicio.jpg")
  if (Test-Path "$raiz\src\pulso.ico") { $extra += "/win32icon:$raiz\src\pulso.ico" }
  $a = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/highentropyva+',"/target:$alvo","/main:$principal","/out:$saida\$nome.exe","/win32manifest:$raiz\src\app.manifest") + (Letras $nome) + $extra + $dentro + $refs + $fontes
  & "$fw\csc.exe" /noconfig @a
  if ($LASTEXITCODE -ne 0) { throw "$nome não compilou." }
  Remove-Item "$saida\$nome.g.resources"
  Write-Output "Pronto: $saida\$nome.exe"
}

$todos = Get-ChildItem "$raiz\src\*.cs" | ForEach-Object FullName
Compila 'Pulso' 'winexe' 'Pulso.Principal' $todos
if ($Teste) { Compila 'pulso-teste' 'exe' 'Pulso.Teste' ($todos + (Get-ChildItem "$raiz\testes\*.cs" | ForEach-Object FullName)) }
if ($Instalador) {
  # o removedor é o instalador sem o programa dentro
  $fontesDoSetup = @($todos) + "$raiz\instalador\Setup.cs"
  Compila 'Remover-Pulso' 'winexe' 'Pulso.Instalador' $fontesDoSetup
  Compila 'Instalar-Pulso' 'winexe' 'Pulso.Instalador' $fontesDoSetup @("/resource:$saida\Pulso.exe,Pulso.exe", "/resource:$saida\Remover-Pulso.exe,remover")
  New-Item -ItemType Directory -Force "$raiz\pronto" | Out-Null
  Move-Item -Force "$saida\Instalar-Pulso.exe" "$raiz\pronto\Instalar-Pulso.exe"
  Remove-Item "$saida\Remover-Pulso.exe"
  # o programa instalado confere o download por esta soma: vai junto em cada versão publicada
  $soma = (Get-FileHash "$raiz\pronto\Instalar-Pulso.exe" -Algorithm SHA256).Hash.ToLowerInvariant()
  [IO.File]::WriteAllText("$raiz\pronto\SHA256.txt", "$soma  Instalar-Pulso.exe`n")
  Write-Output "Instalador: $raiz\pronto\Instalar-Pulso.exe"
}
