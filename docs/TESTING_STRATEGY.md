# Estratégia de testes

- xUnit valida custo médio, taxas em entradas e saídas, liquidação total, revalidação de estorno, juros, inflação, impostos, aportes intercalados e respostas controladas de brapi e CoinCap, disparo e rearme de alertas.
- A suíte HTTP de investimentos valida autenticação, dois usuários, idempotência, posição, estorno, meta, alocação única, diário e XP em PostgreSQL.
- A suíte Web testa estados de carregamento e ausência de dados, erro HTTP, criação de ativo, atualização da lista e formulário do simulador. Os testes existentes preservam cobertura de autenticação, contas, lançamentos, recorrências e privacidade.
- O Compose isolado viabiliza testar a aplicação de migrations, os health checks e o proxy web no navegador sem usar o banco do ambiente padrão.
- Cobertura adicional em aberto inclui simultaneidade dos novos fluxos, disparo ponta a ponta com cotações em ambiente integrado, falha e retomada do job, estados dos gráficos e validação de todas as rotas no navegador.

Use provedores com respostas controladas nos testes automatizados. Para smoke de integração externa, habilite apenas o provedor aplicável ao ambiente e confirme fonte e horário na interface.
