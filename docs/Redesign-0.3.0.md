# GUARÁ Launcher 0.3.0

**Publicado em 10/12/2026** em `D:\gta6\Guara\dist\Guara\Guara.exe`.

- Código-fonte em `D:\gta6\Guara\src\Guara`.
- Backup anterior ao redesign em `D:\gta6\Guara\backups\pre-redesign-20261210-021206`.
- Distribuição 0.2.0 arquivada em `D:\gta6\Guara\backups\instalacao-0.2.0-20261210-024310`.
- SHA-256 do executável publicado: `3D046C60A6DBAF67D62F0D4DBC6CD3C3A9B023A5A7E52B372F027C3271465D8A`.

## Implementação

A interface passou para WPF no .NET 8. O launcher requer o .NET 8 Desktop Runtime para Windows x64 e aciona o Victory da própria distribuição. Tema, componentes, páginas, configurações, detecção de hardware, integração de processo e telemetria ficam em módulos separados.

O assistente verifica o cabeçalho do executável PE x64 e a presença dos arquivos essenciais. A recomendação usa AVX2, RAM e VRAM. Os perfis Desempenho, Equilibrado e Qualidade preservam os parâmetros de resolução, escala e filtragem da versão 0.2.0.

O painel lê logs reais do Victory e contadores nativos do Windows. O uso de GPU representa o motor mais ocupado do processo quando o driver fornece esse contador. O histórico comporta até 120 amostras por série e o painel mantém até 1.000 linhas para consulta, com o log integral no disco. [Contadores PDH](https://learn.microsoft.com/windows/win32/api/pdh/nf-pdh-pdhgetformattedcounterarrayw) · [Uso de GPU por processo no Windows](https://devblogs.microsoft.com/directx/gpus-in-the-task-manager/)

## Verificações

- Compilação Release x64 concluída com zero avisos e zero erros.
- Cinco páginas, quatro etapas do assistente, logs expandidos e busca avançada capturados a partir das janelas WPF. O layout foi verificado em áreas equivalentes a 1366×768 a 100% e 125%, 1600×900 a 125% e 1920×1080 a 150%. A validação ajustou dimensões lógicas sem trocar a resolução ou a escala do monitor.
- O assistente bloqueou uma pasta incompleta e salvou uma instalação válida em dados isolados. Persistência, mudança de perfil pela interface, backups, intercâmbio JSON, filtros e limpeza isolada de cache passaram.
- O Victory executou `config` em uma pasta isolada, com código 0 e log gravado. Os argumentos e variáveis dos comandos de jogo, shaders e aquecimento foram conferidos sem executá-los.
- A GPU Radeon RX590 GME, a VRAM e o HDD foram detectados. O contador de uso de GPU foi exercitado com o compositor do Windows. FPS, frametime, VRAM, pipelines e taxa de leitura foram extraídos de um log original do Victory.
- Os 31 arquivos sob `runtime`, `fidelityfx`, `licenses` e `profiles` passaram por comparação SHA-256 com o backup. A abertura com a instalação existente preservou os hashes de `settings.json`, `skip.txt` e `victory.toml`.
- A validação dos arquivos do jogo foi somente de leitura. Os testes de gravação e limpeza usaram pastas isoladas.

## Limites observados

A opção **Modo de janela** ajusta o limite da janela inicial. A alternância para tela cheia sem bordas é feita com F11 no jogo. O launcher expõe o painel de desempenho do HUD. Um seletor de tela cheia na inicialização e extras de HUD ficaram fora desta versão.

Nenhum teste abriu o jogo. A validação cobre o launcher, o comando de diagnóstico e o processamento de telemetria existente. A compatibilidade dos ajustes gráficos em uma sessão jogável e o consumo completo durante o jogo ainda precisam de medição.

Com as janelas ocultas, após quatro segundos de estabilização e durante uma janela de medição de cinco segundos, a RAM residente passou de **49,1 MiB** na 0.2.0 para **136,2 MiB** na 0.3.0. A memória privada passou de **13,7 MiB** para **90,8 MiB**. A CPU média equivaleu a **1,25%** de um núcleo na 0.2.0 e **5,62%** na 0.3.0. Em uma amostra curta separada, a renderização WPF por software reduziu a RAM e elevou a CPU. A versão instalada usa a renderização padrão do WPF.

## Arte e marca

Logotipo e ícone originais em `src\Guara\Assets\Guara.svg` e `src\Guara\Assets\Guara.ico`. A arte da página inicial foi gerada com a ferramenta integrada de geração de imagens e incorporada em `src\Guara\Assets\Cerrado.jpg`.

<details>
<summary>Prompt usado na arte</summary>

> Use case: photorealistic-natural. Create a cinematic, realistic wildlife still for the right side of a wide premium desktop game launcher hero, landscape 3:2 crop. A real Brazilian maned wolf (Chrysocyon brachyurus), reddish copper coat, large upright ears, dark mane, long black legs and pale ruff, standing still on the RIGHT third in Brazilian cerrado tall dry grass at nightfall, looking toward the camera slightly left. Keep both ears clearly visible in middle-upper frame and head centered horizontally at 73% so it works in a shallow wide crop. Moody forest-green shadows, cool dusk olive haze and very restrained warm light hitting the rust fur. Left half nearly black #101512 with subtle trees and sparse grasses, clean shadows designed for overlay text. Deep natural photo realism, subdued exposure, upscale wildlife magazine editorial, quiet and striking. No text, icons, borders, people, extra animals, glow or brands.

</details>
