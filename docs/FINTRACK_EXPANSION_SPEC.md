# Implementação completa: FinTrack 2.0
## Investimentos, mercado financeiro, metas, gamificação e inteligência financeira

Você atuará como engenheiro de software sênior responsável por evoluir o FinTrack, preservando sua arquitetura, funcionalidades existentes, segurança e regras de negócio.

O objetivo é implementar uma expansão completa do FinTrack, transformando-o em uma plataforma de controle financeiro pessoal, acompanhamento de investimentos, planejamento de objetivos e educação financeira com gamificação.

A implementação deverá abranger backend, frontend, banco de dados, integrações externas, testes automatizados e execução local com Docker.

**Não faça deploy em produção, não publique alterações e não faça push sem minha autorização explícita.**

---

# 1. Regras obrigatórias de execução

Antes de escrever código:

1. Analise integralmente os repositórios do backend e frontend.
2. Identifique a arquitetura existente, padrões de código, entidades, serviços, endpoints, autenticação, autorização e estrutura de testes.
3. Leia a documentação existente, especialmente os arquivos em `docs/`.
4. Identifique funcionalidades que já existem e que podem ser reaproveitadas.
5. Identifique possíveis conflitos entre a implementação proposta e a estrutura atual.
6. Apresente um diagnóstico da implementação necessária antes de começar a modificar arquivos.

Não presuma que a estrutura descrita neste documento corresponde exatamente à estrutura atual do projeto. Adapte os nomes e a organização aos padrões existentes.

## Branch de trabalho

Crie uma única branch de trabalho, com o nome:

`feature/fintrack-investments-gamification`

Como backend e frontend estão em repositórios separados, utilize exatamente o mesmo nome nos dois repositórios.

Regras:

- Não trabalhar diretamente na `main` ou `master`.
- Não criar branches adicionais.
- Não realizar merge.
- Não fazer push.
- Não alterar a branch principal.
- Não sobrescrever alterações locais existentes.
- Verificar o estado do Git antes de qualquer operação.
- Se houver alterações não commitadas, preservá-las e solicitar orientação caso exista risco de conflito.

Toda a implementação deverá permanecer nessa branch até a conclusão e aprovação dos testes locais.

## Desenvolvimento seguro

- Preserve as funcionalidades existentes.
- Não remova endpoints, componentes ou entidades sem necessidade justificada.
- Não faça refatorações amplas fora do escopo.
- Não introduza dependências desnecessárias.
- Não duplique regras de negócio entre frontend e backend.
- Regras financeiras devem ser calculadas e validadas no backend.
- Utilize migrations versionadas.
- Implemente testes junto com cada funcionalidade.
- Não utilize dados fictícios em funcionalidades reais.
- Dados de demonstração devem ser claramente identificados e isolados.
- Não desative testes para fazer a implementação passar.
- Não esconda erros com tratamentos genéricos.
- Não deixe funcionalidades parcialmente implementadas apresentadas como concluídas.

---

# 2. Objetivo funcional

Expandir o FinTrack com os seguintes módulos:

1. Controle financeiro existente, preservado.
2. Cadastro e acompanhamento de investimentos.
3. Consulta de cotações e indicadores de mercado.
4. Carteira consolidada de investimentos.
5. Metas financeiras personalizadas.
6. Simulador e projeções financeiras.
7. Sistema de missões, experiência e conquistas.
8. Análises e insights financeiros.
9. Alertas de mercado configuráveis.
10. Diário financeiro e histórico de análises.

Todos os módulos devem funcionar de maneira integrada.

---

# 3. Módulo de investimentos

Implementar uma área completa para registrar, organizar e acompanhar investimentos.

## Classes de ativos

O sistema deverá suportar:

- Criptomoedas: BTC, ETH, SOL e outras.
- Ações brasileiras.
- Ações internacionais, quando suportadas pelo provedor.
- ETFs.
- BDRs.
- FIIs.
- Fundos de investimento.
- Renda fixa.
- Tesouro Direto.
- CDB.
- LCI e LCA.
- Outros ativos cadastrados manualmente.

Não trate todas as classes de investimento da mesma maneira.

