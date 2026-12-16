# FinTrack API

API REST em **ASP.NET Core 10** e **PostgreSQL** para o FinTrack. O piloto publicado usa Render para servir a API e o frontend React na mesma origem HTTPS, com o banco no Neon.

[Abrir o FinTrack](https://fintrack.thecodefy.com/) · [Health check](https://fintrack.thecodefy.com/health) · [Repositório do frontend](https://github.com/Padokazzz/fintrack-web) · [Aviso de privacidade](https://fintrack.thecodefy.com/privacy)

## Estado do FinTrack 2.0

A branch `feature/fintrack-investments-gamification` reúne a expansão validada localmente. O endereço do piloto acima identifica a aplicação publicada. Esta revisão está em homologação local. Consulte a [auditoria de prontidão](docs/IMPLEMENTATION_CHECKLIST.md) para resultados, limitações e pendências de publicação.

| Módulo | O que está disponível |
| --- | --- |
| Investimentos | Cadastro por classe, movimentações, estorno, preço manual, custo médio, resultados realizado e não realizado, distribuição e evolução da carteira por moeda. |
| Mercado | Catálogo e cotações de brapi e CoinCap, indicadores BCB SGS, favoritos, detalhes por período e comparação percentual com base comum. A cobertura depende da fonte e do cache. |
| Planejamento | Metas com contribuições ligadas a receitas e simulador de juros compostos com cenários, inflação e custos opcionais. |
| Missões | Três missões por dia, renovação à meia-noite no fuso configurado, explicação de acertos e erros, XP, níveis sem teto de produto e emblemas por trilha. |
| Diário e análises | Diário privado, comparação mensal de receitas e despesas e gráficos de carteira. |
| Alertas | Preço e variação em 24 horas de ativos acompanhados, concentração por moeda e marcos de progresso e prazo de metas. Disparos ficam no app. |
| Comunidade | Perfil de visibilidade opcional, avatar, capa, cores, links, vídeo em destaque, emblemas e XP opcionais, aplausos e seguidores. |

O catálogo de mercado é compartilhado. Cotações e histórico do comparativo também têm rotas de leitura anônimas. Favoritos, carteira, metas, diário, alertas e o detalhe histórico autenticado permanecem vinculados à sessão. A Comunidade é acessível a usuários autenticados e os perfis seguem a visibilidade escolhida pelo titular.

## Documentação da API

Com a API local em execução no ambiente de desenvolvimento, abra o [Swagger local](http://localhost:8080/swagger/index.html) para consultar os contratos e testar os endpoints.

![Swagger local do FinTrack com rotas de recorrências, amortizações e relatórios](docs/images/swagger-local.png)

## Funcionalidades

- Cadastro com confirmação de senha, verificação por e-mail e recuperação de senha por código.
- Autenticação JWT com renovação por cookie HttpOnly e isolamento dos registros por usuário.
- Contas, cartões vinculados e cálculo de limite usado e disponível.
- Categorias, lançamentos paginados, filtros e transferências com reversão.
- Recorrências mensais com forma de pagamento, confirmação manual, edição de parcelas futuras e agenda de 30 dias.
- Amortizações por valor ou parcelas finais, economia acumulada por dívida e verificação de integridade HMAC-SHA256 do histórico.
- Resumo semanal, limites mensais, relatórios por categoria e exportação CSV.
- Exportação ou exclusão do cadastro mediante confirmação da senha.

## Tecnologias

| Área | Tecnologias |
| --- | --- |
| Linguagem e plataforma | C# · .NET 10 · ASP.NET Core |
| Persistência | Entity Framework Core · PostgreSQL |
| Autenticação | JWT Bearer |
| Validação | FluentValidation |
| Documentação | Swagger · OpenAPI |
| Testes | xUnit · Moq · FluentAssertions |
| Ambiente | Docker · Docker Compose |

## Arquitetura

A solução utiliza uma organização inspirada em Clean Architecture, mantendo regras de negócio e contratos separados dos detalhes de infraestrutura.

```text
FinTrack.Api
FinTrack.Application
FinTrack.Domain
FinTrack.Infrastructure
FinTrack.Tests
```

| Projeto | Responsabilidade |
| --- | --- |
| `FinTrack.Domain` | Entidades, enums e conceitos centrais do domínio. |
| `FinTrack.Application` | Casos de uso, DTOs, interfaces e validadores. |
| `FinTrack.Infrastructure` | Persistência, Entity Framework Core, repositórios e implementações técnicas. |
| `FinTrack.Api` | Endpoints HTTP, middlewares, Swagger e composição da aplicação. |
| `FinTrack.Tests` | Testes automatizados das regras e componentes da aplicação. |

Visão simplificada das dependências:

```text
Api ───────────────> Application ─────> Domain
 │                       ▲
 └────> Infrastructure ──┘
                 │
                 └───────────────────> Domain
```

A camada de domínio não depende dos projetos externos.

## Estrutura do repositório

```text
src/
├── FinTrack.Api/
│   ├── Controllers/
│   ├── Extensions/
│   ├── Middlewares/
│   └── Program.cs
├── FinTrack.Application/
│   ├── Common/
│   ├── DTOs/
│   ├── Interfaces/
│   ├── Services/
│   └── Validators/
├── FinTrack.Domain/
│   ├── Common/
│   ├── Entities/
│   └── Enums/
└── FinTrack.Infrastructure/
    ├── Authentication/
    ├── Data/
    ├── Extensions/
    └── Repositories/
tests/
└── FinTrack.Tests/
```

## Executar localmente

### Pré-requisitos

- .NET SDK 10 ou superior.
- PostgreSQL local ou Docker.
- Git.

Clone o projeto e restaure as dependências:

```bash
git clone https://github.com/Padokazzz/FinTrack.git
cd FinTrack
dotnet restore
```

Configure a conexão com o banco e as opções JWT em `src/FinTrack.Api/appsettings.Development.json`. Você pode partir do arquivo de exemplo, quando disponível:

```bash
cp src/FinTrack.Api/appsettings.Development.example.json src/FinTrack.Api/appsettings.Development.json
```

Exemplo de configuração:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=fintrack_db;Username=YOUR_USER;Password=YOUR_PASSWORD"
  },
  "Jwt": {
    "Issuer": "FinTrack.Api",
    "Audience": "FinTrack.Client",
    "Secret": "USE_A_LONG_RANDOM_SECRET_OF_AT_LEAST_32_CHARACTERS",
    "ExpirationMinutes": 60
  }
}
```

Não versione credenciais ou segredos reais. Use variáveis de ambiente ou um gerenciador de segredos em ambientes compartilhados e de produção.

Inicie a API:

```bash
dotnet run --project src/FinTrack.Api/FinTrack.Api.csproj
```

A URL local e a porta são exibidas no terminal. A documentação Swagger fica disponível em `/swagger`.

## Executar com Docker

Para API, web e PostgreSQL juntos, siga o [guia da composição FinTrack 2.0](docs/LOCAL_DOCKER_SETUP.md). As portas padrão são 18000 para o frontend e 18080 para a API. A prévia de homologação usa 18121 e 18120, respectivamente.

A composição 2.0 desativa os provedores externos por padrão. Habilite `FINTRACK_BCB_ENABLED`, `FINTRACK_BRAPI_ENABLED` e `FINTRACK_COINCAP_ENABLED` conforme a configuração e os limites de cada fonte. Os controles de catálogo são independentes. Guarde tokens em um arquivo local ignorado ou no gerenciador de segredos do serviço. Veja a [integração de mercado](docs/INVESTMENTS_AND_MARKET.md).

### API, PostgreSQL, RabbitMQ e Worker

Na raiz do repositório:

```bash
cp .env.example .env
docker compose up --build
```

A documentação da API fica em [localhost:8080/swagger](http://localhost:8080/swagger). O painel do RabbitMQ fica em [localhost:15672](http://localhost:15672) e usa `RABBITMQ_USER` e `RABBITMQ_PASSWORD` do `.env`. O painel e a porta AMQP 5672 ficam restritos à máquina local. O volume do broker conserva filas e mensagens entre reinícios.

```bash
curl -i http://localhost:8080/health
curl -i http://localhost:8080/health/rabbitmq
```

O segundo endpoint abre uma conexão AMQP autenticada com `RabbitMQ.Client`. Retorna HTTP 200 quando o broker está acessível e HTTP 503 quando a conexão falha. O Compose local habilita esse endpoint. A inicialização da API depende do PostgreSQL e segue mesmo durante uma indisponibilidade do RabbitMQ.

Para testar uma mensagem no painel:

1. Em **Queues and Streams**, crie a fila `fintrack.smoke`.
2. Abra a fila e, em **Publish message**, envie o payload `{"source":"smoke-test"}`.
3. Em **Get messages**, selecione **Automatic ack**, leia o payload e exclua a fila de teste.

Para simular uma queda do broker, execute `docker compose stop rabbitmq` e repita os dois checks. O health geral continua retornando 200. Depois de `docker compose start rabbitmq`, o health do broker volta a 200 assim que ele aceitar conexões.

### Outbox de lançamentos

Com `RabbitMq__Enabled=true`, o POST de lançamentos grava `transaction.created.v1` em `OutboxMessages` na mesma transação que grava o lançamento e atualiza o saldo. Isso vale para receitas e despesas criadas pelo endpoint de lançamentos. Transferências e lançamentos gerados por recorrência têm fluxos próprios. O contrato inclui `EventId`, `CorrelationId`, versão, IDs, tipo, valor, moeda contábil BRL e datas. O corpo da mensagem usa JSON com nomes em camelCase.

O publicador lê uma linha por vez com `FOR UPDATE SKIP LOCKED`, publica uma mensagem persistente na exchange `fintrack.transactions` e só preenche `ProcessedAt` após confirmação do RabbitMQ. A fila durável `fintrack.gamification.transaction-created.v1` entrega os eventos ao worker de gamificação. O envio obrigatório permite detectar mensagens sem rota. Uma falha de publicação remarca a próxima tentativa com backoff exponencial de 2 a 60 segundos. Uma interrupção entre a confirmação do broker e o commit no PostgreSQL pode causar reentrega com o mesmo `EventId`.

Para observar o fluxo, pare o RabbitMQ, crie um lançamento no app e consulte o outbox. Ao religar o broker, a linha recebe `ProcessedAt` e a mensagem aparece na fila do painel.

```bash
docker compose exec -T postgres sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"' <<'SQL'
SELECT "Id", "EventType", "CorrelationId", "RetryCount", "NextAttemptAt", "ProcessedAt"
FROM "OutboxMessages" ORDER BY "CreatedAt" DESC LIMIT 5;
SQL
```

No ambiente local, as linhas processadas permanecem disponíveis para inspeção. O Compose local habilita o fluxo e aplica a migração na inicialização. Para habilitar a publicação em outro ambiente, aplique a migração e conceda acesso à tabela para a role de runtime antes de ligar `RabbitMq__Enabled`.

### Worker de gamificação

```mermaid
flowchart LR
    API[FinTrack API] -->|Lançamento, saldo e outbox no mesmo commit| DB[(PostgreSQL)]
    DB -->|Evento pendente| Pub[Publicador da API]
    Pub -->|transaction.created.v1| Rabbit[RabbitMQ]
    Rabbit -->|Fila de gamificação| Worker[FinTrack.Worker]
    Worker -->|Caso de uso de gamificação| DB
    Worker -->|Falha definitiva| DLQ[Fila de mensagens mortas]
