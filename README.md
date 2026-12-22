# FrostShot

Print e gravação de vídeo da tela para Windows, no estilo do Flameshot, com vários monitores.

- `PrintScreen`: escolhe a área, anota, copia (`Ctrl+C` ou `Enter`), salva (`Ctrl+S`) ou fixa na tela (`F`).
- `Shift+PrintScreen`: escolhe a área e grava (`Enter`). A mesma tecla para e salva em MP4.
- `Ctrl+A`: monitor inteiro. Botão direito: cor. Roda do mouse: espessura.

Precisa do .NET 10 e do ffmpeg 8 ou mais novo (`winget install Gyan.FFmpeg`).

Instalar ou atualizar: `powershell -ExecutionPolicy Bypass -File instalar.ps1`

Testes: `FrostShot.exe --teste editor <pasta>` e `FrostShot.exe --teste <nome> <pasta> x y largura altura [pausa] [animado] [sem barra]`.