Cada classe pode possuir regras próprias de valorização, atualização, tributação, liquidez e cálculo de rentabilidade.

## Cadastro de investimentos

Permitir:

- Cadastrar um ativo.
- Registrar compras e aportes.
- Registrar vendas e resgates.
- Registrar quantidade e preço de aquisição.
- Registrar taxas e custos.
- Informar data da operação.
- Consultar histórico de movimentações.
- Editar informações permitidas.
- Consultar posição atual.
- Excluir ou estornar operações conforme regras de integridade financeira.

Cada investimento deverá estar vinculado ao usuário autenticado.

Não permitir acesso, edição ou exclusão de investimentos pertencentes a outros usuários.

## Carteira

Criar uma visão consolidada com:

- Patrimônio total investido.
- Valor atual da carteira.
- Total aportado.
- Resultado positivo ou negativo.
- Rentabilidade percentual.
- Distribuição por classe de ativo.
- Distribuição por ativo.
- Histórico de evolução patrimonial.
- Desempenho individual de cada investimento.

Distinguir claramente:

- Valorização do ativo no mercado.
- Rentabilidade efetiva da posição do usuário.
- Valores aportados.
- Valores resgatados.
- Resultado realizado.
- Resultado não realizado.

Uma criptomoeda valorizar 10% no mercado não significa que o usuário teve rentabilidade de 10%. Os cálculos devem considerar o preço e a quantidade efetivamente adquiridos.

---

# 4. Mercado financeiro e integrações externas

Criar um módulo de mercado separado da carteira pessoal.

## Mercado

Permitir acompanhar:

- Ativos em alta.
- Ativos em queda.
- Variação nas últimas 24 horas.
- Variação nos últimos 7 dias.
- Variação nos últimos 30 dias.
- Histórico de preços.
- Volume negociado, quando disponível.
- Indicadores relevantes.
- Lista de ativos favoritos.
- Pesquisa de ativos.

## Integrações

Implementar uma arquitetura de provedores intercambiáveis.

Avaliar:

- Brapi: https://brapi.dev/docs
- CoinCap: https://docs.coincap.io/
- Banco Central do Brasil: https://www3.bcb.gov.br/sgspub/

Utilizar cada provedor somente para os dados que ele efetivamente disponibilizar.

Antes de implementar uma integração:

1. Consultar a documentação oficial.
2. Verificar autenticação e limites de uso.
3. Verificar disponibilidade dos dados no plano escolhido.
4. Verificar frequência de atualização.
5. Verificar termos de uso e direitos de redistribuição.
6. Identificar possíveis limitações para utilização comercial.

Não assumir que um plano gratuito permite utilização comercial ou redistribuição de cotações.

Não inventar dados quando uma API estiver indisponível.

## Arquitetura de integração

As chamadas externas devem acontecer no backend.

Implementar:

- Interfaces para provedores.
- Serviços de integração.
- Cache de cotações.
- Atualização periódica em background.
- Tratamento de indisponibilidade.
- Controle de rate limit.
- Timeout.
- Logs de integração.
- Registro da origem dos dados.
- Data e hora da última atualização.
- Identificação de dados desatualizados.

Nunca consultar APIs externas diretamente a cada abertura de tela ou gráfico.

Não expor chaves de API no frontend ou no repositório.

Quando um provedor estiver indisponível, informar ao usuário que os dados não foram atualizados, preservando o último valor conhecido e sua data de referência.

---

# 5. Metas financeiras

Criar um módulo para o usuário definir objetivos financeiros.

Exemplos:

- Guardar R$ 5.000.
- Montar uma reserva de emergência.
- Comprar um computador.
- Comprar um veículo.
- Fazer uma viagem.
- Alcançar determinado patrimônio.
- Atingir um valor investido.
- Investir mensalmente uma quantia definida.

Cada meta deverá possuir:

- Nome.
- Descrição.
- Valor desejado.
- Valor atual.
- Data de criação.
- Prazo desejado.
- Categoria.
- Prioridade.
- Status.
- Progresso percentual.

Permitir que o usuário acompanhe a evolução e atualize o progresso.