```

O worker roda em um container próprio no Compose local. O primeiro lançamento processado rende **5 XP** por usuário e aparece no histórico de gamificação. O caso de uso grava o identificador do evento e a recompensa na mesma transação, usando as chaves únicas de `ExperienceEvents`. Reentregas com o mesmo `EventId` não repetem o efeito. Novos lançamentos também não repetem o bônus de primeiro lançamento. Missões de revisão continuam exigindo a confirmação do usuário.

O consumidor confirma a entrega (ACK) após o commit. Cada tentativa tem até cinco segundos para gravar no banco. Falhas de processamento têm três novas tentativas com intervalos de 1, 2 e 4 segundos enquanto o worker mantém a entrega. Ao reiniciar o worker ou perder a conexão, o RabbitMQ pode reentregar a mensagem e a contagem local de tentativas recomeça. Contratos inválidos e falhas após a última tentativa vão para a fila durável `fintrack.gamification.transaction-created.v1.dead`. O worker confirma a entrega original após o RabbitMQ confirmar o envio para essa fila. Use `docker compose logs -f worker` para acompanhar os IDs do evento e da correlação.

Para ver o fluxo, pare o worker com `docker compose stop worker`, crie um lançamento de uma conta de teste e confira a fila no painel. Inicie o consumidor com `docker compose start worker` e consulte o histórico de XP. Para rodar o teste xUnit de reentrega concorrente, aponte `FINTRACK_WORKER_TEST_DATABASE` para um PostgreSQL de teste com as migrações aplicadas e execute `dotnet test FinTrack.slnx --filter ConcurrentDeliveryOfSameEventCreditsXpOnce`.

No piloto, a API roda no Render e o worker roda em uma VM na Oracle Cloud. Os dois compartilham o PostgreSQL no Neon e usam o mesmo vhost RabbitMQ no CloudAMQP.

### Exportação CSV em segundo plano

`POST /api/reports/csv-exports` recebe `month` e `year` e retorna `202 Accepted` com `reportId` e o cabeçalho `Location`. O pedido e o evento `report.requested.v1` são gravados na mesma transação. A exchange `fintrack.reports` encaminha o evento à fila durável `fintrack.csv.report-requested.v1`. Após esgotar as tentativas, o worker envia a mensagem à fila `fintrack.csv.report-requested.v1.dead` e marca o pedido como falho.

O cliente consulta `GET /api/reports/csv-exports/{id}` e, após receber `ready`, baixa o resultado em `GET /api/reports/csv-exports/{id}/file`. A consulta e o download exigem autenticação e pertencimento do pedido. A geração usa os lançamentos disponíveis no momento em que o worker executa o pedido. O PostgreSQL guarda o CSV por até 24 horas para download, e o worker remove registros expirados a cada hora. Reentregas reutilizam o resultado armazenado. A rota síncrona `GET /api/reports/transactions.csv` continua disponível durante a transição.

### Notificações de alertas

O avaliador de mercado e o `PersonalAlertWorker` detectam cruzamentos de preço, variação, concentração por moeda, progresso de meta e prazo. Com `RabbitMq__Enabled=true`, gravam `alert.triggered.v1` no outbox junto com o novo estado da regra. O publicador encaminha o evento pela exchange `fintrack.alerts`. O `FinTrack.Worker` consome a fila `fintrack.notifications.alert-triggered.v1` e registra a ocorrência no histórico existente em `GET /api/market/alerts`.

A regra continua sendo rearmada quando o indicador cruza o limiar no sentido oposto. O histórico recebe uma notificação por regra e por dia no fuso `Recurrences:TimeZone`. A gravação bloqueia a regra no PostgreSQL durante a checagem de duplicatas, inclusive quando duas entregas chegam juntas. O consumidor usa a política de retentativas do worker e encaminha falhas definitivas a `fintrack.notifications.alert-triggered.v1.dead`. Com RabbitMQ desabilitado, a avaliação continua gravando o histórico diretamente.

Para encerrar:

```bash
docker compose down
```

Para remover também os volumes persistidos:

```bash
docker compose down -v
```

## Testes

Execute a suíte automatizada:

```bash
dotnet test
```

Ou informe o projeto de testes explicitamente:

```bash
dotnet test tests/FinTrack.Tests/FinTrack.Tests.csproj
```

A suíte unitária cobre serviços da aplicação, validadores e regras de cálculo. O GitHub Actions também sobe a API com um PostgreSQL descartável para validar as migrações e os fluxos de transferência, incluindo reversão, concorrência, validação e isolamento entre usuários.

Para repetir a suíte HTTP localmente, use uma instância de desenvolvimento com um banco descartável e o Swagger habilitado. O teste requer Python 3, cria usuários e grava dados nesse banco.

```bash
FINTRACK_TEST_URL=http://127.0.0.1:8080 python3 -m unittest discover -s tests/integration -v
```

A suíte HTTP também cobre carteira, mercado, metas, diário, missões e perfis. Os testes de entrega de e-mail e alteração controlada do histórico de amortização precisam de uma instância descartável com os recursos de teste habilitados. Confira as variáveis nos módulos em [tests/integration](tests/integration).

## Principais endpoints

| Recurso | Método e rota |
| --- | --- |
| Cadastro | `POST /api/auth/register` |
| Login | `POST /api/auth/login` |
| Renovação e encerramento de sessão | `POST /api/auth/refresh` e `POST /api/auth/logout` |
| Contas e cartões | `GET, POST /api/accounts` e `GET, PUT, DELETE /api/accounts/{id}` |
| Recorrências | `GET, POST /api/recurrences` e `PUT, PATCH, DELETE /api/recurrences/{id}` |
| Agenda | `GET /api/recurrences/agenda` |
| Confirmar parcela | `POST /api/recurrences/{id}/occurrences/{date}/confirm` |
| Amortizações | `GET, POST /api/recurrences/{id}/amortizations` |
| Economia da amortização | `PUT /api/recurrences/{id}/amortizations/{amortizationId}/comparison` |
| Resumo semanal e limites | `GET /api/insights` e `PUT /api/insights/limits` |
| Recuperação de senha | `POST /api/auth/forgot-password` e `POST /api/auth/reset-password` |
| Categorias | `GET, POST, PUT, DELETE /api/categories` |
| Transações | `GET, POST, PUT, DELETE /api/transactions` |
| Histórico paginado | `GET /api/transactions/page` e `GET /api/transfers/page` |
| Transferências | `GET, POST /api/transfers` e `GET, DELETE /api/transfers/{id}` |
| Saldo total | `GET /api/summaries/overall-balance` |
| Relatório por categoria | `GET /api/reports/categories?month={month}&year={year}&type={type}` |
| Solicitar exportação mensal assíncrona | `POST /api/reports/csv-exports` |
| Consultar estado da exportação | `GET /api/reports/csv-exports/{id}` |
| Baixar o CSV gerado | `GET /api/reports/csv-exports/{id}/file` |
| Exportação mensal síncrona | `GET /api/reports/transactions.csv?month={month}&year={year}` |
| Carteira e evolução | `GET /api/investments/portfolio` e `GET /api/investments/portfolio/history` |
| Cotações, catálogo e comparação compartilhados | `GET /api/market/public-quotes`, `GET /api/market/catalog` e `GET /api/market/comparison-history` |
| Séries, variações e favoritos | `GET /api/market`, `GET /api/market/series` e `GET, PUT, DELETE /api/market/favorites` |
| Metas, simulação e diário | `/api/goals`, `POST /api/projections` e `/api/journal` |
| Alertas | `GET, POST /api/market/alerts` e `PUT /api/market/alerts/{id}` |
| Missões | `GET /api/gamification` e `POST /api/gamification/missions/{id}/complete` |
| Perfil e comunidade | `/api/profiles/me`, `GET /api/profiles/me/view`, `GET /api/profiles/directory` e `GET /api/profiles/people/{username}` |
| Seguir e deixar de seguir | `PUT, DELETE /api/profiles/people/{username}/follow` e `GET /api/profiles/directory?following=true` |
| Resumo mensal | `GET /api/summaries/monthly?month={month}&year={year}` |

As rotas de consulta, atualização e remoção de recursos individuais também recebem seus respectivos identificadores. Consulte o Swagger para os contratos completos de request e response.

As rotas paginadas aceitam `page` (padrão 1) e `pageSize` (padrão 20, máximo 100). A resposta contém `items`, `page`, `pageSize` e `totalCount`. A rota de transações aplica os filtros por mês, ano, tipo e categoria ao total e aos itens. As listagens anteriores continuam disponíveis para clientes existentes.

Os resumos mensais e o saldo total são calculados no PostgreSQL.

Os campos de tipo nos corpos JSON usam valores numéricos. Por exemplo, `type: 1` representa uma conta corrente na criação de contas e uma receita na criação de categorias ou transações. Valores monetários aceitam até duas casas decimais.

A API retorna `409 Conflict` ao detectar uma alteração concorrente ou ao tentar excluir uma conta com lançamentos ou transferências vinculados. Em caso de concorrência, recarregue os dados antes de tentar novamente.

## Sessões e relatórios

Com verificação de e-mail ativa, cadastro e login podem retornar um desafio. Após a confirmação, a API devolve o JWT e configura o cookie de renovação HttpOnly. O frontend envia credenciais nas chamadas de autenticação. Para renovar ou encerrar uma sessão, envie o cookie e o cabeçalho `X-FinTrack-Session: 1`. Cada renovação troca o segredo do cookie e a sessão vence 30 dias após a criação. O logout revoga a renovação. Os JWTs emitidos seguem seu prazo normal de validade.

Em desenvolvimento, o CORS aceita `http://localhost:5173`. Configure origens explícitas com `Cors__Origins__0`, `Cors__Origins__1` e assim por diante quando precisar de outros endereços.

