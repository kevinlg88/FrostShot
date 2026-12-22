# FrostShot

Print e gravação de vídeo da tela para Windows, no estilo do [Flameshot](https://flameshot.org), feito para quem usa mais de um monitor.

## Instalar

Baixe o `FrostShot-Setup` na página de [Releases](https://github.com/kevinlg88/FrostShot/releases/latest) e abra. Não precisa ser administrador.

O instalador não tem assinatura digital, então o Windows pode mostrar "O Windows protegeu o computador". Nesse caso, clique em **Mais informações** e em **Executar assim mesmo**.

Na primeira gravação, se o PC não tiver o [ffmpeg](https://ffmpeg.org), o programa oferece a instalação. Para prints ele não é necessário.

O FrostShot procura versões novas no GitHub ao abrir e a cada 4 horas, e se atualiza sozinho quando não está em uso. Dá para desligar em **Atualizar sozinho**, no menu do ícone perto do relógio.

## Print: `PrintScreen`

Arraste para escolher a área e use a barra que aparece embaixo.

| Tecla | O que faz |
|---|---|
| `Enter` ou `Ctrl+C` | copia |
| `Ctrl+S` | salva em PNG ou JPG |
| `F` | fixa o print na tela |
| `G` | grava vídeo da mesma área |
| `Ctrl+A` | seleciona o monitor inteiro |
| `P` `D` `A` `R` `C` | lápis, linha, seta, retângulo, círculo |
| `M` `T` `N` `B` | marcador, texto, contador, pixelar |
| `Ctrl+Z` / `Ctrl+Shift+Z` | desfaz / refaz |
| Botão direito | escolhe a cor |
| Roda do mouse | muda a espessura |

## Vídeo: `Shift+PrintScreen`

Escolha a área e aperte `Enter`. A mesma tecla para e salva em MP4, já copiado para colar. Antes de gravar dá para ligar o som do PC, o microfone e escolher 30 ou 60 quadros por segundo.

Usa a placa NVIDIA quando existe e o processador nos outros casos.

## Compilar

Com o SDK do .NET 10 e o Inno Setup 6: `powershell -ExecutionPolicy Bypass -File gerar-instalador.ps1`. O instalador sai na pasta `saida`.

Requer Windows 10 (1903) ou mais novo, 64 bits.

## Licença

[MIT](LICENSE). Os componentes de terceiros estão em [LICENCAS-DE-TERCEIROS.txt](LICENCAS-DE-TERCEIROS.txt).
