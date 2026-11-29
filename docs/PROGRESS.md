# Migração do YoutubeDownloader para Web

## Fase 1 · Linha de base e contratos

Issue [#53](https://github.com/tiago-saldanha/YoutubeDownloader/issues/53). Linha de base observada em 29/11/2026 na branch `test`, sobre o commit `e71c352` e as alterações locais existentes. Os projetos Web e bibliotecas ainda usam .NET 8. O Desktop usa .NET 9 para Windows. As referências atualizadas de YoutubeExplode e YoutubeExplode.Converter estão em `6.6.3`.

### Comportamento a preservar ou corrigir

| Fluxo | Linha de base observada no código | Contrato da migração |
| --- | --- | --- |
| Busca | URL de vídeo, título, miniatura, manifesto e estimativa baseada na faixa selecionada. Cache de metadados por 60 minutos e de manifestos por 10. | Preservar a consulta e a prévia. Calcular opções válidas e estimar áudio e vídeo quando forem faixas separadas. |
| Vídeo | A UI oferece MP4 e WebM com Best, 1080, 720 e 480. A seleção é repetida no backend. O áudio é filtrado pelo contêiner de origem e pode faltar. Converter e FFmpeg juntam as faixas. | Selecionar formato de saída e qualidade numa regra compartilhada pelo manifesto e pelo download. Preferir H.264/AAC para MP4 e VP9/Opus para WebM. Oferecer MKV com faixas compatíveis. Preservar vídeo sempre que possível e oferecer apenas resoluções viáveis sem transcodificar vídeo por padrão. |
| Áudio | A opção MP3 baixa uma faixa de áudio no contêiner original. O método de conversão para MP3 está fora desse fluxo. | Entregar MP3 com uma faixa de áudio e sem vídeo. Validar o arquivo com ffprobe na fase de mídia. |
| Progresso e cancelamento | O componente Blazor guarda o token, informa progresso e cancela ao sair. Busca e download compartilham o campo de cancelamento. | Acompanhar o estado por job. Cancelar na fila e durante o processamento e limpar os arquivos parciais. |
| Entrega | O controller transfere pelo `FileStream` e remove a referência do cache antes de abrir o arquivo. O resultado tem TTL de 5 minutos no cache e o worker varre arquivos antigos pela última escrita. | Manter a transferência por streaming, com armazenamento privado, verificação de proprietário e nova tentativa dentro do prazo. |
| Histórico e pasta | A página e a gravação do histórico foram removidas na árvore de trabalho. O menu ainda aponta para `/history`. A configuração de pasta é uma preferência do Desktop que não controla a saída real. | Mostrar o histórico da sessão Web. O navegador gerencia o destino no dispositivo. O servidor usa seu diretório privado. |

### Decisões aprovadas

- Uma sessão anônima identificada por cookie é proprietária do job. Consultar, cancelar, receber eventos e baixar exige a mesma sessão.
- O arquivo concluído fica disponível por 15 minutos a partir da conclusão. O histórico da sessão fica disponível por 24 horas e pode mostrar o resultado mesmo após o arquivo expirar.
- Reiniciar o servidor interrompe jobs pendentes e em andamento. A aplicação limpa os temporários dessas operações e o usuário pode solicitar o download novamente.
- A fase 2 migra o caminho Web para .NET 10, renomeia Core para Application, mantém Web como host e move o mapeamento de tipos de mídia para Infrastructure. Domain fica independente do YoutubeExplode. Infrastructure concentra as integrações e os executáveis de mídia. Windows é o ambiente de desenvolvimento e Linux em Docker é o ambiente de execução.
- A interface oferece vídeo com formato e qualidade ou somente áudio em MP3. SignalR será usado para progresso e a API HTTP recuperará o estado do job.

### Verificações

- Web em Windows, SDK .NET 10.0.404. Restore disponível e build `dotnet build YoutubeDownloader.Web/YoutubeDownloader.Web.csproj --no-restore --nologo` concluído com zero avisos e zero erros. A primeira tentativa em paralelo com Desktop encontrou disputa pelo arquivo gerado de SharedUI (`CS2012`). A repetição após a compilação de SharedUI passou.
- Desktop em Windows. `dotnet build YoutubeDownloader.Desktop/YoutubeDownloader.Desktop.csproj --no-restore --nologo` falhou com seis erros `CS0246` em `DownloadHistoryService.cs`. As referências antigas não resolvem `IDownloadHistoryService` e `DownloadHistoryEntry`, que foram movidos na árvore de trabalho.
- Smoke test do host Web em Development. `/` retornou 200 com o conteúdo da página inicial, e `/history` retornou 404. `/settings` retornou 500 porque o host não registra `SettingsService`. `/api/download/{id}` com ID inexistente retornou 500. O cache devolve a struct padrão na falta de uma entrada e o controller tenta abrir seu caminho nulo. A fase de entrega deve cobrir IDs ausentes e expirados.
- Testes automatizados. `dotnet test` no projeto Web encerrou com código zero, sem executar testes. A solução não tem projeto de testes.
- Busca no YouTube e processamento de mídia foram caracterizados por leitura do código. Downloads e conversões reais ficam para a fase de mídia.

## Fase 2 · .NET 10 e separação das camadas

Issue [#54](https://github.com/tiago-saldanha/YoutubeDownloader/issues/54). A solução Web, Application, Domain, Infrastructure e SharedUI passa a compilar em `net10.0`.

- Core passou a se chamar Application, com referência a Domain e contrato de acesso a mídia implementado por Infrastructure. Domain ficou sem dependências de pacotes e o mapeamento de YoutubeExplode e a verificação do arquivo de saída passaram para Infrastructure. YoutubeExplode e Converter permanecem em `6.6.3`.
- O Desktop saiu da solução nesta fase pois seu alvo .NET 9 não poderia consumir as bibliotecas migradas para .NET 10. Saíram também a abertura nativa, a preferência de pasta e o histórico local legado. O Blazor Web continua disponível enquanto a interface React é preparada.
- O build local Windows copia o FFmpeg de Infrastructure. A publicação usa o caminho configurável `Ffmpeg__Path`, com padrão Linux `/usr/bin/ffmpeg`. A imagem Docker e o teste de conversão Linux ficam para a fase de deploy e mídia.
- Build Windows da solução com restore concluído com zero avisos e erros. A verificação dos assets confirmou Domain sem dependências e Web sem MAUI.
- O host Web retornou HTTP 200 na home e 404 nas rotas retiradas de configurações e histórico. Um teste temporário pela DI do Web verificou mapeamento de vídeo e áudio e escolha da miniatura. O cliente real recuperou o manifesto de um vídeo público com 32 streams.
- A publicação framework-dependent para `linux-x64` passou e foi conferida sem o executável Windows. `dotnet test` terminou sem executar testes, pois a solução ainda não tem suíte automatizada.
- A publicação autocontida para linux-x64 também passou. O host retornou HTTP 200 no Ubuntu WSL com o FFmpeg Linux do repositório e modo de globalização invariante apenas no processo de teste, pois o WSL não tinha ICU.

## Fase 3 · Seleção de faixas e formatos

Issue [#55](https://github.com/tiago-saldanha/YoutubeDownloader/issues/55). A Application calcula as opções e o plano de download a partir dos codecs do manifesto. A interface Blazor oferece apenas os formatos e as resoluções viáveis. A Infrastructure consulta o manifesto novamente ao iniciar o download e rejeita uma opção que tenha desaparecido.

- MP4 usa vídeo H.264 e prefere áudio AAC. Quando recebe Opus ou Vorbis, converte o áudio para AAC e copia o vídeo. WebM e MKV juntam as faixas compatíveis preservando os codecs. A opção MP3 usa apenas uma faixa de áudio e gera MP3.
- FFmpeg faz a seleção explícita de faixas e a cópia de vídeo. YoutubeExplode 6.6.3 continua fazendo a consulta e o download. A chamada direta ao FFmpeg substitui YoutubeExplode.Converter nesta fase.
- O build concluiu com zero avisos e erros. `dotnet test` terminou sem casos, pois a solução ainda não tem suíte.
- Uma verificação de integração temporária cobriu resolução indisponível, mudança no manifesto, classificação e download único de faixa combinada e remoção de temporários após cancelar. Um segundo teste interrompeu um processo real de FFmpeg durante a codificação.
- `ffprobe` confirmou MP4 H.264/AAC, WebM VP9/Opus, MKV VP9/Opus e MP3 com uma faixa de áudio e sem vídeo. A comparação de quadros decodificados confirmou a preservação do vídeo, e a inspeção do cabeçalho EBML distinguiu MKV de WebM.
- Os arquivos da verificação foram gerados com entradas sintéticas. O FFmpeg Windows do repositório é de 2016. Para AV1, configure uma versão atual via `Ffmpeg__Path`. A escolha do binário de deploy segue na #60.

## Fase 4 · Armazenamento privado e entrega por sessão

Issue [#56](https://github.com/tiago-saldanha/YoutubeDownloader/issues/56). O host emite um cookie protegido de sessão anônima na página inicial. O Blazor usa a identidade autenticada para registrar o proprietário do resultado. O endpoint de entrega verifica o proprietário em cada tentativa e retorna 404 para IDs ausentes, expirados ou de outra sessão.

- Faixas e saídas ficam em `App_Data/downloads`, fora de `wwwroot`. `Downloads__Root` pode apontar para um diretório dedicado a uma instância. O host bloqueia a rota estática legada e exclui os diretórios de mídia da publicação.
- Os 15 minutos de retenção começam quando o arquivo concluído é disponibilizado. A entrega por streaming suporta nova tentativa e retomada por HTTP Range com ETag. Uma leitura já iniciada pode terminar após a expiração.
- O worker preserva processamento e leitores ativos, tenta novamente exclusões que falharam e remove diretórios órfãos após reinício. O índice dos arquivos publicados vive em memória nesta fase. Após reiniciar, as mídias anteriores são limpas e precisam ser solicitadas novamente. O histórico de 24 horas será implementado nas próximas fases.
- Build e restore da solução .NET 10 passaram com zero avisos e erros. `dotnet test` concluiu sem casos, pois a solução ainda não possui suíte permanente.
- Smoke test no host Web real verificou cookie na página inicial e 404 para um arquivo existente no caminho estático legado. A verificação de integração temporária em Windows cobriu duas sessões independentes, cookie inválido, ID inexistente, download integral, retomada com Range e ETag, bloqueio na expiração, preservação de leitura ativa, remoção de parciais e órfãos e repetição de uma exclusão que falhou.

## Fase 5 · API de jobs, fila limitada e cancelamento

Issue [#57](https://github.com/tiago-saldanha/YoutubeDownloader/issues/57). A API cria jobs com `POST /api/jobs` e retorna 202 com `Location`. `GET /api/jobs` lista os jobs da sessão, e `GET` e `DELETE /api/jobs/{id}` consultam e cancelam um job do proprietário. A lista retém resultados terminais por 24 horas na memória da instância. O resultado disponível aponta para a entrega privada da fase 4.

- Um `BackgroundService` cria um escopo por job. A fila FIFO usa `Channel` limitado para acordar os workers e permite remover um item pendente imediatamente. A cota por sessão responde com HTTP 429 e a saturação global com HTTP 503. O cancelamento em execução propaga o token até a leitura e o FFmpeg.
- Os padrões são 16 vagas pendentes, 2 workers, 2 jobs ativos por sessão, 4.096 registros e 10 minutos por execução. Ajustáveis por `Jobs__QueueCapacity`, `Jobs__Workers`, `Jobs__PerSession`, `Jobs__MaxTrackedJobs` e `Jobs__ExecutionTimeout`.
- O servidor reserva espaço para entradas e saída. Os padrões são 512 MiB por job, 4 GiB no armazenamento gerenciado e 256 MiB de margem livre no volume. Ajustáveis por `Downloads__MaxJobBytes`, `Downloads__MaxStorageBytes` e `Downloads__MinFreeBytes`. O FFmpeg pode gravar ligeiramente acima do limite de saída por causa do último bloco. O resultado que alcança o limite nunca é publicado.
- O Blazor usa a mesma fila da API e consulta seu estado enquanto está aberto. Fechar a página encerra a consulta local e o worker continua responsável pelo job. Reiniciar o host descarta a fila e o índice em memória. O worker de limpeza remove os temporários órfãos na inicialização.
- O build .NET 10 passou com zero avisos e erros. `dotnet test` concluiu sem casos permanentes. O teste de integração temporário cobriu HTTP 202, 429 e 503, duas execuções simultâneas, isolamento por sessão, cancelamento na fila e em execução, timeout, recuperação após falha externa, disco indisponível, orçamento de entrada e saída e entrega. Um teste com FFmpeg real confirmou o comportamento do limite de saída com mídia sintética.
- A integração também passou no Ubuntu WSL. A verificação confirmou expiração do histórico em 24 horas e remoção, na inicialização, de um diretório órfão deixado no volume.

## Fase 6 · Progresso por SignalR

Issue [#58](https://github.com/tiago-saldanha/YoutubeDownloader/issues/58). O hub `/hubs/jobs` usa o mesmo cookie da API. O servidor identifica o destinatário pelo próprio cookie e envia `JobUpdated` apenas às conexões da sessão dona do job. O hub rejeita origens diferentes e encerra a conexão quando o ticket expira.

- Cada atualização contém o mesmo snapshot da API, incluindo `revision`, sem caminhos internos ou identificador da sessão. Revisões crescem por job. O servidor agrupa atualizações pendentes para enviar o estado mais recente e mantém a consulta HTTP disponível quando uma conexão perde eventos.
- Para iniciar ou reconectar, o cliente registra o handler de `JobUpdated`, abre o hub e refaz `GET /api/jobs` ou `GET /api/jobs/{id}`. Ao combinar os resultados, conserva a revisão mais alta de cada job.
- O teste WebSocket temporário no Windows confirmou dois cookies independentes, rejeição de conexão sem cookie ou com origem diferente, progresso e estados terminais, ausência de dados internos e recuperação pela API de uma conclusão ocorrida durante a desconexão.
- O build da solução passou sem avisos ou erros. O Blazor mantém a consulta atual. O consumidor SignalR será conectado à interface React na #59. O proxy deve preservar a origem pública para o hub na fase de deploy.
- A mesma integração WebSocket passou no Ubuntu WSL. dotnet test concluiu sem casos, pois a solução ainda não possui suíte permanente.

## Fase 7 · Interface React

Issue [#59](https://github.com/tiago-saldanha/YoutubeDownloader/issues/59). O frontend fica em `YoutubeDownloader.Frontend/` e usa React, TypeScript, Vite, Tailwind CSS, componentes shadcn/ui, Lucide, TanStack Query e o cliente SignalR. A interface em português mostra prévia, formatos e resoluções disponíveis, estimativa das faixas, fila, cancelamento e histórico da sessão.

- O host serve o bundle React na raiz quando o build está presente. O Vite encaminha `/api` e `/hubs` para o host HTTP local durante o desenvolvimento. As instruções estão no README.
- A API inclui `POST /api/session` para estabelecer a sessão e `POST /api/manifest` para consulta autenticada. O estado final dos jobs inclui o título e o instante de expiração da mídia.
- O React aplica snapshots por revisão, refaz a consulta ao reconectar e usa consulta periódica se o hub estiver indisponível. Um job concluído oferece o botão Baixar até a expiração. O histórico pode ser recuperado após recarga.
- TypeScript, Vite, build .NET e publish passaram. O publish incluiu o bundle, e o host publicado serviu HTML e assets. O Vite em desenvolvimento encaminhou consulta, cookie e WebSocket. O build Vite registrou avisos de anotações no cliente SignalR.
- Um teste temporário no Chrome com servidor de mídia simulado percorreu os fluxos em desktop e viewport móvel, incluindo link inválido, escolha de formato e resolução, estimativa, fila cheia, cancelamento, desconexão, recuperação, download, recarga e expiração. `dotnet test` concluiu sem casos permanentes.
- A nova API no host publicado consultou um vídeo público no YouTube com sucesso e retornou 23 opções de download.

## Fase 8 · Docker Linux e Nginx

Issue [#60](https://github.com/tiago-saldanha/YoutubeDownloader/issues/60). O Dockerfile compila React e .NET 10 em etapas separadas e publica uma imagem Linux sem privilégios de root. FFmpeg e ffprobe vêm do snapshot de Ubuntu Noble de 26/11/2026. O Compose monta volumes de mídia e chaves e mantém o Web na rede privada. O Nginx termina TLS, redireciona HTTP e encaminha API, arquivos e WebSockets, preservando a origem pública. O ASP.NET Core aceita os cabeçalhos encaminhados apenas do IP configurado para o proxy.

- O build .NET no Windows passou sem avisos ou erros. O Docker compilou o React e publicou o backend em Linux. O Compose iniciou os serviços e o Nginx passou no teste de configuração, no redirecionamento HTTP, no HTTPS, na entrega de assets e no upgrade WebSocket autenticado. Também confirmou a rejeição de origem diferente.
- O FFmpeg 6.1.1 do contêiner gerou MP4 e MP3 com mídia sintética. O reinício de Web limpou um diretório órfão e preservou o cookie por meio do volume de chaves. O teste nativo Ubuntu WSL confirmou a recusa por margem insuficiente de disco e o encerramento de um processo FFmpeg ao cancelar.
- O host de teste usou portas altas e um mapeamento local para `web`, pois o Docker temporário no WSL foi iniciado sem iptables. O Compose padrão publica 80/443 e usa o DNS da rede Docker. A implantação requer o hostname e os certificados informados no README.

## Fase 9 · Produto exclusivamente Web

Issue [#61](https://github.com/tiago-saldanha/YoutubeDownloader/issues/61). A solução final contém Domain, Application, Infrastructure e Web em .NET 10. React é a única interface. Foram removidos SharedUI, MudBlazor, os componentes Razor e os binários Linux, manuais e modelos FFmpeg redundantes. O executável Windows de desenvolvimento segue em Infrastructure. Docker usa FFmpeg do snapshot do Ubuntu.

### Paridade verificada

| Fluxo | Resultado |
| --- | --- |
| Busca e prévia | A API consulta título, miniatura e opções do manifesto. O React mostra apenas combinações viáveis. A consulta real ao YouTube da fase 7 retornou 23 opções para o vídeo usado no teste. |
| Seleção e mídia | MP4, WebM e MKV usam faixas compatíveis e preservam o vídeo por cópia. MP3 entrega somente áudio. A escolha de pasta e a abertura nativa dão lugar ao download do navegador. |
| Acompanhamento | Jobs por sessão, progresso SignalR, cancelamento e recuperação via HTTP após reconexão. O histórico em memória expira em 24 horas e é descartado no reinício da instância. |
| Entrega | O navegador recupera o arquivo pelo endpoint privado, com 15 minutos de retenção e retomada por HTTP Range. A interface expõe o botão de download enquanto o arquivo está disponível. |

- A verificação em uma cópia limpa no Windows rodou npm ci, build React, restore, build e publish .NET. Confirmou o FFmpeg no build de desenvolvimento, o React na raiz do host publicado e 404 na rota legada Blazor. O publish ficou sem SharedUI, MudBlazor e FFmpeg Windows.
- A imagem Linux final foi reconstruída e testada com Nginx, TLS, sessão e upgrade WebSocket. O teste com mídia sintética e FFmpeg no contêiner verificou MP4 H.264/AAC, MP3, retomada HTTP Range, dois jobs simultâneos, rejeição por orçamento de disco e cancelamento sem processo FFmpeg órfão. O reinício limpou órfãos e manteve a chave de sessão.
- O build .NET ficou sem avisos ou erros. O build Vite manteve os avisos do cliente SignalR. A solução não tem suíte permanente e as verificações de fluxo usaram fixtures temporárias.
