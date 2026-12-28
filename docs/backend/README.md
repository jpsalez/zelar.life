# Back-end do Zelar: como executar

Ponto de partida de quem vai construir. Status: **em construção; fase 1 concluída.** A pergunta 1 foi respondida: sim.

## Ler nesta ordem

1. `../contrato-de-regras.md`: regras de negócio. Prevalece sobre tudo.
2. `00-arquitetura.md`: nomes, padrões e modelo de dados comuns.
3. O arquivo do módulo da tarefa (abaixo). Cada tarefa é descrita uma vez, sob o seu número, na seção de tarefas (números iguais em subseções de rotas ou regras não são tarefas). Nas seções de dúvidas, vale a opção recomendada.
4. `../../CLAUDE.md`: regras de código.

## Como o agente trabalha

A sessão principal coordena. Cada tarefa vai para um agente novo.

1. `backend-engineer` recebe o número da tarefa; lê os quatro itens acima e constrói só aquela tarefa.
2. `test-engineer` escreve os testes das regras da tarefa e roda todos.
3. `code-quality` revisa o diff. Reprovou, volta ao passo 1.
4. Com `dotnet build`, `dotnet format` e testes passando: commit local e tarefa marcada aqui.

- Uma tarefa por vez, na ordem. Sem push.
- Antes da tarefa, ler "Perguntas abertas" (no fim). Sem resposta do usuário, vale a recomendação; o que custa dinheiro fica com implementação falsa.
- Quem precisar de `Notifier` ou `ShiftRules.IsOnShift` antes da tarefa dona cria o corpo mínimo.
- Regra omissa ou contraditória: anotar em "Perguntas abertas" e seguir por tarefa que não dependa dela. Não inventar.
- Ao fim de cada fase, parar e mostrar ao usuário o que dá para testar.
- Precisou mudar um nome ou padrão de `00-arquitetura.md`: mudar lá no mesmo commit.

## Fases e tarefas

### Fase 0: preparação
Detalhe: `00-arquitetura.md`

- [x] 0.1 Atualizar `.claude/agents/backend-engineer.md` e `test-engineer.md` para apontarem ao contrato, e a linha desatualizada do topo do celular em `CLAUDE.md`.
- [x] 0.2 Criar solução, API, projeto de testes, `docker-compose` do banco e migração inicial. **Pronto:** um teste sobe a API e responde.
- [x] 0.3 Base comum: erros padronizados, relógio injetável, fuso do paciente, versão de linha para concorrência, registro de auditoria.

### Fase 1: pessoas e acesso (contrato 1)
Detalhe: `01-acesso.md`

- [x] 1.1 Cadastro, login, renovação e sair.
- [x] 1.2 Pacientes, ficha, cobertura e consentimento, com `Membership` e `PatientAccess` mínimos.
- [x] 1.3 Papéis e autorização por paciente, num ponto só. **Pronto:** testes de quem pode e quem não pode em cada papel.
- [x] 1.4 Convites: criar, reenviar, cancelar, aceitar, recusar, expirar; mudar papéis, remover e sair.
- [x] 1.5 Exportar dados e excluir com prazo de 7 dias.

### Fase 2: plano e registros (contrato 2 e 3)
Detalhe: `02-plano.md` (2.1) e `03-registros.md` (2.2 a 2.5)

- [x] 2.1 Plano: medicamentos, rotinas, contatos, vigência e histórico.
- [x] 2.2 Geração das tarefas do dia: intervalos, meia-noite, atraso e tolerância.
- [x] 2.3 Registros: estados, motivos, "se necessário", retroativo, correção com motivo e desfazer.
- [x] 2.4 Offline no servidor: reenvio sem duplicar, três horários, versão do plano, dose dupla e "conferir hora" (contrato 10).
- [x] 2.5 Fotos: envio, armazenamento e quem vê.

### Fase 3: turnos e escala (contrato 5)
Detalhe: `04-turnos.md` (3.1, 3.2, 3.4) e `05-passagem.md` (3.3)

- [x] 3.1 Iniciar e encerrar turno, um por pessoa, encerramento automático.
- [x] 3.2 Escala: escalar, confirmar, "não posso", "me prontifico", aprovar e vencer.
- [x] 3.3 Passagem de turno e "Vi a mudança".
- [x] 3.4 Avisos de descanso, 12x36 e 44 horas; exportação dos turnos.