O relatório soma transações do usuário autenticado por categoria e tipo. O CSV exporta todas as transações realizadas no mês selecionado com data, descrição, conta, categoria, tipo e valor. Campos de texto são escapados para leitura segura em planilhas.

## Recorrências mensais

- `GET /api/recurrences` lista as regras. `POST /api/recurrences` cadastra uma regra com conta, categoria, tipo, primeira data e modo. O valor é obrigatório no modo automático e opcional como estimativa no modo de confirmação.
- `GET /api/recurrences/agenda` mostra ocorrências pendentes, previsões para os próximos 30 dias e os saldos projetados por conta.
- `POST /api/recurrences/{id}/occurrences/{date}/confirm` registra uma ocorrência manual com o valor real. Repetir a confirmação da mesma ocorrência não duplica o lançamento.
- `PATCH /api/recurrences/{id}`, com `paused`, pausa ou retoma. A retomada pula as datas perdidas durante a pausa. Pendências que já foram criadas continuam disponíveis.
- `PUT /api/recurrences/{id}` altera as próximas parcelas. As ocorrências geradas preservam seus dados originais.
- `DELETE /api/recurrences/{id}` exclui regras sem amortizações e suas ocorrências pendentes. Agendamentos com histórico de amortização podem ser pausados. Lançamentos registrados permanecem no extrato.