O progresso deverá considerar os dados financeiros associados à meta, evitando duplicidade de valores.

Uma mesma quantia não pode ser contabilizada duas vezes por estar associada a diferentes objetivos.

---

# 6. Simulador e projeções financeiras

Criar uma calculadora financeira capaz de simular diferentes cenários.

O usuário deverá poder informar:

- Valor inicial.
- Aporte mensal.
- Prazo.
- Taxa de rendimento estimada.
- Frequência dos aportes.
- Objetivo financeiro.
- Valor desejado no futuro.

O sistema deverá calcular:

- Patrimônio projetado.
- Total aportado.
- Rendimentos estimados.
- Tempo necessário para atingir o objetivo.
- Aporte mensal necessário.
- Diferença entre o cenário atual e o objetivo.

## Cenários

Apresentar três cenários:

- Conservador.
- Intermediário.
- Otimista.

As taxas devem ser configuráveis e fundamentadas em parâmetros explícitos, não em valores apresentados como previsão garantida.

Permitir simular:

1. Quanto o usuário pode acumular investindo determinado valor mensal.
2. Quanto precisa investir para alcançar uma meta.
3. Quanto tempo levará para alcançar determinado patrimônio.
4. Como diferentes taxas alteram o resultado.
5. Como diferentes valores de aporte alteram o resultado.

## Regras financeiras

- Diferenciar juros simples e compostos quando aplicável.
- Considerar a periodicidade dos aportes.
- Diferenciar rentabilidade nominal e real.
- Permitir considerar inflação.
- Permitir considerar taxas e impostos quando aplicáveis.
- Identificar premissas utilizadas.
- Exibir valores estimados, nunca garantidos.
- Não misturar projeções com valores efetivamente existentes na carteira.

A implementação deverá possuir testes unitários para validar as fórmulas e seus casos extremos.

---

# 7. Sistema de gamificação

Criar um sistema de gamificação integrado ao uso real do FinTrack.

A gamificação deve estimular hábitos financeiros saudáveis, acompanhamento frequente e aprendizado.

Não deve incentivar gastos, aportes excessivos, especulação ou operações desnecessárias.

## Experiência e níveis

Implementar:

- XP.
- Níveis.
- Progresso para o próximo nível.
- Histórico de XP.
- Conquistas.
- Missões diárias.
- Missões semanais.
- Missões especiais.
- Sequência de atividades, quando aplicável.

O XP deve ser registrado por meio de um histórico de eventos, e não apenas por um contador editável.

Cada recompensa deve possuir uma origem identificável.

Implementar mecanismos para impedir duplicidade de XP.

## Categorias de missões

### A. Rotina financeira

Exemplos:

- Acessar o FinTrack.
- Registrar uma movimentação.
- Revisar despesas.
- Conferir receitas.
- Atualizar uma meta.
- Revisar o orçamento.

### B. Análise financeira

Exemplos:

- Consultar o gráfico mensal.
- Comparar dois meses.
- Analisar a evolução patrimonial.
- Identificar a maior categoria de despesas.
- Identificar o mês com maior gasto.
- Comparar receitas e despesas.
- Consultar o histórico de investimentos.

### C. Investimentos

Exemplos:

- Consultar a carteira.
- Analisar a variação de um ativo.
- Consultar o desempenho de uma criptomoeda.
- Comparar dois investimentos.
- Analisar a distribuição da carteira.
- Consultar a rentabilidade histórica.
- Identificar a maior exposição por classe de ativo.

### D. Educação financeira

Exemplos:

- Ler conteúdo educativo.
- Entender o conceito de volatilidade.
- Conhecer a diferença entre renda fixa e variável.
- Consultar informações sobre inflação.
- Aprender sobre diversificação.
- Registrar uma reflexão financeira.

### E. Objetivos

Exemplos:

- Atualizar o progresso de uma meta.
- Revisar um objetivo.
- Simular um plano financeiro.
- Acompanhar o progresso de uma reserva.
- Registrar uma contribuição para um objetivo.

## Regras de XP

Utilizar inicialmente a seguinte referência:

