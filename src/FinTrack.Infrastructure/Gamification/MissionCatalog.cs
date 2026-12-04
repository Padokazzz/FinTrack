namespace FinTrack.Infrastructure.Gamification;

public enum MissionContext { Everyone, Transactions, Investments, Goals, NoTransactions, NoInvestments, NoGoals }
public enum MissionAction { Quiz, ReviewTransaction, ReviewGoal, Simulation }

public record MissionLesson(string Question, string Explanation, string Example, string[] Choices);
public record MissionDefinition(string Id, string Category, string Title, string Purpose, int Minutes, int Points,
    MissionContext Context, MissionAction Action, MissionLesson? Lesson, int? CorrectAnswer, string? Route)
{
    public bool Repeatable => Action != MissionAction.Quiz;
}

public static class MissionCatalog
{
    public static readonly IReadOnlyList<MissionDefinition> All =
    [
        Lesson("cash-flow", "finances", "Para onde vai o dinheiro?", "Aprenda a ler entradas e saídas.",
            "O que uma despesa reduz?", "Receitas entram e despesas saem. O saldo varia com essas movimentações.",
            "Com R$ 200 de saldo e uma despesa de R$ 30, restam R$ 170.", ["O saldo disponível", "O valor da receita registrada", "O preço do produto"], 0, MissionContext.NoTransactions),
        Lesson("expense-categories", "finances", "Compare tipos de gasto", "Use categorias para entender seu mês.",
            "Como descobrir o grupo de maior gasto?", "Agrupar despesas por categoria mostra quanto cada tipo de gasto representa.",
            "Se alimentação soma R$ 200 e transporte R$ 80, alimentação concentra mais despesas nesse exemplo.", ["Somar todas as receitas", "Comparar o total de cada categoria", "Olhar apenas a última despesa"], 1, MissionContext.Transactions),
        Lesson("cash-versus-income", "finances", "Receita e saldo servem para quê?", "Leia o painel com mais segurança.",
            "Saldo e receita significam a mesma coisa?", "Receita é entrada registrada. Saldo é o valor disponível em um momento, considerando entradas e saídas.",
            "Receber R$ 300 e gastar R$ 200 aumenta o saldo em R$ 100, se não houver outros movimentos.", ["Sim, sempre", "A receita é o saldo após os gastos", "Não, são medidas diferentes"], 2),
        Lesson("recurring-expenses", "finances", "Qual gasto volta todo mês?", "Reconheça despesas que merecem espaço no orçamento.",
            "Qual despesa deve entrar na previsão do próximo mês?", "Um gasto recorrente se repete com uma frequência esperada. Incluí-lo na previsão ajuda a reservar o dinheiro antes do vencimento.",
            "Uma assinatura mensal de R$ 35 entra na previsão do próximo mês enquanto estiver ativa.", ["Uma assinatura mensal ativa", "Uma compra à vista já paga", "Uma despesa pontual já encerrada"], 0),
        Lesson("inflation", "learning", "Por que R$ 100 compram menos?", "Entenda a relação entre preços e poder de compra.",
            "Se os preços sobem e sua renda permanece igual, o que acontece com o poder de compra?",
            "Inflação é a alta generalizada dos preços. Com a mesma renda, comprar o mesmo conjunto pode ficar mais difícil.",
            "Se uma cesta passa de R$ 100 para R$ 110, os mesmos R$ 100 já não pagam a cesta inteira.", ["Aumenta", "Diminui", "Sempre fica igual"], 1),
        Lesson("compound-interest", "learning", "Quando juros também rendem juros", "Compare juros simples e compostos.",
            "Qual saldo usa a base atualizada a cada período?", "Em juros simples, a base é o valor inicial. Nos compostos, a base incorpora os juros acumulados.",
            "Sobre R$ 100 a 10% por período, após dois períodos seriam R$ 120 em juros simples e R$ 121 em compostos, sem custos.", ["Juros compostos", "Juros simples", "Nenhum dos dois"], 0),
        Lesson("revenue-profit", "learning", "Entrou dinheiro. Sobrou quanto?", "Diferencie faturamento e lucro.",
            "Uma atividade recebeu R$ 500 e teve R$ 350 em custos. Qual foi o lucro neste exemplo?",
            "Receita é o valor recebido. Neste caso, subtrair R$ 350 de R$ 500 resulta em R$ 150 de lucro.",
            "Se os custos sobem com a mesma receita, o valor que sobra tende a cair.", ["R$ 500", "R$ 350", "R$ 150"], 2),
        Lesson("emergency-fund", "learning", "Para que serve uma reserva?", "Entenda o papel de uma reserva de emergência.",
            "Qual é a finalidade principal de uma reserva de emergência?", "Uma reserva separa recursos para imprevistos, com acesso compatível com a necessidade.",
            "Uma despesa inesperada de reparo pode ser coberta com a reserva, se ela estiver disponível.", ["Garantir rendimento", "Cobrir imprevistos", "Aumentar o limite do cartão"], 1),
        Lesson("liquidity", "learning", "Quanto tempo até o dinheiro estar disponível?", "Entenda liquidez sem jargão.",
            "Qual alternativa tem acesso mais rápido nas condições do exemplo?", "Liquidez indica a facilidade de converter um ativo em dinheiro, considerando prazo e condições.",
            "Uma opção paga no mesmo dia. Outra só paga em 90 dias.", ["A opção que paga no mesmo dia", "A opção de 90 dias", "As duas têm o mesmo prazo"], 0),
        Lesson("diversification", "learning", "Por que distribuir o risco?", "Entenda o alcance da diversificação.",
            "Qual efeito a diversificação pode ter?", "Diversificar entre exposições diferentes pode reduzir a dependência de um só ativo. Riscos continuam existindo.",
            "Se duas posições reagem de formas diferentes, uma queda pode afetar menos o conjunto.", ["Eliminar qualquer perda", "Garantir retorno", "Reduzir a concentração de risco"], 2),
        Lesson("fixed-variable", "market", "A regra de remuneração muda?", "Diferencie renda fixa e variável antes de explorar o mercado.",
            "Qual categoria tem uma regra de remuneração definida na contratação?", "Na renda fixa há uma regra contratada, mas preço de venda e riscos podem variar. Na renda variável o retorno não é definido dessa forma.",
            "Um título indexado a um indicador segue uma fórmula. Uma ação pode subir ou cair conforme o mercado.", ["Renda variável", "Renda fixa", "Nenhuma"], 1, MissionContext.NoInvestments),
        Lesson("portfolio-return", "market", "Preço do ativo e resultado da carteira", "Saiba por que seu retorno depende do preço de entrada.",
            "Duas pessoas pagaram preços diferentes pela mesma ação. O retorno delas precisa ser igual?",
            "O resultado pessoal depende do custo de entrada, da avaliação e, conforme o cálculo, das taxas e movimentações.",
            "Uma unidade comprada a R$ 10 e outra a R$ 12 têm resultados diferentes se ambas valem R$ 11 hoje.", ["Não", "Sim, porque a cotação é a mesma", "Sim, se estiverem na mesma corretora"], 0, MissionContext.Investments),
        Lesson("selic", "market", "O que a Selic ajuda a explicar?", "Reconheça a taxa básica na leitura de indicadores.",
            "A Selic é qual tipo de indicador?", "A Selic é a taxa básica de juros da economia brasileira. Ela influencia o custo do crédito e taxas da economia.",
            "Uma mudança na Selic pode afetar juros de empréstimos, mas cada contrato segue suas condições.", ["Um índice de ações", "O preço do dólar", "A taxa básica de juros"], 2),
        Lesson("etf", "market", "O que existe dentro de um ETF?", "Entenda a relação entre uma cota e o índice que ela acompanha.",
            "Um ETF que acompanha um índice garante a alta dele?", "Um ETF é um fundo negociado em bolsa. Quando busca acompanhar um índice, sua cota pode subir ou cair com a carteira.",
            "Uma cota pode dar exposição a várias empresas, dependendo do índice e das regras do fundo.", ["Sim, sempre", "Não, a cota pode cair", "Sim, se houver várias empresas"], 1),
        Lesson("volatility", "market", "O preço muda muito ou pouco?", "Aprenda a interpretar volatilidade.",
            "Qual série mostra mais oscilação neste exemplo?", "Volatilidade descreve a intensidade das variações de preço. Ela não indica por si só a direção futura.",
            "Compare R$ 100 → R$ 90 → R$ 110 com R$ 100 → R$ 99 → R$ 101.", ["A primeira", "A segunda", "São iguais"], 0),
        Lesson("stocks-funds", "market", "Ação e fundo imobiliário são iguais?", "Distinga participação em empresa de cota de fundo.",
            "Uma cota de fundo imobiliário representa o quê?", "Uma ação representa participação em uma empresa. Uma cota de FII representa participação em um fundo com estratégia imobiliária.",
            "Uma empresa de varejo pode emitir ações. Um FII pode investir em imóveis ou títulos imobiliários.", ["Uma parcela do fundo", "A propriedade direta de um imóvel específico", "Uma obrigação com juros fixos"], 0),
        Lesson("goal-basics", "goals", "Transforme uma intenção em meta", "Entenda como um valor e um prazo orientam o planejamento.",
            "Que combinação permite estimar quanto falta?", "Uma meta tem um valor-alvo. Compará-lo ao progresso mostra quanto ainda falta.",
            "Se o alvo é R$ 600 e já há R$ 150 vinculados, restam R$ 450.", ["O nome e a categoria", "O alvo e o progresso registrado", "Apenas a data de cadastro"], 1, MissionContext.NoGoals),
        Lesson("goal-progress", "goals", "Leia a distância até sua meta", "Separe o progresso acumulado do valor que ainda falta.",
            "Se a meta é R$ 800 e o progresso é R$ 200, quanto falta?", "Subtraia o progresso registrado do alvo: R$ 800 − R$ 200 = R$ 600.",
            "O valor vinculado no FinTrack registra progresso e não é uma transferência bancária.", ["R$ 200", "R$ 800", "R$ 600"], 2, MissionContext.Goals),
        Lesson("simulation-assumptions", "goals", "Uma simulação é uma promessa?", "Saiba como ler cenários de planejamento.",
            "O que acontece se as premissas mudarem?", "Simulações estimam resultados com base em hipóteses. Prazo, custos e aportes alteram o cenário.",
            "No cenário sem juros e custos, aumentar o aporte de R$ 50 para R$ 80 adiciona R$ 30 por período.", ["O resultado pode mudar", "O resultado é garantido", "Só muda o título"], 0),
        Practice("review-transaction", "finances", "Revise um lançamento existente", "Confira a descrição, a categoria e o valor de um lançamento recente.",
            MissionContext.Transactions, MissionAction.ReviewTransaction, "/transactions"),
        Practice("review-goal", "goals", "Confira se sua meta ainda faz sentido", "Confira quanto já está reservado e quanto ainda falta para alcançar o objetivo.",
            MissionContext.Goals, MissionAction.ReviewGoal, "/goals"),
        Practice("run-simulation", "goals", "Teste uma hipótese no simulador", "Calcule um cenário com valores hipotéticos e veja o efeito do prazo.",
            MissionContext.Everyone, MissionAction.Simulation, "/projections")
    ];

    private static MissionDefinition Lesson(string id, string category, string title, string purpose, string question,
        string explanation, string example, string[] choices, int correct, MissionContext context = MissionContext.Everyone) =>
        new(id, category, title, purpose, 2, 10, context, MissionAction.Quiz,
            new MissionLesson(question, explanation, example, choices), correct, null);

    private static MissionDefinition Practice(string id, string category, string title, string purpose,
        MissionContext context, MissionAction action, string route) =>
        new(id, category, title, purpose, 3, 15, context, action, null, null, route);
}
