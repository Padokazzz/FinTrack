# FinTrack 2.0 · Auditoria de prontidão

**04/12/2026 · `feature/fintrack-investments-gamification`**

A aplicação está disponível para validação local. A liberação pública da expansão depende da cobertura contratada das fontes de mercado e de homologação com a configuração de publicação. Os dois diretórios 2.0 contêm código e migrações locais, inclusive arquivos ainda fora do índice do Git. API e web precisam ser revisadas e publicadas como versões compatíveis.

## Inventário e cobertura

| Área | Comportamento implementado | Cobertura ou pendência |
| --- | --- | --- |
| Finanças do dia a dia | Contas e cartões, lançamentos com filtros, transferências e estornos, recorrências, amortizações, limites e relatórios. O painel oferece lançamentos rápidos e guia inicial. | Regressão HTTP cobre saldo, concorrência, recorrências e isolamento. |
| Minha carteira | Cadastro por classe, movimentações, estorno, preço manual, posição, custo médio e resultados por moeda. Evolução e distribuição usam os registros do titular. | A análise atual entrega posição, resultado, distribuição e evolução. Benchmark, rentabilidade ajustada aos aportes e análises patrimoniais de longo prazo ficam para uma etapa própria. |
| Mercado | Indicadores, cotações, filtros por classe, busca, ordenação, períodos, favoritos, catálogo e detalhes. Preços usam moeda de origem e formatação adaptativa. Dado ausente ou desatualizado tem estado próprio. | Catálogo tem cobertura superior à das cotações acompanhadas. O comparativo aceita ativos acompanhados e do catálogo, usa datas UTC comuns e permite solicitar as séries na fonte. |
| Histórico | A série principal mostra preço, período, início, fim, mínima, máxima, variação, origem e datas. O volume histórico aparece quando fornecido. Snapshots de acompanhamento ficam identificados. | O máximo pode ser parcial. CoinCap e BCB permitem ampliar o histórico em etapas quando indicado. O histórico de volume do CoinCap não vem com os pontos de preço usados. |
| Metas e simulador | Metas recebem contribuições vinculadas a receitas. Simulador começa com valor inicial, aporte e prazo. As opções avançadas incluem taxas, juros simples ou compostos, inflação, custos e frequência. | Regras financeiras e estados do formulário cobertos em testes. Validar uso por toque e navegação por teclado nas telas completas. |
| Missões e conquistas | Três missões por dia, virada à meia-noite no fuso configurado, seleção pelo contexto, feedback de resposta, XP idempotente, níveis e emblemas por trilha e marcos recorrentes. | Há testes de seleção, dia, XP e missões em conta nova. A ampliação editorial e de atividades pode seguir após a entrega dos fluxos atuais. |
| Diário e análises | Diário privado com criação, edição, exclusão e vínculos opcionais. Comparação mensal de receitas e despesas usa registros do usuário. | CRUD e isolamento verificados por HTTP. A rota do Diário abriu no Chrome na versão atual. |
| Alertas | Preço e variação em 24 horas para ativos acompanhados da brapi e do CoinCap, participação na carteira por moeda, progresso e prazo de metas. Registra disparos e permite pausar ou reativar. | O cálculo usa observações comparáveis e ignora preços faltantes. O histórico de disparos é privado. |
| Perfil e comunidade | Perfil privado por padrão, avatar próprio ou catálogo de animais, capa, cores, bio, interesses, links e vídeo fixado. Separação entre visualização e edição. Emblemas, nível e XP têm controle de visibilidade. | API cobre perfis privados, visibilidade, fotos, capas, links e exportação. Aplicação do tema, contraste, recorte do avatar e reprodução de vídeo precisam de confirmação na imagem do piloto e em navegadores móveis. |
| Seguidores | Seguir e deixar de seguir, contagens e lista pessoal com busca. Perfis privados saem da lista e das contagens enquanto a visibilidade está desativada. | Testado com solicitações concorrentes, auto-seguimento, mudança de visibilidade, exportação e exclusão de conta. O workflow da API executa a descoberta completa dos testes HTTP, inclusive perfis. |

## Fontes e histórico real

A prévia local foi consultada sem autenticação em `/api/market/public-quotes`, `/api/market/catalog` e `/api/market/comparison-history`. São observações desta instalação e desta data. As quantidades mudam com a ingestão e a configuração.

| Fonte | O que a API busca | Evidência local |
| --- | --- | --- |
| brapi | Ativos do mercado brasileiro conforme o catálogo ou a configuração. Série solicitada em 15 minutos para 24 h, 1 hora para 7 dias e diária para 30 dias ou mais. A janela efetiva depende da resposta. | 2.354 entradas no catálogo, 4 cotações acompanhadas. PETR4 retornou 497 datas na série pública de comparação, de 05/12/2024 a 04/12/2026. |
| CoinCap | Criptomoedas em USD. Série solicitada em 15 minutos, 1 hora ou diária conforme a janela. O histórico máximo é ampliado em lotes sujeitos a limites e créditos. | 1.796 entradas no catálogo e 3 cotações acompanhadas. BTC e ETH retornaram 7 datas cada. SOL retornou 13 datas. Os três têm 7 datas em comum. As últimas observações eram de 03/12/2026. A API sinalizou indisponibilidade do provedor para as três cotações. |
| BCB SGS | Indicadores econômicos. A granularidade depende da série, incluindo indicadores diários e mensais. | 3 indicadores na consulta de cotações públicas, com um marcado como desatualizado. |