| Atividade | XP |
|---|---:|
| Acessar o FinTrack | 5 |
| Registrar movimentação | 15 |
| Revisar despesas | 20 |
| Consultar gráfico mensal | 10 |
| Comparar dois meses | 20 |
| Analisar evolução patrimonial | 25 |
| Consultar carteira | 10 |
| Analisar variação de ativo | 20 |
| Ler conteúdo educativo | 15 |
| Atualizar meta | 20 |

Os valores devem ser configuráveis no backend.

Não permitir:

- Ganhar XP infinitamente abrindo uma mesma tela.
- Repetir a mesma ação artificialmente para obter recompensas.
- Ganhar XP duplicado por um mesmo evento.
- Ganhar XP por compras ou vendas de ativos.
- Ganhar XP por aumentar artificialmente o valor investido.
- Recompensar operações financeiras arriscadas.

As missões devem possuir critérios verificáveis no backend.

Apenas abrir uma tela não deve ser suficiente para concluir uma missão de análise. Quando necessário, exigir uma ação real, como comparar períodos, consultar detalhes ou registrar uma reflexão.

## Recompensas

Criar conquistas e recompensas relacionadas à evolução do usuário.

Exemplos:

- Primeira movimentação registrada.
- Primeira meta criada.
- Primeira análise financeira.
- Primeira consulta de investimentos.
- Sete dias de acompanhamento.
- Primeiro mês com revisão financeira.
- Primeira meta concluída.

Recompensas devem ser simbólicas e visuais, sem estimular decisões financeiras prejudiciais.

---

# 8. Diário financeiro

Criar uma área para registrar observações e análises pessoais.

Permitir:

- Criar registros.
- Associar registros a metas.
- Associar registros a investimentos.
- Registrar aprendizados.
- Registrar decisões financeiras.
- Consultar histórico.
- Editar e excluir registros próprios.

Exemplos de registros:

- Por que determinado gasto aumentou?
- O que mudou em relação ao mês anterior?
- Por que escolhi determinado investimento?
- Qual foi o resultado da minha análise?
- O que preciso ajustar no próximo mês?

Os registros devem ser privados e isolados por usuário.

---

# 9. Análises e insights financeiros

Criar uma área de análises com informações úteis e compreensíveis.

Exemplos:

- Evolução das despesas.
- Evolução das receitas.
- Categorias que mais consomem dinheiro.
- Comparação entre períodos.
- Evolução patrimonial.
- Distribuição dos investimentos.
- Concentração da carteira.
- Rentabilidade histórica.
- Diferença entre patrimônio atual e metas.
- Projeção de alcance de objetivos.

As análises devem ser baseadas nos dados reais do usuário.

Não inventar conclusões quando não houver dados suficientes.

Diferenciar claramente fatos, estimativas e interpretações.

Não apresentar sugestões de compra ou venda como recomendações financeiras personalizadas.

---

# 10. Alertas de mercado

Permitir que o usuário configure alertas opcionais.

Exemplos:

- Ativo caiu 5%.
- Ativo subiu 10%.
- Ativo atingiu determinado preço.
- Investimento ultrapassou determinada participação na carteira.
- Meta atingiu determinado percentual.
- Objetivo está próximo do prazo.

Regras:

- O usuário controla quais alertas deseja receber.
- Os limites devem ser configuráveis.
- Evitar notificações repetidas.
- Registrar quando o alerta foi disparado.
- Não recomendar compra ou venda.
- Não garantir que o preço observado ainda esteja disponível no momento da notificação.

---

# 11. Arquitetura e modelagem

Antes de implementar, analise a arquitetura existente e adapte a modelagem a ela.

Considere os seguintes conceitos de domínio:

## Investimentos

- Investment
- InvestmentPosition
- InvestmentTransaction
- Asset
- AssetPriceSnapshot

## Metas

- FinancialGoal
- GoalContribution, caso necessário para rastrear contribuições sem duplicar movimentações.

## Gamificação

- Mission
- UserMission
- MissionProgress
- Achievement
- UserAchievement
- ExperienceLedger

## Mercado

- MarketAlert
- Watchlist
- MarketIndicator
- MarketDataProvider

## Diário

- FinancialJournalEntry

Esses nomes são referências conceituais, não uma exigência de nomenclatura.

