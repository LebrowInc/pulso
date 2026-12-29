# Pulso

![Tela inicial do Pulso](docs/fotos/inicio.png)

FPS, temperatura e consumo por cima do jogo, no Windows. De graça, sem conta e sem entrar no jogo.

## Baixar

### [Baixar o Pulso](../../releases/latest/download/Instalar-Pulso.exe)

Instala na sua conta, sem pedir administrador. Quando sai versão nova, um cartão avisa na tela inicial; se você quiser, o programa se atualiza sozinho.

Windows 10 ou 11, 64 bits.

**O Windows vai mostrar um aviso azul.** O Pulso ainda não tem assinatura digital, que é paga. Clique em "Mais informações" e em "Executar assim mesmo". Para ter certeza de que o arquivo é o daqui, compare a soma dele com o `SHA256.txt` da [página da versão](../../releases/latest):

```powershell
Get-FileHash .\Instalar-Pulso.exe
```

## O que ele faz

![A aba Painel](docs/fotos/painel.png)

- Painel por cima do jogo em três estilos, com o tamanho, o fundo e o canto que você escolher
- FPS, tempo de quadro, 1% e 0,1% baixos, e o que está limitando o FPS
- Uso, temperatura, consumo, frequência, tensão e ventoinha do processador e da placa de vídeo, memória, disco e rede
- Guarda cada partida e mede quando você pedir, com um atalho
- `F9` esconde ou mostra o painel. `Ctrl+Shift+F10` começa e termina uma medição. As duas teclas podem ser trocadas em **Ajustes**

Abra o jogo em tela cheia ou em janela sem borda. Em **tela cheia exclusiva** o painel não aparece, mas a medição continua.

O que cada computador mostra depende das peças dele. Temperatura do processador, latências da memória e 12 V costumam precisar do [HWiNFO](https://www.hwinfo.com/) aberto, com "Shared Memory Support" ligado.

[Como funciona](docs/COMO-FUNCIONA.md) · [Privacidade](PRIVACIDADE.md) · Licença [GPL 3](LICENSE) · Letra Archivo sob a [OFL](fontes/OFL-Archivo.txt)

Criado por LebrowInc.
