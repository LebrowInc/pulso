# Como funciona

## De onde vem cada número

| Número | Fonte |
| --- | --- |
| FPS e tempo de quadro | Avisos do próprio Windows (ETW, o caminho do PresentMon). Nada entra no jogo. |
| Placa de vídeo | Driver da AMD ou da NVIDIA; em outras, o Windows |
| Uso do processador, memória, memória de vídeo | Windows |
| Consumo do processador sem HWiNFO | Medidor de energia do Windows (onde o PC tiver), sem driver |
| Disco (uso, velocidade, temperatura) e rede | Windows, sem driver nem administrador. Vêm desligados no painel do jogo |
| Temperatura do processador sem HWiNFO | Zona térmica do Windows, só quando ela varia de verdade (em muitos PCs de mesa é um número parado e fica de fora) |
| Tensão e ventoinha do processador, latências, 12 V (e temperatura e consumo mais precisos) | HWiNFO aberto (Shared Memory Support) |

`1% baixo` é a média do 1% de quadros mais lentos, convertida em FPS.

Cada partida de um minuto ou mais é guardada sozinha (dá para desligar). Tudo fica em `Documentos\Pulso\Medições`: resumo `.txt`, o arquivo `.pulso` que o programa lê e, nas medições pelo atalho, todos os quadros em `.csv`.

## Versões novas

`src/Novo.cs` procura, baixa e confere; `src/UiNovo.cs` tem o cartão da tela inicial. A pergunta é um `HEAD` em `releases/latest`: o GitHub responde com o endereço da última versão, e só vale um endereço desta página com três números, maior que a versão de agora. O instalador vem por HTTPS e é conferido com o `SHA256.txt` da mesma versão, ao chegar e de novo na hora de abrir. Isso garante que o arquivo chegou inteiro; não é uma assinatura, então a segurança dele é a da conta do GitHub.

"Atualizar" baixa, abre o instalador e fecha o Pulso; o instalador troca o programa e o abre de novo. Com "Atualizar sozinho", a troca é em silêncio, com a janela fechada. Jogo aberto ou medição em andamento seguram a troca. Se a instalação em silêncio falhar, o Pulso não insiste na mesma versão.

Toda versão publicada precisa de `Instalar-Pulso.exe` e do `SHA256.txt`, os dois gerados em `pronto\` por `compilar.ps1 -Instalador`, numa etiqueta `vX.Y.Z` igual à versão em `src/App.cs`.

## Instalar e remover

O instalador copia para `%LOCALAPPDATA%\Programs\Pulso`, sem administrador. Sem perguntas: `Instalar-Pulso.exe --quieto [--pasta <pasta>]`. Remover: pelos Aplicativos instalados do Windows, ou `"Remover Pulso.exe" --remover --quieto`. Medições e ajustes ficam.

## Compilar

```powershell
powershell -ExecutionPolicy Bypass -File .\compilar.ps1 -Teste -Instalador
```

Só usa o compilador que vem no Windows. `dist\pulso-teste.exe` tem os modos `contas`, `hardware`, `fps`, `painel <pasta>`, `paginas <pasta>`, `teclas`, `novo <instalador>`, `troca <instalador> <pasta> [quieto]`, `vivo <pasta>` e `icone <arquivo>`.

O fundo da janela é `arte\inicio.jpg`, desenhado por `arte\arte.py` (Blender 4.5: `blender -b -P arte.py -- laminas saida.png 100`).

## O que já foi conferido e o que não

Conferido num PC com Windows 11 e placa AMD: FPS medido igual ao desenhado, temperatura e ventoinha da placa iguais pelo driver e pelo Windows, painel sobre janela em tela cheia, medição pelo atalho, as cinco abas em nove tamanhos sem botão fora da tela, e a atualização inteira contra um servidor de teste, instalando numa pasta de teste.

Não conferido: jogo de verdade, Vulkan/OpenGL, NVIDIA, Intel, Windows 10, leitura pelo HWiNFO, "Liberar FPS" numa conta sem permissão, "Abrir com o Windows" depois de reiniciar, e a atualização vinda do GitHub num programa instalado.

Não funciona: tela cheia exclusiva (o painel não aparece; a medição segue), Windows de 32 bits, Windows XP e Vista.