Avalie relacionamentos, cardinalidade, índices, constraints, precisão decimal, integridade referencial e estratégia de exclusão.

## Regras de modelagem

- Valores monetários devem utilizar tipos decimais apropriados, nunca float ou double para cálculos financeiros.
- Quantidades de ativos devem suportar precisão adequada.
- Datas de operações devem preservar a referência temporal correta.
- Cotações devem registrar moeda, fonte e data de atualização.
- Dados pessoais e financeiros devem respeitar o isolamento por usuário.
- Histórico financeiro não deve ser apagado silenciosamente.
- Operações devem preservar rastreabilidade.
- XP deve possuir histórico auditável.
- Eventos que geram recompensas devem ser idempotentes.

---

# 12. Backend

Analise a implementação atual e siga os padrões existentes.

Implementar:

- Entidades e configurações do Entity Framework.
- Relacionamentos.
- Validações.
- DTOs.
- Serviços.
- Interfaces.
- Repositórios, se utilizados pelo projeto.
- Endpoints.
- Autorização.
- Migrations.
- Tratamento de erros.
- Logs.
- Testes unitários.
- Testes de integração.

Manter a separação de responsabilidades da arquitetura atual.

Não colocar regras financeiras complexas diretamente nos controllers.

Centralizar cálculos em serviços de domínio ou aplicação adequados.

Todos os endpoints que retornem dados privados devem validar o usuário autenticado e a propriedade dos recursos.

---

# 13. Frontend

Implementar os módulos utilizando a arquitetura e os componentes existentes.

Criar ou adaptar as áreas:

- Investimentos.
- Mercado.
- Minha carteira.
- Metas.
- Simulador.
- Missões.
- Conquistas.
- Análises financeiras.
- Diário financeiro.
- Alertas.

## Experiência de uso

A interface deve:

- Ser consistente com o visual atual do FinTrack.
- Ser responsiva.
- Funcionar em desktop e dispositivos móveis.
- Apresentar estados de carregamento.
- Apresentar estados vazios.
- Tratar erros de API.
- Identificar dados desatualizados.
- Utilizar gráficos legíveis.
- Evitar excesso de informações na mesma tela.
- Priorizar clareza na apresentação de valores financeiros.

Não criar telas isoladas que não estejam conectadas ao backend.

Não utilizar mocks como substitutos de funcionalidades reais.

Toda ação relevante deve refletir os dados persistidos no sistema.

---

# 14. Segurança

Realizar uma revisão de segurança das novas funcionalidades.

Verificar:

- Autenticação.
- Autorização.
- Isolamento entre usuários.
- Validação de entradas.
- Proteção contra acesso indevido a recursos.
- Proteção de credenciais.
- Segurança das integrações externas.
- Rate limiting, quando aplicável.
- Tratamento de exceções.
- Exposição de informações financeiras.
- Integridade de operações.
- Duplicidade de eventos.
- Proteção de endpoints administrativos.

Não confiar em valores de XP, patrimônio, rentabilidade ou progresso enviados pelo frontend.

O backend deve calcular ou validar os valores críticos.

---

# 15. Testes obrigatórios

Não considerar a implementação concluída sem testes.

## Backend

Implementar testes para:

- Cadastro de investimentos.
- Registro de aportes.
- Registro de vendas e resgates.
- Cálculo de posição.
- Preço médio.
- Rentabilidade.
- Resultado realizado e não realizado.
- Atualização de cotações.
- Tratamento de dados desatualizados.
- Criação e atualização de metas.
- Projeções financeiras.
- Cálculos de juros compostos.
- XP e progressão de níveis.
- Conclusão de missões.
- Prevenção de XP duplicado.
- Conquistas.
- Alertas.
- Isolamento de dados entre usuários.
- Autorização.
- Tratamento de falhas externas.

## Frontend

Implementar testes para:

- Renderização das novas telas.
- Formulários.
- Validações.
- Integração com endpoints.
- Estados de carregamento.
- Estados vazios.
- Tratamento de erros.
- Gráficos.
- Simulador.
- Fluxos de missões.
- Atualização dos dados apresentados.