O comparativo usa apenas dias em comum e normaliza o primeiro deles para 0%. No Chrome, BTC e ETH renderizaram 7 datas, de 27/11 a 03/12, com o seletor em 30 dias. As datas do gráfico correspondem à cobertura disponível. A evidência confirma acesso ao cache compartilhado e identifica a lacuna para comparações mais longas. A disponibilidade de todo o histórico diretamente nas APIs externas e a atualização contratada por classe ainda precisam ser homologadas. A interface de Mercado exige sessão, mas o usuário pode consultá-la com carteira vazia.

## Prontidão para publicação

| Prioridade | Item | Evidência e conclusão esperada |
| --- | --- | --- |
| Alta | Vídeo no piloto | API e Nginx autorizam `www.youtube-nocookie.com` para o iframe. A UI mantém reprodução manual. |
| Alta | Cobertura e orçamento de mercado | A prévia tem 4.150 entradas de catálogo e 10 cotações ou indicadores compartilhados. Confirmar plano, atribuição, permissão de redistribuição, cotação recente, cobertura por ativo e janela, consumo de créditos e recuperação após limites ou indisponibilidade. |
| Alta | Permissões do papel de execução | O provisionamento inclui leitura, inserção e atualização de `RecurrenceAmortizations`. A migração aplica o grant em instalações onde o papel já existe. |
| Alta | Homologação da entrega | Revisar e versionar os arquivos locais nos dois repositórios. Rodar CI e a imagem do piloto em homologação com papéis de migração e execução, HTTPS, verificação por e-mail real, backup e restauração exercitada. As evidências deste relatório são locais. |
| Média | Cobertura automática e visual | Cobrir navegação completa, atalhos, tema escuro, contraste com cores personalizadas, foco e toque. Testar Chrome, Safari e dispositivos móveis. O teste de desktop desta auditoria foi amostral. |
| Média | Recuperação de arquivo de rota | A tela de erro oferece recarregamento. O Nginx responde 404 para arquivos de `/assets/` inexistentes. A prévia Vite devolveu o HTML de entrada para um arquivo inexistente. Validar uma aba com build antigo durante a troca da imagem. |
| Média | Lacunas de produto | Ampliações editoriais do catálogo de missões e análises patrimoniais avançadas ficam para a próxima etapa de produto. Se a Comunidade for aberta ao público geral, definir o fluxo de denúncia, bloqueio e suporte. |

## Verificações da revisão

| Verificação | Resultado |
| --- | --- |
| API xUnit | 106 aprovados. |
| Frontend Vitest | 67 aprovados em 26 arquivos. |
| Frontend lint e build | Aprovados. |
| Dependências | npm audit e consulta NuGet a dependências diretas e transitivas retornaram sem alertas. |
| Aplicativos nativos | Builds e testes Tauri para macOS, Android e iOS pendentes. O ambiente desta auditoria não tem `cargo`. |
| HTTP via API local e PostgreSQL em Docker | 42 aprovados de 45 na prévia. Três casos foram executados no ambiente isolado. |
| Inicialização em PostgreSQL 16 vazio e HTTP isolado | 48 cenários distintos aprovados com o papel `fintrack_runtime`. Inclui integridade de amortizações, e-mail local, os cinco tipos de alerta, rearme, isolamento e comparação de ativo do catálogo sem snapshot. |
| API pelo proxy da prévia | Mercado compartilhado respondeu sem sessão. Carteira, diário, favoritos e diretório retornaram 401 sem sessão. |
| Chrome desktop | Abertura do Mercado, comparativo BTC/ETH, Diário e formulário básico do Simulador com opções avançadas recolhidas. |
| Docker | A migração foi aplicada no banco da prévia. A imagem do piloto foi montada e executada localmente. Health check, rota web, API, CSP para vídeos e resposta 404 para arquivo estático ausente passaram. A validação com HTTPS, remetente e ambiente de produção continua pendente. |

As 16 migrações desta expansão começam em `20261203132858_AddInvestmentLedger` e terminam em `20261204160946_ExpandMarketAlerts`. A última preserva os alertas existentes como alertas de preço da brapi. A importação de extratos mantida nos diretórios originais está fora da base desta branch.

Consulte o [README da API](../README.md), o [guia Docker](LOCAL_DOCKER_SETUP.md), as [regras de gamificação](GAMIFICATION_RULES.md) e a [documentação de mercado](INVESTMENTS_AND_MARKET.md).