A primeira data define o dia mensal. Meses mais curtos usam o último dia e os demais voltam ao dia original. O processamento recupera ocorrências vencidas enquanto a API estava desligada. O fuso padrão é `America/Sao_Paulo` e pode ser definido com `Recurrences__TimeZone`. O modo automático registra no FinTrack. Débitos e créditos bancários dependem dos serviços do banco.

Empréstimos e financiamentos usam o mesmo fluxo. A data final encerra as parcelas, e o débito automático exige conta corrente ou poupança. Uma amortização com parcelas abatidas reduz o prazo. A economia compara o total das parcelas restantes antes da amortização com o valor pago mais as parcelas restantes depois. Esse histórico fica separado dos lançamentos de caixa.

## Segurança

A API verifica a assinatura do histórico de amortizações antes de consultar, atualizar ou exportar os dados. Divergências retornam `409 Conflict`. Consulte a configuração do piloto para a chave externa ao banco e a inicialização de históricos existentes.

## Configuração segura do piloto

- Execute a API em `Production`. Defina `AllowedHosts` com o hostname público, `Jwt__Issuer`, `Jwt__Audience` e `Jwt__ExpirationMinutes=15`. Gere um segredo aleatório com `openssl rand -hex 32` e armazene-o como `Jwt__Secret` no serviço.
- Gere uma chave dedicada com `openssl rand -base64 32` e armazene-a como `HistoryIntegrity__Key` no serviço. Guarde uma cópia no gerenciador de segredos e preserve a mesma chave entre deploys.
- Se já existirem agendamentos, valide a origem do histórico antes de assinar. Aplique a migração e execute uma vez `dotnet FinTrack.Api.dll --initialize-amortization-integrity`, com a chave do serviço e acesso temporário ao banco, antes de expor a nova versão. O comando só assina históricos sem assinatura.
- O HMAC detecta alterações, inserções e remoções de amortizações em um agendamento preservado. Uma cópia antiga do banco com assinaturas válidas ou a exclusão do agendamento completo exige uma fonte de auditoria externa para detecção.
- Use o site e a API na mesma origem pública HTTPS, com chamadas relativas a `/api`. Se o ingresso redirecionar HTTP para HTTPS, defina `ReverseProxy__EnforcesHttps=true`. Se ele informar o IP do visitante, configure somente os endereços conhecidos do proxy em `ReverseProxy__KnownProxies__0`, `ReverseProxy__KnownProxies__1` etc. O proxy precisa substituir os cabeçalhos encaminhados. Sem proxies confiáveis, o limite da aplicação usa o IP da conexão. Quando o ingresso usa endereços variáveis, aplique também a limitação por cliente no próprio ingresso.
- A API limita cadastro a 5, login a 10 e renovação/saída a 30 requisições por minuto por IP em produção. Para testar essa proteção fora de produção, defina `Security__LimitAuthRequests=true`.
- Use a credencial restrita do Neon na execução da API. Reserve a conexão direta e o papel de migração para alterações de esquema. Use TLS com validação de certificado e hostname.
- Mantenha `Database__ApplyMigrationsOnStartup=false`. Aplique as migrações antes de iniciar a API, usando a credencial de migração em um ambiente autorizado. Por exemplo, com o projeto e a ferramenta EF disponíveis:

  ```bash
  ASPNETCORE_ENVIRONMENT=Development Database__ApplyMigrationsOnStartup=false \
    dotnet ef database update --project src/FinTrack.Infrastructure --startup-project src/FinTrack.Api
  ```

  Forneça a conexão de migração pelo ambiente do comando, sem incluí-la no histórico do shell. Na API em execução, `ConnectionStrings__DefaultConnection` deve usar uma credencial diferente, com acesso apenas às tabelas e sequências da aplicação, sem permissões de criação ou alteração de esquema.