### Fase 4: avisos e emergência (contrato 6 e 7)
Detalhe: `06-avisos.md` (4.1, 4.2, 4.4), `07-emergencia.md` (4.3, 4.5)

- [x] 4.1 Caixa de entrada: criar, agrupar, resolver; dúvidas e "Sugerir ao responsável".
- [x] 4.2 Agendador dos avisos da tabela, incluindo o resumo das 20 h montado por regra.
- [x] 4.3 Emergência: disparar, atender, encerrar e ficha.
- [x] 4.4 Notificação push no Android.
- [x] 4.5 SMS ou ligação após 2 minutos sem resposta.

### Fase 5: assistente (contrato 8)
Detalhe: `09-assistente.md`

- [x] 5.1 Conversa por pessoa e paciente, com o laço de ferramentas, falhas e recusas tratadas.
- [x] 5.2 Ferramentas de consulta, com fonte, e resumo da passagem por IA.
- [x] 5.3 Ferramentas que gravam com desfazer (registro e relato, com o aviso "Novo relato").
- [x] 5.4 Ferramentas que propõem e esperam confirmação (plano, escala, acessos).
- [x] 5.5 Termos graves por regra fixa e sinais para o responsável.
- [x] 5.6 Foto da receita.
- [x] 5.7 Voz para texto.
- [x] 5.8 Conjunto de frases de teste com o resultado esperado, incluindo as recusas do nível 4. **Pronto:** nenhuma ação de nível 3 grava sem confirmação. (Conjunto, executor e garantia de nível 3 prontos; metas, custo e taxa de cache dependem de rodar com chave real.)

### Fase 6: relatórios (contrato 9)
Detalhe: `10-relatorios.md`

- [x] 6.1 Números calculados pelo servidor, por tipo.
- [x] 6.2 Texto pela IA em formato fixo, com a base de conhecimento de cada tipo.
- [x] 6.3 PDF, link de 7 dias, revogação e retenção de 12 meses.

### Fase 7: integração e publicação
Detalhe: `11-integracao.md`

- [x] 7.1 Trocar o corpo das funções de `frontend/src/api/` pela API real, módulo por módulo.
- [x] 7.2 Construir as telas que dependem do back-end: aceitar convite, confirmar plantão, aprovar pedido, Caixa de entrada, Passagem e Relatório.
- [x] 7.3 Hospedagem, segredos, backup do banco e HTTPS.
- [x] 7.4 App Android: offline, caixa de saída e APK.

### Fase 8: Reposição (contrato 4), depois do back-end pronto
Detalhe: `08-reposicao.md`

- [x] 8.1 Reposição: lista, avisos, offline, ferramentas do assistente, "Está acabando" e tela.

## Modelo e custo da IA

Estimativa por paciente com 20 mensagens por dia, supondo duas chamadas por mensagem, 8 mil tokens de entrada (6 mil em cache) e 500 de saída. Não inclui gravação de cache nem relatórios. Medir de verdade na tarefa 5.8.

| Modelo | Por mês |
|---|---|
| `claude-opus-5-6` | cerca de US$ 23 |
| `claude-sonnet-5-6` (padrão da conversa) | cerca de US$ 12 |

O nome do modelo fica na configuração. O Opus 5.6 exige retenção de dados de 30 dias na Anthropic, o que entra na conversa com o advogado (contrato 13).

## Perguntas abertas

Ordenadas por urgência. "Trava" é a tarefa em que a resposta passa a fazer falta. As demais dúvidas estão nos módulos, com a opção recomendada já adotada.

