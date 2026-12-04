# Projeções financeiras

O backend recebe três taxas anuais nominais informadas pelo usuário, na ordem conservadora, intermediária e otimista. A taxa líquida mensal antes do imposto é `(taxa anual − custo anual) / 1200`, com os parâmetros em percentuais. Aportes ocorrem no fim dos meses escolhidos. Frequências aceitas são 1, 2, 3, 6 e 12 meses.

Nos juros compostos, o saldo acumula um fator mensal sobre o valor integral. Nos juros simples, o rendimento de cada mês considera o principal que já tinha sido aportado. A alíquota opcional aplica-se aos ganhos positivos na liquidação estimada. O valor real divide a projeção líquida pelo fator de inflação acumulada mensal. O resultado separa principal e ganho líquido.

O prazo para a meta é o primeiro mês em que a estimativa nominal alcança o alvo, com horizonte de 600 meses. O aporte necessário é calculado por período e arredondado para cima ao centavo. Se o intervalo não gera aporte dentro do prazo, pode não existir contribuição calculável. Os cenários calculados são independentes da carteira.

As taxas modelam premissas editáveis. A tributação real por ativo, os limites de isenção e o momento efetivo de cobrança exigem regras específicas.