### Direitos do usuário

O titular autenticado pode solicitar `POST /api/auth/privacy/export` ou
`POST /api/auth/privacy/delete` informando a senha atual. Há um limite
compartilhado de cinco tentativas por minuto por usuário.
A exportação retorna, em JSON versionado, cadastro, contas financeiras,
categorias, lançamentos, transferências, recorrências, ocorrências, limites, carteira, preços manuais, favoritos, metas, diário, XP, alertas, perfil social, aplausos enviados e perfis visíveis que a pessoa segue.
A exclusão é transacional no banco ativo, revoga as sessões de renovação e
impede o uso de tokens de acesso vinculados ao cadastro excluído.

Pedidos que envolvam logs, backups, retenção excepcional ou correção de
dados devem ser tratados pelo canal de privacidade do responsável.

### Código de segurança por e-mail

Em produção a confirmação de e-mail é obrigatória. O cadastro e os acessos
que exigem confirmação respondem com `202` e um identificador de desafio.
A rota `POST /api/auth/verify-email` emite a sessão somente após validar o código.
O código expira em dez minutos, tem cinco tentativas e só pode ser usado uma vez.
Para receber outro código, faça login novamente. Há uma espera de um minuto por conta.

Configure `EmailVerification__From` com um remetente validado e use
`EmailVerification__BrevoApiKey` como segredo do servidor para envio via HTTPS.
Também é possível usar SMTP com STARTTLS por meio de `EmailVerification__Host`,
`EmailVerification__Port`, `EmailVerification__Username` e
`EmailVerification__Password`. O Render Free restringe as portas SMTP usuais,
por isso o envio via HTTPS é a configuração prevista para o piloto.