| # | Trava | Pergunta | Recomendação |
|---|---|---|---|
| 1 | 0.2 | Podemos usar .NET 11 e PostgreSQL 17 e adotar as propostas da seção 14 do contrato? | Sim, todas, menos a 14.2 (ver pergunta 4). Sem esse "sim", não começar. |
| 2 | 1.1 | Quem vai enviar os e-mails (senha e confirmação)? Quem não confirmou o e-mail pode usar o app? | Escolher o fornecedor antes de publicar; até lá, envio falso. A confirmação não bloqueia o uso. |
| 3 | 1.2 | Se o consentimento for retirado, o que ainda pode mudar? | Nada de saúde (registros, plano, ficha). Endereço e contatos podem, por causa da emergência. Registros que estavam na fila do celular são recusados. As fotos só são apagadas se a pessoa desmarcar Fotos. |
| 4 | 1.4 | Como verificar e-mail ou telefone para o convite aparecer sozinho na conta da pessoa? | Na primeira versão não verificar: o convite vale só pelo link. Assim ninguém entra cadastrando o contato de outra pessoa. |
| 5 | 1.5 | A pessoa pode excluir a própria conta? | Levar ao advogado; fica fora da primeira versão. |
| 6 | 2.3 | Por quanto tempo dá para desfazer um registro, e podemos confiar no relógio do celular? | 24 horas. Confiar no relógio e marcar "conferir hora" quando ele estiver mais de 5 minutos errado. |
| 7 | 2.3 e 2.4 | O que fazer quando duas pessoas registram o mesmo remédio? | Com internet, mostrar o registro que já existe e perguntar. Sem internet, guardar os dois e avisar o responsável. Nada é descartado. |
| 8 | 2.3 | A ocorrência deve pedir o tipo (queda, mal-estar, outro)? Sem isso o relatório não separa quedas e o app não avisa de sintoma repetido. | Pedir o tipo. O aviso de "mesmo sintoma 3 vezes", que o contrato prevê, fica para depois, porque exigiria uma lista de sintomas. |
| 9 | 2.5 e 7.3 | Onde hospedar (define onde ficam fotos e cópias de segurança) e por quanto tempo guardar as cópias? | Um servidor no Brasil, com cópias por 30 dias, avisando nos termos que dados excluídos somem das cópias nesse prazo. Até lá, disco local. |
| 10 | 3.2 | Plantão escalado e ainda não confirmado conta como coberto? Dá para se prontificar com menos de 6 horas de antecedência? | Conta como coberto, com a situação à vista. Com menos de 6 horas, o app não aceita o pedido; o responsável escala direto. |
| 11 | 3.3 | Marcar "não será feito" na passagem registra a tarefa como não feita? "Li e assumo" já confirma que viu a mudança de remédio? | Sim para as duas. |
| 12 | 4.3 | Quais frases no assistente disparam a emergência sozinhas? | Queda, caí, caiu, falta de ar, não respira, dor no peito, desmaio e desmaiou. Aceitar alarme falso, que se encerra com "Foi engano". |
| 13 | 4.3 e 4.5 | Se o único responsável é quem pediu ajuda, ou não há ninguém em turno, avisamos mais alguém? Emergência esquecida aberta se encerra sozinha? | Não avisar contatos de fora nem cuidadores fora de turno, e mostrar na tela que ninguém mais foi avisado. Não encerrar sozinha. |
| 14 | 4.4 e 4.5 | Abrir conta no Firebase (aviso no celular) e contratar fornecedor de SMS, que é pago? | SMS, sem ligação automática. Até contratar, envio falso, registrado no log do servidor. |
| 15 | 5.1 | Chave da API do Claude, qual modelo, e há limite de uso por pessoa? | Ver "Modelo e custo da IA". Limite de 100 mensagens por pessoa por dia. Confirmar com o advogado a retenção de 30 dias na Anthropic. |
| 16 | 5.3 | Quando um relato é apagado, o que sobra dele? | O histórico de ações e a auditoria não guardam o texto; a conversa com o assistente fica como está, por até 12 meses. Confirmar com o advogado. |
| 17 | 5.7 | A API do Claude não recebe áudio. Usar o reconhecimento do próprio aparelho ou um serviço pago? | Um só caminho no chat e nos motivos, testado no app Android. Se for serviço externo, citá-lo no texto do consentimento. |
| 18 | 6.3 | O PDF precisa de uma biblioteca nova. Pode ser a QuestPDF? | Sim, depois de conferir a licença (gratuita para faturamento baixo). |
| 19 | 7.1 | No site, a chave que mantém a pessoa logada fica no navegador. Aceitamos esse risco? | Sim na primeira versão, com bloqueio de scripts de fora. A alternativa (cookie protegido) muda o login. |
| 20 | 7.4 e lançamento | Antes de lançar: falar com o advogado (LGPD, quem consente pelo idoso, prazos, risco de o app ser visto como dispositivo médico) e registrar o desenvolvedor no Google (US$ 25, com documento). | Marcar o advogado já, sem esperar a fase 7: a resposta pode mudar regras. |
| 21 | 1.2 | Quando outro responsável muda as opções de consentimento, o registro mantém o nome e a qualidade de quem consentiu antes. Deve pedir de novo quem está consentindo? | Sim: mudar IA ou fotos cria um consentimento novo em nome de quem mudou. |