## Integração

Testar os principais fluxos completos:

1. Usuário registra um investimento.
2. Sistema atualiza a posição.
3. Sistema recebe uma cotação.
4. Carteira apresenta a valorização.
5. Usuário cria uma meta.
6. Usuário realiza uma contribuição.
7. Progresso da meta é atualizado.
8. Missão correspondente é concluída.
9. XP é registrado.
10. Conquista é liberada quando aplicável.

Também testar falhas, duplicidade de requisições e acesso a dados de outro usuário.

Não depender de APIs públicas reais para todos os testes. Utilizar mocks controlados e ambientes de teste para validar os fluxos.

---

# 16. Docker e execução local

A implementação deverá funcionar integralmente em ambiente local utilizando Docker.

Primeiro, analise os arquivos Docker existentes.

Preserve a configuração atual sempre que possível.

Ajuste ou crie:

- Dockerfile do backend, se necessário.
- Dockerfile do frontend, se necessário.
- docker-compose.yml.
- Serviços de banco de dados.
- Variáveis de ambiente.
- Health checks.
- Volumes persistentes.
- Dependências entre serviços.
- Configuração de migrations.
- Configuração de serviços auxiliares necessários.

Não colocar credenciais reais em arquivos versionados.

Criar ou atualizar `.env.example` com as variáveis necessárias e valores demonstrativos seguros.

## Ambiente esperado

O ambiente local deverá permitir executar:

- Frontend.
- Backend.
- PostgreSQL.
- Serviços auxiliares necessários.
- Jobs de atualização de mercado, quando aplicável.

Verificar:

1. Inicialização limpa.
2. Conexão entre serviços.
3. Aplicação das migrations.
4. Persistência dos dados.
5. Reinicialização dos containers.
6. Logs.
7. Health checks.
8. Execução dos testes.
9. Funcionamento das integrações configuradas.

Documentar os comandos exatos para inicializar e testar o ambiente.

Não apagar volumes ou dados existentes sem autorização.

---

# 17. Documentação

Criar ou atualizar a documentação em `docs/`, seguindo o padrão existente.

Documentos esperados:

- `docs/FINTRACK_EXPANSION_SPEC.md`
- `docs/FINTRACK_ARCHITECTURE.md`
- `docs/INVESTMENTS_AND_MARKET.md`
- `docs/FINANCIAL_PROJECTIONS.md`
- `docs/GAMIFICATION_RULES.md`
- `docs/LOCAL_DOCKER_SETUP.md`
- `docs/TESTING_STRATEGY.md`
- `docs/IMPLEMENTATION_CHECKLIST.md`

A documentação deverá registrar:

- Decisões arquiteturais.
- Regras de negócio.
- Fórmulas financeiras.
- Estrutura de dados.
- Endpoints.
- Integrações.
- Variáveis de ambiente.
- Como executar localmente.
- Como executar testes.
- Limitações conhecidas.
- Funcionalidades pendentes.

Não documentar como concluído aquilo que não foi implementado e testado.

---

# 18. Estratégia de implementação

Implemente em etapas, mas mantenha tudo na mesma branch.

Não tente desenvolver tudo em uma única alteração gigantesca.

## Etapa 0: diagnóstico e planejamento

- Inspecionar os repositórios.
- Verificar Git.
- Criar a branch de trabalho.
- Documentar a especificação.
- Identificar dependências e riscos.
- Apresentar plano de execução.

## Etapa 1: estrutura de investimentos

- Modelagem.
- Cadastro de ativos.
- Movimentações.
- Posições.
- Histórico.
- Testes.
- Migrations.

## Etapa 2: mercado e cotações

- Provedores.
- Integrações.
- Cache.
- Atualização periódica.
- Histórico de cotações.
- Tratamento de indisponibilidade.
- Testes.

## Etapa 3: carteira e análises

- Consolidação.
- Rentabilidade.
- Distribuição.
- Gráficos.
- Histórico patrimonial.
- Testes.

## Etapa 4: metas e simulador

- Metas financeiras.
- Contribuições.
- Projeções.
- Cenários.
- Calculadora.
- Testes de fórmulas.