Por padrão, o código é solicitado após 14 dias sem login ou renovação da
sessão e a cada 30 dias desde a última confirmação. Os prazos podem ser ajustados
com `EmailVerification__InactiveDays` e `EmailVerification__VerifyEveryDays`.
Contas já cadastradas passam pela confirmação na primeira entrada após ativação.

Em desenvolvimento, é possível gravar mensagens de teste em uma pasta local com
`EmailVerification__PickupDirectory` e um remetente fictício. O Compose de
desenvolvimento desativa a confirmação por padrão para preservar os fluxos de
teste sem remetente. Aplique a migração de e-mail antes do deploy.

### Empacotar o piloto no Render

A imagem do piloto serve o React e `/api` na mesma origem. Use revisões compatíveis de ambos os repositórios.
A partir do diretório que contém `fintrack-api` e `fintrack-web`:

```bash
api_ref=1085b21
web_ref=7796178
image="ghcr.io/padokazzz/fintrack-pilot:api-${api_ref}-web-${web_ref}"
api_src=$(mktemp -d)
web_src=$(mktemp -d)
git -C fintrack-api archive "$api_ref" | tar -x -C "$api_src"
git -C fintrack-web archive "$web_ref" | tar -x -C "$web_src"
docker buildx build --platform linux/amd64 --load \
  --build-context fintrack-web="$web_src" \
  --build-arg VITE_PRIVACY_CONTROLLER="NOME DO RESPONSÁVEL" \
  --build-arg VITE_PRIVACY_CONTACT="CONTATO DE PRIVACIDADE" \
  -f "$api_src/Dockerfile.pilot" -t "$image" "$api_src"
docker push "$image"
```

