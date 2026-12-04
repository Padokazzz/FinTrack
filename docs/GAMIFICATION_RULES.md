# Missões, XP e conquistas

O FinTrack oferece três missões por dia, renovadas à meia-noite no horário de Brasília. A seleção combina atividades práticas e educativas de categorias diferentes. A elegibilidade considera lançamentos, ativos cadastrados e metas ativas da própria conta. A seleção usa as últimas ofertas e conclusões e favorece atividades curtas. A primeira seleção do dia fica registrada. Se os dados usados por uma missão desaparecerem, uma missão prática pendente pode ser substituída por outra. As concluídas continuam visíveis até a renovação.

As lições concedem 10 XP por uma resposta correta e podem ser concluídas uma vez por conta. Atividades práticas concedem 15 XP por conclusão válida e podem ser oferecidas novamente após pelo menos sete dias. Uma lição ainda não concluída pode reaparecer. A rotação prioriza lições inéditas e evita oferecer a mesma em menos de três dias quando há opções. Se faltarem lições inéditas, o sistema oferece revisões dos assuntos concluídos há mais tempo. Cada revisão válida vale 5 XP e só pode ser concluída uma vez por assunto por dia. A recompensa de 10 XP da primeira conclusão continua disponível uma vez por conta. Revisões registradas antes desta regra contam para os emblemas, com o XP originalmente registrado. Ficar dias sem abrir o FinTrack não altera o XP nem as conquistas. Cada 100 XP sobe um nível. A conta continua progredindo com a mesma regra, sem um nível final configurado.

A API valida a missão e a ação na conta autenticada. Para lançamentos e metas, mostra os dados de um registro da própria conta e verifica a confirmação explícita e a versão exibida. O botão de salvar um lançamento ou uma meta, por si só, não conclui a missão. Para o simulador, verifica o cálculo bem-sucedido de cenários e aplica a recompensa automaticamente se houver oferta ativa. Para lições, a API revela a alternativa correta e a explicação depois de uma resposta válida, seja ela correta ou incorreta.

Ofertas e conclusões usam o registro de experiência existente. A chave única por conta impede XP duplicado, inclusive em requisições concorrentes. A origem do XP inclui a missão, a data e, quando há um registro financeiro relacionado, seu identificador. O histórico mostra os 100 lançamentos de XP mais recentes. XP e conquistas anteriores permanecem disponíveis. Comparações mensais e check-in já não registram XP.

## Emblemas

Os emblemas usam o registro de experiência e são concedidos uma única vez por conta. A coleção está organizada em oito trilhas. O Trio do dia exige três missões concluídas no mesmo dia. A trilha de dias completos acompanha quantos dias diferentes tiveram três conclusões. A trilha de hábitos acompanha dias de participação, consecutivos ou não, e oferece o emblema Quatro caminhos por participar das quatro categorias.

Cada categoria preserva o emblema de três tipos distintos de missões com XP e ganha etapas por volume de conclusões, incluindo revisões. As trilhas de níveis e de metas alcançadas também ganham etapas. Cada trilha de longo prazo conserva os marcos conquistados e mostra novas metas à medida que o progresso avança. Depois dos marcos iniciais, os próximos limites são gerados duplicando o último valor da sequência.

Metas atingidas ficam registradas mesmo se o objetivo for alterado posteriormente. O sistema reconhece metas que já satisfazem o critério e o histórico da primeira meta concluída. As conquistas antigas continuam nos marcos da conta.


A categoria usada no progresso é registrada na conclusão. A migração preenche a categoria conhecida para as missões já concluídas. A data dos emblemas vem do evento que atingiu o critério. Quando uma meta antiga foi reconhecida sem um evento que comprove sua data original, o emblema aparece conquistado com a data original indisponível.