## Etapa 5: gamificação

- XP.
- Níveis.
- Missões.
- Eventos.
- Conquistas.
- Proteção contra duplicidade.
- Testes.

## Etapa 6: diário, insights e alertas

- Diário financeiro.
- Análises.
- Alertas.
- Histórico.
- Testes.

## Etapa 7: integração completa

- Integração frontend/backend.
- Revisão de segurança.
- Testes de ponta a ponta.
- Revisão visual.
- Correção de bugs.
- Testes de regressão.

## Etapa 8: Docker e validação final

- Subir ambiente do zero.
- Aplicar migrations.
- Executar testes.
- Validar fluxos completos.
- Verificar logs.
- Registrar limitações.
- Preparar relatório final.

Ao concluir cada etapa, atualize `docs/IMPLEMENTATION_CHECKLIST.md`.

---

# 19. Critérios de aceite

A implementação somente poderá ser considerada concluída quando:

- [ ] Funcionalidades anteriores continuam funcionando.
- [ ] Investimentos podem ser cadastrados e movimentados.
- [ ] Carteira apresenta posições e resultados coerentes.
- [ ] Mercado apresenta cotações com fonte e horário.
- [ ] Dados desatualizados são identificados.
- [ ] Metas financeiras funcionam.
- [ ] Simulador apresenta resultados matematicamente validados.
- [ ] Missões são concluídas com critérios verificáveis.
- [ ] XP não pode ser duplicado artificialmente.
- [ ] Conquistas são registradas corretamente.
- [ ] Diário financeiro funciona.
- [ ] Análises utilizam dados reais.
- [ ] Alertas respeitam as configurações do usuário.
- [ ] Dados permanecem isolados entre usuários.
- [ ] Migrations funcionam.
- [ ] Testes automatizados passam.
- [ ] Frontend e backend funcionam integrados.
- [ ] Docker sobe corretamente.
- [ ] Documentação está atualizada.
- [ ] Nenhuma alteração foi publicada em produção.

Se algum critério não puder ser atendido, documente o motivo. Não marque como concluído por conveniência.

---

# 20. Validação antes de produção

Após concluir a implementação:

1. Execute todos os testes do backend.
2. Execute todos os testes do frontend.
3. Execute os testes de integração.
4. Execute os testes de ponta a ponta disponíveis.
5. Faça uma revisão das migrations.
6. Faça uma revisão das variáveis de ambiente.
7. Faça uma revisão de segurança.
8. Suba todo o ambiente com Docker.
9. Valide os fluxos principais manualmente.
10. Verifique se não existem erros críticos nos logs.
11. Verifique se não existem funcionalidades antigas quebradas.
12. Registre os resultados.

Produza um relatório final contendo:

- Funcionalidades implementadas.
- Arquivos e módulos criados ou modificados.
- Migrations criadas.
- Endpoints adicionados.
- Integrações implementadas.
- Testes executados.
- Resultado de cada conjunto de testes.
- Comandos para executar localmente.
- Limitações conhecidas.
- Problemas pendentes.
- Riscos para publicação.
- Checklist de validação para produção.

**Não faça deploy, não faça merge e não faça push.**

A branch deverá permanecer local e pronta para revisão.

---

# 21. Comportamento esperado durante o trabalho

Trabalhe de maneira incremental.

Não faça alterações sem antes entender o contexto.

Não invente estruturas ou funcionalidades que não estejam justificadas.

Não sacrifique a integridade financeira para simplificar a implementação.

Não transforme gamificação em incentivo para gastar ou investir mais.

Não apresente estimativas como garantias.

Não deixe integrações externas bloquearem o funcionamento das funcionalidades que podem operar com dados manuais.

Se encontrar decisões importantes que não possam ser tomadas com segurança, interrompa apenas a parte afetada, explique o problema e apresente uma recomendação.

Ao finalizar cada etapa, informe:

- O que foi feito.
- O que foi testado.
- O resultado.
- O que ainda falta.
- Qual será a próxima etapa.

**Comece pela Etapa 0. Analise os dois repositórios, verifique o estado atual do Git e apresente o diagnóstico e o plano antes de iniciar a implementação.**