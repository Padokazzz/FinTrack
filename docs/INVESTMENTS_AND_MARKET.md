# Investimentos e mercado

A carteira registra operações por ativo e moeda. O saldo das contas permanece independente da avaliação da carteira. Entradas somam quantidade e custo, incluindo taxas. Saídas retiram custo pela média móvel e registram como resultado a receita líquida menos o custo retirado. A venda total zera o custo remanescente. O estorno mantém a operação original e só é aceito se a sequência remanescente continuar com quantidade não negativa em cada data.

Cada movimento tem identificador de requisição único por ativo. Repetir o conteúdo devolve a operação já persistida. Reutilizar o identificador com outro conteúdo retorna conflito. A linha do ativo é bloqueada pelo PostgreSQL durante a gravação ou estorno. O replay usa data da operação e a ordem efetiva da gravação para movimentos na mesma data.

Ativos de bolsa brasileira compatíveis podem ser avaliados por cotação brapi de mesma moeda. Fundos, renda fixa, títulos, ativos internacionais e criptomoedas podem ter suas operações e seus custos registrados. Cada ativo também aceita avaliações privadas por unidade informadas pelo usuário, úteis para renda fixa, fundos e ativos sem cotação externa. As avaliações preservam sua data de referência e a ordem de cadastro. Não há conversão de câmbio ou cálculo fiscal automático. Posições sem cotação deixam a avaliação consolidada em aberto. Valores de carteiras em moedas diferentes são exibidos em grupos separados. A série de 30 dias reprocessa o histórico de operações corrigido por estornos. A série usa cotações do próprio dia ou avaliações manuais de até 30 dias. Dias com posição em aberto e cotação ausente são omitidos da linha de valor.

## Integrações

