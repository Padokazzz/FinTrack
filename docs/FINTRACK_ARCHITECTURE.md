# Arquitetura da expansão FinTrack

- Domain contém os ativos, as operações, as observações, as metas, o diário, os eventos de XP e os alertas.
- Application contém contratos, validação e os cálculos financeiros independentes do banco.
- Infrastructure contém serviços de persistência, mapeamentos EF Core e integrações HTTP.
- API configura autenticação JWT, injeção de dependências, controllers e atualização de mercado em background.
- O frontend reutiliza o cliente Axios autenticado, React Query e as rotas protegidas. Cálculos monetários e progresso vêm da API.

Em cada consulta privada, o identificador do dono vem do token. As operações financeiras preservam seus registros estornados. As exclusões explícitas de conta continuam sujeitas às regras da funcionalidade de privacidade. A exportação inclui os novos dados privados. Cotações compartilhadas ficam em tabelas sem identificadores de usuário.

## Endpoints

| Método e caminho | Uso |
| --- | --- |
| GET/POST `/api/investments` | Lista e cadastro de ativos privados |
| PUT `/api/investments/{id}` | Alteração de nome |
| GET/POST `/api/investments/{id}/movements` | Histórico e registro de movimentações |
| POST `/api/investments/{id}/movements/{movementId}/reversal` | Estorno com revalidação da posição |
| POST `/api/investments/{id}/manual-prices` | Registrar avaliação privada por unidade |
| GET `/api/investments/portfolio` e `/api/investments/portfolio/history` | Posições, agregação e histórico de 30 dias por moeda |
| GET `/api/market` e `/api/market/history` | Cache de mercado, variações e histórico |
| GET/PUT/DELETE `/api/market/favorites` | Favoritos privados |
| GET/POST `/api/goals` e PUT `/api/goals/{id}` | Consulta, criação e edição de metas |
| POST `/api/goals/{id}/allocations` e DELETE `/api/goals/{id}/allocations/{transactionId}` | Vincular e desvincular receita |
| POST `/api/projections` | Simulação de três cenários |
| GET `/api/gamification` | Níveis, missões, conquistas e histórico de XP |
| POST `/api/gamification/check-in` e POST `/api/gamification/monthly-comparison` | Registrar acesso autenticado e comparar dois períodos reais |
| GET/POST `/api/journal` e PUT/DELETE `/api/journal/{id}` | Diário privado |
| GET/POST `/api/market/alerts` e PUT `/api/market/alerts/{id}` | Alertas e histórico de disparos |

A comparação mensal usa `/api/summaries/monthly` e a seção de carteira usa o mesmo endpoint de investimentos. A migração `AddInvestmentLedger` cria o histórico de investimentos. `AddMarketGoalsJournalAndExperience` acrescenta as tabelas de mercado, metas, alertas, diário e experiência. `AddManualPricesAndMarketFavorites` acrescenta avaliações manuais e favoritos.