Os commits do exemplo correspondem à imagem usada para validar a exportação assíncrona. Para um novo deploy, atualize as duas referências conforme a versão desejada. Os argumentos de build são informações públicas. Depois de publicar a imagem no GHCR, atualize a referência do serviço no Render para a nova tag. O merge na `main` por si só não atualiza um serviço que usa uma imagem pré-compilada. Configure a porta 8080 e o health check `/health`. Defina `AllowedHosts`, `ReverseProxy__EnforcesHttps=true`, `Database__ApplyMigrationsOnStartup=false`, as variáveis JWT, a chave HMAC e o remetente de verificação.

Em produção, a API usa o papel `fintrack_runtime`. Ao introduzir tabelas, conceda apenas os privilégios exigidos pela aplicação. Em um banco novo, conceda também `SELECT`, `INSERT` e `UPDATE` na tabela `"RecurrenceAmortizations"`. O script de provisionamento inclui essas permissões para instalações novas. A migração `ExpandMarketAlerts` também concede essas permissões quando o papel já existe.

[Deploy de imagens no Render](https://render.com/docs/deploying-an-image) · [Conexões com o PostgreSQL no Neon](https://neon.com/docs/connect/connect-from-any-app)

### Conectar ao Neon

A API aceita a variável de servidor `DATABASE_URL` gerada pelo Neon. O
Npgsql valida o certificado e o hostname do servidor. Uma configuração
explícita em `ConnectionStrings__DefaultConnection` tem prioridade.

Depois de inicializar o projeto e rodar `neon deploy` no workspace que
contém os dois repositórios, execute os comandos da API a partir de
`fintrack-api` usando o arquivo local gerado pela CLI:

```bash
node deploy/with-neon-env.mjs dotnet run --project src/FinTrack.Api
```

O launcher também usa `.env.fintrack.local` se contiver `FINTRACK_DATABASE_URL`
com a credencial restrita. Configure as demais variáveis da API conforme
a seção do piloto. Use a
conexão direta e a credencial de migração para alterações de esquema.
No Render, mantenha a conexão em um segredo do backend e use um papel
de execução restrito. Evite copiar o arquivo de ambiente para o frontend.

### Recuperação de senha

O cadastro exige `password` e `confirmPassword` iguais. Publique a API e o
frontend atualizados juntos. Antes de iniciar a nova versão, aplique a
migração `AddPasswordRecovery`; ela utiliza as tabelas existentes e mantém
os logins das contas já cadastradas.

A recuperação usa o mesmo remetente e as mesmas configurações Brevo/SMTP
da verificação de e-mail. `POST /api/auth/forgot-password` retorna a mesma
resposta `202` para endereços cadastrados ou desconhecidos.
`POST /api/auth/reset-password` recebe o desafio, o código de seis dígitos e
a nova senha confirmada. O código tem uso único, expira em dez minutos e
permite cinco tentativas. Solicite um novo código após um minuto.
A redefinição encerra as sessões antigas, inclusive tokens de acesso já emitidos.

---

Desenvolvido por [Leonardo Padilha](https://www.leonardopadilha.com).

## Conciliação antes de assinar o livro financeiro

A API confere automaticamente o saldo de todas as contas ao iniciar e a cada seis horas. A verificação registra nos logs apenas contagens, sem expor IDs, saldos ou valores. Ao aplicar a migração de assinatura de saldo, a API assina em lotes de até 250 as contas legadas cujo saldo fecha, usando um snapshot consistente. O saldo permanece igual. Contas divergentes continuam aguardando revisão. Novas contas recebem a assinatura na criação e alterações normais verificam a assinatura anterior antes de salvar um novo saldo. Para mudar o intervalo, configure `LedgerReconciliation__IntervalMinutes` (de 5 a 1.440 minutos). A verificação mede consistência interna a partir dos registros disponíveis no banco.

Em uma cópia isolada do PostgreSQL, configure a conexão do `psql` para um usuário de leitura e execute:

```bash
psql -X -f deploy/reconcile-ledger.sql
```

O script usa uma única transação somente leitura. Ele compara o saldo atual com o saldo inicial, receitas, despesas e as duas pontas das transferências. O cartão é conciliado pelo saldo contábil, em que compras reduzem o saldo. A consulta também sinaliza movimentos incompatíveis com o proprietário da conta. A saída contém apenas identificadores de conta e valores, e deve ficar restrita a quem opera a conciliação.

Um saldo diferente pode vir de um ajuste manual legítimo. A API atual altera o saldo nesse fluxo sem guardar uma movimentação correspondente. Investigue cada diferença com extratos ou registros confiáveis antes de adotar o saldo atual como base. Uma saída vazia só mostra que os registros atuais fecham entre si.

A API deriva a chave de assinatura dos saldos a partir de `HistoryIntegrity__Key`, já utilizada para o histórico de amortizações, com um domínio criptográfico distinto. Guarde a chave no gerenciador de segredos, preserve-a entre deploys e aplique a migração antes de iniciar a API. A assinatura vincula a conta, o proprietário e os saldos inicial e atual. Uma movimentação normal verifica o saldo assinado antes de alterá-lo. Ajustes manuais legítimos podem aparecer na conciliação mesmo quando a assinatura do saldo é válida. A assinatura desta etapa cobre o saldo da conta. Assinar cada lançamento e detectar exclusões, remoção de assinaturas ou restauração de um estado antigo requerem controles adicionais, inclusive um ponto de verificação externo.

### Conferir o histórico com extratos externos

Em uma cópia isolada, configure a conexão do PostgreSQL por `PGSERVICE` ou pelas variáveis do `psql`. Com Python 3 e `psql` instalados, execute:

```bash
python3 deploy/verify-ledger-history.py periodos.csv movimentos.csv > conciliacao.json
```

Use CSV UTF-8, campos separados por vírgula, ponto decimal e datas ISO `AAAA-MM-DD`.

- `periodos.csv` tem o cabeçalho `account_id,start,end,opening_balance,closing_balance`. Informe um intervalo inclusivo por conta, o saldo imediatamente anterior ao primeiro dia e o saldo no fim do último dia. Para conferir o histórico completo, cubra todos os movimentos de cada conta e concilie até uma data de corte comum.
- `movimentos.csv` tem o cabeçalho `account_id,date,amount`. Use o UUID da conta no FinTrack, uma linha por movimento e sinal positivo para entradas e negativo para saídas. Inclua as duas pontas das transferências nas contas correspondentes. Para cartão, converta o saldo devedor para negativo e as compras para saídas. As datas do FinTrack são comparadas em UTC. Normalize a data efetiva do extrato antes de executar.

A ferramenta lê os movimentos em um snapshot somente leitura. Ela compara dia, valor e quantidade de ocorrências, inclusive quando movimentos diferentes têm o mesmo efeito líquido no saldo. Também confere os saldos de abertura e fechamento do extrato, o saldo atual do FinTrack e se a cobertura inclui todas as contas e movimentos. O código de saída é `0` sem achados, `1` com achados e `2` se a verificação falhar. Mantenha os CSVs e o JSON fora do Git.

A conferência por data, valor e quantidade identifica diferenças contábeis, mas operações de mesmo dia e valor podem ser indistinguíveis. Use comprovantes para resolver esses casos e ajustes legados. Revise o resultado antes de aprovar uma base para assinatura.

### Worker separado para o piloto

O processo `FinTrack.Worker` pode rodar em uma máquina Docker já disponível, sem publicar portas. API e worker conectam ao mesmo RabbitMQ pelo endereço AMQPS do vhost. Para um piloto de baixo volume, o plano Little Lemur do CloudAMQP é uma opção de broker gratuito. O worker precisa de um host ligado para consumir eventos. O Render Free oferece Web Services que podem suspender por inatividade.

1. Aplique primeiro as migrações EF por conexão direta do Neon, com uma role de migração. Valide em homologação antes de usar o banco do piloto. Para instalações existentes, use `deploy/async-runtime-grants.sql` para a role da API e `deploy/worker-role.sql` para uma role de login separada do worker.
2. Na máquina do worker, copie `deploy/worker.env.example` para `.env.worker` e preencha a conexão PostgreSQL da role `fintrack_worker` e o endpoint `RabbitMq__Uri` com `amqps://`. Restrinja o arquivo ao operador da máquina. Configure o mesmo fuso horário usado pela API.
3. Suba o worker com `docker compose -f compose.worker.yml up -d --build`. Confira os logs com `docker compose -f compose.worker.yml logs --tail=100 worker`. As três filas devem aparecer como ativas antes de ativar a publicação.
4. No Render, configure `RabbitMq__Uri` via segredo e mantenha `RabbitMq__Enabled=false` até validar a conexão do worker e as quotas. Ligue a publicação e solicite um CSV em uma conta de teste. Confira o HTTP `202`, a mudança de estado para `ready`, o download e a mensagem `Processed CSV request` no log do worker. Teste as filas de alertas e gamificação separadamente. Para recuar, desative `RabbitMq__Enabled` e mantenha as filas e o outbox para reconciliação.
5. Acompanhe o uso do Neon e do broker. O CloudAMQP Little Lemur tem cotas de mensagens, conexões e filas. O worker usa o PostgreSQL existente e pode aumentar o consumo do Neon.

[CloudAMQP Little Lemur](https://www.cloudamqp.com/plans/) · [Render Free](https://render.com/docs/free) · [Conexões no Neon](https://neon.com/docs/connect/connection-pooling)