- [brapi — documentação](https://brapi.dev/docs), [planos](https://brapi.dev/pricing), [frequência](https://brapi.dev/faq/qual-a-frequencia) e [termos](https://brapi.dev/legal/terms-of-use). O conector consulta cotações em BRL dos símbolos configurados. Usa token Bearer nos símbolos que exigem chave e aceita o conjunto público autorizado sem token. O plano gratuito documenta 1.000 requisições mensais e a frequência aproximada de 30 minutos. A composição local inicial usa intervalo de 120 minutos. A configuração é limitada pelo orçamento mensal informado por instância. Múltiplas instâncias e reinícios podem aumentar o volume total. Habilitar redistribuição comercial depende do plano e dos direitos aplicáveis.
- [BCB SGS — Meta Selic, série 432](https://dadosabertos.bcb.gov.br/dataset/432-taxa-de-juros---meta-selic-definida-pelo-copom). Série diária ODbL, em percentual ao ano. O conector consulta uma janela de 45 dias com filtros explícitos e intervalo de 12 horas. O caminho de dados público consultado dispensa credencial.
- [CoinCap API 3.0](https://pro.coincap.io/api-docs) e [planos](https://pro.coincap.io/pricing). A documentação oficial lista preços, mercado e dados de criptomoedas. O conector opcional usa token Bearer, os identificadores oficiais de BTC, ETH, SOL, ADA e DOGE e valores em USD. O padrão consulta BTC, ETH e SOL a cada 12 horas. O plano gratuito informa 500 créditos por mês e 5 chamadas por minuto. O serviço usa orçamento configurável com reserva de dois créditos por chamada. As condições da conta e os direitos de distribuição precisam ser confirmados antes da ativação comercial. A verificação com token real permanece em aberto.

O job usa timeout, grava a fonte, a data de observação e a última consulta bem-sucedida. Uma falha preserva as observações anteriores e é registrada nos logs. A interface indica dados antigos. Sem dados sincronizados, as telas exibem estado vazio. A rota legada `/api/market/history` usa 30 dias. A rota `/api/market/series` aceita janelas maiores e consulta o histórico do provedor quando disponível. As variações de 24 horas, 7 dias e 30 dias exigem observações comparáveis próximas de cada referência e aparecem como indisponíveis quando a amostra é insuficiente. Os favoritos são configurados por usuário.

Os alertas de preço usam a moeda da cotação da brapi ou do CoinCap. Variações de 24 horas exigem uma observação da mesma moeda entre 24 e 30 horas antes do dado avaliado. Alertas de concentração só usam a carteira do titular na moeda da posição, com avaliação recente para todas as posições abertas. Metas ativas podem disparar por percentual atingido ou dias até o prazo. As condições disparam uma vez por cruzamento e rearmam quando o valor volta para o outro lado do limite. Os disparos ficam na interface de alertas. O worker consulta o cache e os dados pessoais a cada minuto por padrão.

## Visão de mercado e séries

Mercado e Minha carteira têm navegação própria. Mercado apresenta as observações compartilhadas e os favoritos. Minha carteira agrega os ativos e operações pessoais. O navegador consulta o cache da API a cada minuto enquanto o painel está visível. Os intervalos e os limites das chamadas externas continuam definidos pelos jobs de cada provedor.

`GET /api/market/series?source=BCB%20SGS&symbol=SELIC-META&days=90` devolve as observações da janela, a contagem, as datas de cobertura e os extremos observados. Os valores aceitos para `days` são 1, 7, 30, 90 e 365. Omitir o parâmetro consulta a cobertura máxima disponível. A resposta sinaliza quando a cobertura é parcial ou pode ser ampliada. Séries densas são amostradas por intervalo de tempo com pontos reais. O cálculo dos extremos usa todas as observações da janela. A rota anterior `/api/market/history` mantém o limite de 30 dias e o seu formato.

Nome, capitalização e logo são opcionais. Os logos da brapi vêm de `icons.brapi.dev`. Quando a cotação da brapi não identifica a classe, o operador pode classificar símbolos confirmados em `FINTRACK_BRAPI_CLASSES`, por exemplo `PETR4=stock,HGLG11=fii`. Os filtros aceitam ações, ETFs, FIIs, fundos, renda fixa, criptomoedas e indicadores. O catálogo local continua limitado aos símbolos configurados e às respostas efetivamente recebidas. A ordenação de preço agrupa por moeda e a de volume agrupa por fonte para preservar as unidades de cada provedor.

Os gráficos usam séries dos provedores e, quando indisponíveis, podem usar snapshots existentes com origem identificada. Janelas longas podem mostrar cobertura parcial. Janelas com menos de dois pontos mostram um estado sem gráfico. Máximas e mínimas usam os valores da série retornada. O catálogo lista ativos que ainda podem estar sem cotação acompanhada. Consulte a [auditoria de prontidão](IMPLEMENTATION_CHECKLIST.md) para o retrato da cobertura local.

## CoinCap com duas consultas por dia

No Render, habilite `Market__CoinCapQuotesOnly=true` junto das variáveis de ativação, token e símbolos. A aplicação agrupa os símbolos em uma chamada e reserva no PostgreSQL no máximo uma tentativa por janela UTC, das 00h às 12h e das 12h às 00h. Falhas e reinícios consomem ou respeitam a mesma reserva. O limite vale para as chamadas desta instalação. Uso externo da mesma chave e a cobrança por volume de resposta continuam sujeitos ao provedor.

O modo pausa a sincronização externa do catálogo e do histórico do CoinCap. Cotações, catálogo e séries já salvos no PostgreSQL continuam disponíveis para todas as contas. Cada cotação indica a data de referência e o estado de atualização. Se uma janela recente não tiver observações, a API pode servir o último período histórico armazenado e sinaliza esse recuo. As duas cotações periódicas alimentam novos snapshots. No Compose, use `FINTRACK_COINCAP_QUOTES_ONLY=true`.

## Ativação local

Use um arquivo `.env.market.local` ignorado pelo Git. A brapi aceita `PETR4,VALE3,ITUB4,MGLU3` sem token. Para outros símbolos, informe `FINTRACK_BRAPI_TOKEN` e ajuste a lista e o orçamento do plano. A CoinCap usa `FINTRACK_COINCAP_TOKEN` e inicia com BTC, ETH e SOL. Enquanto a chave CoinCap estiver vazia, o worker não consulta esse provedor.

```sh
docker compose --env-file .env.market.local -p fintrack-v2 -f docker-compose.yml -f compose.fintrack-2.yml up -d --wait
```

A primeira sincronização grava o primeiro snapshot disponível de cada ativo. As variações e o gráfico aparecem conforme houver observações comparáveis.

## Catálogo amplo

A aba Catálogo consulta `GET /api/market/catalog` com paginação, provedor e busca local por nome ou símbolo. A busca nunca aciona chamadas aos provedores. O catálogo da brapi percorre as páginas públicas de `/api/quote/list`, com ações, BDRs, ETFs e fundos listados, incluindo FIIs. O valor de fechamento dessa lista é só uma referência quando o provedor não informa o horário da cotação. A listagem completa do Tesouro Direto da brapi exige o plano Pro.

A CoinCap percorre `/v3/assets` com a chave configurada, conservando o identificador do provedor para distinguir moedas com o mesmo símbolo. O orçamento configurável `FINTRACK_COINCAP_CATALOG_CREDITS` limita a sincronização do catálogo. Cada página é persistida. O cursor e o consumo estimado de créditos são persistidos. A coleta respeita a pausa informada pelo provedor, retoma páginas incompletas e abre uma nova janela de orçamento após 31 dias. As cotações de BTC, ETH e SOL no painel principal usam a coleta periódica já configurada, em uma requisição agrupada quando há mais de um ativo.

Habilite os catálogos com `FINTRACK_BRAPI_CATALOG_ENABLED=true` e `FINTRACK_COINCAP_CATALOG_ENABLED=true`. O catálogo representa os ativos retornados pelos endpoints habilitados. Consultas de catálogo têm cobertura e frequência distintas das séries históricas e das cotações acompanhadas.

## Gráficos de métricas

O gráfico principal mostra a evolução do preço ou do indicador. A janela selecionada também delimita os extremos exibidos no resumo. Séries de volume e capitalização ficam em uma seção expansível quando há observações. O volume de cotação da CoinCap representa USD negociados em 24 horas. A brapi informa volume em unidades negociadas. A Meta Selic usa a série de taxas em percentual ao ano.

A série retorna `volume` e `marketCap` como campos opcionais em cada observação. Quando existe apenas um ponto, ele aparece com indicação de cobertura. Detalhes abertos pelo catálogo também podem consultar a fonte externa por identificador.

## Indicadores na tela Mercado

O quadro Indicadores econômicos mostra a Meta Selic (SGS 432, % ao ano), o dólar PTAX de venda (SGS 1, BRL por USD) e o IPCA mensal (SGS 433, % no mês). Os valores usam a data de referência de cada série. Um clique abre o histórico correspondente. A coleta programada do BCB usa janelas de 45 dias, 365 dias e 730 dias respectivamente. Uma falha de série preserva o histórico anterior e aparece nos logs.

O quadro Movimento dos ativos conta altas, quedas, estabilidade e cotações sem variação comparável no período selecionado, de 24 horas a 1 ano. A contagem usa os ativos da aba Cotações, exclui indicadores econômicos e sinaliza a cobertura da comparação. Altas e quedas abrem a lista correspondente. O Catálogo continua disponível para pesquisar ativos que ainda não têm acompanhamento periódico.

## Auditoria de UX/UI do Mercado e da carteira

### Diagnóstico

O Mercado já oferecia indicadores econômicos, filtros, catálogo e histórico de métricas. Os detalhes ocupavam a tela da listagem, as maiores altas e quedas não tinham destaque próprio na visão geral e faltava comparação entre ativos. Alguns gráficos usavam cor fixa para valores positivos e negativos, e a carteira misturava visualmente evolução patrimonial e resultado. O histórico curto permitia observar preços sem oferecer uma base válida para calcular a variação de todas as janelas.

### Melhorias

- O painel destaca indicadores econômicos, cobertura do período, maiores altas e quedas e criptomoedas. Os detalhes têm uma tela própria. O retorno preserva busca, filtros, ordenação e período da listagem.
- Preço, volume, capitalização, taxas e extremos permanecem em gráficos com suas respectivas unidades. Eixos, legendas, estados de disponibilidade, dicas de leitura e observações recentes ajudam a interpretar as séries.
- A comparação aceita até três ativos. Usa o último preço observado de cada dia UTC em comum e toma a primeira data em comum como base de 0%. Cada ativo é comparado na sua moeda de cotação, sem conversão cambial. Exige ao menos dois dias em comum.
- Minha carteira separa evolução patrimonial, aportes, resgates, distribuição e resultado por posição. Os fluxos vêm do histórico de operações confirmado, com a base acumulada anterior ao período deduzida para obter o movimento diário. O cálculo existente da rentabilidade pessoal foi preservado.
- Variações positivas usam verde, sinal de mais e seta para cima. Variações negativas usam vermelho, sinal de menos e seta para baixo. Zero e dados indisponíveis têm textos próprios em cor neutra. Os gráficos com múltiplas séries também usam legendas e traços distintos. O contraste dos eixos e dos tooltips foi ajustado para o tema escuro.

### Dados e cobertura

As cotações usam snapshots da brapi e da CoinCap, e as séries econômicas vêm do Banco Central. O catálogo tem cobertura mais ampla que as séries históricas. Uma janela com poucos pontos pode permitir inspecionar os preços observados e ainda não permitir exibir a variação da janela completa. Valores indisponíveis, lacunas e a idade da última cotação são sinalizados na interface. Volume, capitalização e renda fixa dependem da cobertura do provedor.

### Verificação

O lint e o build do frontend passaram, assim como 38 testes web e 76 testes .NET. A cobertura inclui sinais, formatação em português, comparação por datas observadas em comum, histórico insuficiente e retorno dos detalhes preservando o contexto da listagem.

A pilha Docker local foi reconstruída. API, frontend e banco ficaram saudáveis. Seis testes de integração rodaram pelo frontend local, incluindo os fluxos diários da carteira, autenticação e validação do catálogo e da série de mercado. No Chrome desktop, a sessão local exibiu os indicadores econômicos e a cotação real de Bitcoin. Foram conferidos o acesso ao detalhe com volume e capitalização, o retorno à listagem e a navegação pelo teclado.

Ficaram pendentes a checagem visual em notebook, tablet e celular, a validação em leitor de tela e a cobertura dedicada de tooltip e responsividade. A sessão local consultada ainda não tinha cotações comparáveis para preencher os rankings de 24h. O cálculo com dados em comum foi validado por testes automatizados.

## Reestruturação da lista e do histórico

A auditoria encontrou três colunas de desempenho concorrendo com a cotação, preços monetários com até dez casas decimais e rótulos dia/mês repetidos em séries intradiárias. A listagem e o cálculo das variações dependiam de observações armazenadas. Essas observações eram globais, mas um ambiente recente tinha pouca cobertura mesmo quando o provedor já oferecia anos de histórico.

A listagem exibe uma variação por ativo, comandada pela janela global de 24h, 7, 30, 90 ou 365 dias. A cotação aparece imediatamente e as variações históricas são consultadas em seguida. Preços comuns têm duas casas decimais. Preços abaixo de um centavo usam precisão adaptativa. Preço e volume são ordenados dentro de grupos comparáveis de moeda e unidade. A ausência de base válida exclui a cotação dos rankings. O cálculo usa uma base da mesma moeda anterior ao alvo da janela, dentro da tolerância definida.

O detalhe usa um gráfico principal em escala temporal, com horários de São Paulo para cotações e datas UTC para séries de referência do BCB. Mínima e máxima são extremos das observações, volume e capitalização ficam em uma seção expansível quando existem séries para essas métricas. O catálogo abre o histórico usando o identificador do provedor, preservando moedas diferentes que compartilham o mesmo símbolo. O histórico de acompanhamento e a carteira pessoal mantêm fontes separadas.

| Fonte | Endpoint | Cobertura |
| --- | --- | --- |
| CoinCap | `GET /v3/assets/{slug}/history` | Criptomoedas em USD. A aplicação solicita intervalos de 15 minutos para 24h, de 1 hora para 7 dias e diários para janelas longas. No máximo, percorre janelas diárias de até 365 dias para trás em lotes. A próxima consulta retoma a coleta a partir da observação diária mais antiga já armazenada. O endpoint de preços não fornece volume ou capitalização históricos. |
| brapi | `GET /api/quote/{ticker}?range=…&interval=…` | Ativos da B3 com cobertura e autorização no plano. Preços em BRL e volume quando informado. A aplicação tenta o máximo e recorre a janelas menores quando o plano rejeita a maior. |
| BCB SGS | `GET /dados/serie/bcdata.sgs.{id}/dados` | Selic, dólar PTAX e IPCA usam as séries oficiais já coletadas. O máximo corresponde à cobertura armazenada pelo coletor, com frequência diária nos indicadores diários e mensal para o IPCA. |

O endpoint `GET /api/market/series` entrega origem, abrangência, unidade e granularidade. O endpoint `GET /api/market?days=…` complementa as cotações com a variação da janela solicitada. A comparação usa apenas datas em comum e preserva a moeda própria de cada ativo. Nenhuma lacuna recebe preço sintético.

As séries de mercado ficam em `MarketHistoricalPrices`, com chave por fonte, identificador, granularidade, moeda e horário de referência. A precisão numérica original fica no banco. O cache em memória e a atualização sob demanda reduzem novas consultas. As chamadas de histórico à CoinCap são espaçadas, e a API aplica a pausa indicada em HTTP 429, usa dados externos previamente gravados quando disponíveis e sinaliza quando recorre ao histórico de acompanhamento. A resposta traz até aproximadamente 600 pontos, preservando os extremos da janela para os resumos e o primeiro e último pontos para o gráfico.

Documentação dos provedores. [Histórico da brapi](https://brapi.dev/docs/acoes) e [OpenAPI da CoinCap](https://rest.coincap.io/api-docs/).

### Validação local da reestruturação

- O lint e o build web passaram. Foram aprovados 40 testes do frontend, 78 testes .NET e seis testes de integração contra a pilha Docker.
- Uma conta nova sem posições consultou os seis períodos de PETR4. A janela máxima forneceu 6.674 pregões desde 03/01/2000. O PostgreSQL armazenou todos os 6.674 pontos diários, e o gráfico recebeu a série reduzida com o primeiro e o último ponto preservados.
- Bitcoin, Ethereum e Solana devolveram 96 pontos de 15 minutos para 24h. Solana também devolveu 166 pontos de uma hora para sete dias. O gráfico de Bitcoin mostrou a origem CoinCap no Chrome. A consulta de 90 dias de PTAX devolveu 60 observações oficiais.
- A CoinCap informou HTTP 429 e cinco chamadas por minuto no plano local. Uma tentativa posterior de 30 dias para BTC e ETH aproveitou as séries externas persistidas, com sete datas UTC em comum. A interface informou a cobertura incompleta. O histórico máximo de criptomoedas foi preparado para avançar em lotes e retomar do ponto mais antigo salvo, mas o plano limitou a verificação da cobertura máxima real.
- O teste local adicionou e removeu BTC dos favoritos. A aba de cotações permanece separada da carteira, e os favoritos continuam vinculados aos ativos com cotações acompanhadas.
- O navegador foi usado em desktop e com largura reduzida por zoom. A rolagem horizontal observada motivou um ajuste nos contêineres dos gráficos. A validação em aparelho físico e a cobertura de classes que exigem credencial ou plano da brapi ficaram pendentes. As duas capturas mencionadas no pedido não acompanharam as mensagens.

Na versão final, a conta nova abriu Bitcoin em 24h com os 96 pontos do cache externo persistido. A comparação BTC/ETH continuou com sete datas em comum na janela de 30 dias. O teste de DOGE, ativo sem snapshot local, chegou à consulta de histórico e exibiu indisponibilidade porque não havia série externa acessível naquela tentativa. A inspeção em largura reduzida no Chrome confirmou a quebra do seletor em duas linhas e a ausência da rolagem horizontal observada antes do ajuste.

## Padronização da lista e cobertura dinâmica

A lista mantém as mesmas colunas e os mesmos campos para ações, criptomoedas e indicadores. Variação e volume indisponíveis ocupam seus lugares com texto neutro. A cotação e sua data de referência permanecem visíveis, inclusive quando o último valor conhecido está desatualizado. A data de consulta aparece separadamente no detalhe.

O detalhe abre em **Máximo histórico**. A API calcula as janelas disponíveis a partir da primeira e da última observação da série real e devolve seus resumos e pontos na mesma resposta. Uma janela precisa ter pelo menos duas observações e cobertura perto da sua data inicial. Janelas que apenas repetem o máximo ficam de fora. A janela de 24 horas pode usar a série intradiária já armazenada, quando a cobertura é suficiente. A troca de janela acontece no navegador. A importação progressiva da CoinCap continua na abertura da tela enquanto a fonte puder ampliar a cobertura.

A brapi tenta a janela máxima e, se recusada, consulta janelas sucessivamente menores conforme o plano. A CoinCap usa o identificador do ativo e retoma a importação em lotes. O SGS consulta Meta Selic, IPCA mensal e dólar PTAX em intervalos de até nove anos, dentro do limite oficial de dez anos para séries diárias. A série PTAX em BRL começa na adoção do real, evitando rotular valores de moedas anteriores como reais. O gráfico distingue os dados do provedor armazenados no FinTrack dos snapshots de acompanhamento.

As séries longas preservam início, fim, mínimos e máximos locais de cada grupo de observações, com no máximo 600 pontos por janela. A API sinaliza lacunas detectadas antes da redução. Os resumos usam os valores originais da janela.

### Validação no Docker em 03/12/2026

A compilação de imagens pelo BuildKit deixou de avançar enquanto o PostgreSQL local reinicializava. Após reiniciar o serviço do banco com o volume preservado, a validação usou os binários e os arquivos web compilados no host, montados nos runtimes Docker locais. A aplicação de validação ficou disponível em `http://localhost:18101/market`.

| Ativo | Provedor | Datas observadas | Observações | Situação |
| --- | --- | --- | ---: | --- |
| Bitcoin | CoinCap | 27/11/2026 a 03/12/2026 | 573 | Cache externo de 15 minutos |
| Dólar PTAX | BCB SGS | 01/07/1994 a 03/12/2026 | 8.138 | Série em reais |
| Ethereum | CoinCap | 27/11/2026 a 03/12/2026 | 573 | Cache externo de 15 minutos |
| IPCA mensal | BCB SGS | 01/01/1980 a 01/10/2026 | 562 | Série mensal |
| ITUB4 | brapi | 20/05/2009 a 03/12/2026 | 4.350 | Máximo retornado |
| MGLU3 | brapi | 02/05/2011 a 03/12/2026 | 3.870 | Máximo retornado |
| Meta Selic | BCB SGS | 05/03/1999 a 03/12/2026 | 6.848 | Uma janela intermediária indisponível |
| PETR4 | brapi | 03/01/2000 a 03/12/2026 | 6.674 | Máximo retornado |
| Solana | CoinCap | 21/11/2026 a 03/12/2026 | 286 | Cache externo de uma hora |
| VALE3 | brapi | 03/01/2000 a 03/12/2026 | 6.668 | Máximo retornado |

Foram aprovados 40 testes web, 82 testes .NET e seis testes de integração. A verificação adicional com os dez ativos conferiu unicidade, ordem dos pontos, limites de tamanho e preservação das extremidades e dos extremos. No Chrome, as linhas de Bitcoin e IPCA exibiram os mesmos campos, e o detalhe do IPCA abriu no máximo com opções compatíveis com dados mensais. A CoinCap limitou a verificação da cobertura máxima de criptomoedas. A Meta Selic manteve as páginas disponíveis e sinalizou a cobertura parcial após uma falha do SGS.
