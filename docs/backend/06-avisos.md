# 06 — Avisos (tarefas 4.1, 4.2, 4.4)

Nomes e padrões: `00-arquitetura.md`. Regras: `../contrato-de-regras.md`.

## 1. Escopo

- **Contrato:** 6 (tabela), 2.2, 2.6, 8 (sinais), 10 (envio e conflitos), 3.10 e 9.3a no que geram aviso. **Spec:** 05; apoio em 00 (push), 03 (`Question`), 04, 06, 09, 15.
- **Front:** `frontend/src/api/inbox.ts` e `questions.ts` **ainda não existem**; a assinatura é a das specs 05 e 03.
- **Depende de:** 0.3, 1.3, 1.4 (convites), 2.1 a 2.4, 3.1 a 3.3 (turno, solicitações, `PlanChangeSeen`).
- **Módulo:** `Inbox` (`Notifier`, `InboxRules`, `QuestionRules`, jobs em `Jobs/`).
- **Fora daqui:** emergência (`07-emergencia.md`), Reposição (8.1, `08-reposicao.md`; a linha da tabela e a parte dela no resumo entram lá), regras dos sinais (tarefa 5.5), texto do resumo por IA.

## 2. Entidades

**InboxItem** (uma linha por destinatário)

| Campo | Tipo | Nota |
|---|---|---|
| Id | Guid | |
| RecipientUserId | Guid | |
| PatientId | Guid | todo aviso é de um paciente, inclusive os de equipe |
| Kind | texto | valores de `InboxKind` (spec 05) |
| SubjectType, SubjectId | texto, texto | o que resolve o item; dose = `planItemId:data:HH:mm` |
| Title, Detail, Link | texto | montados no servidor, em pt-BR |
| HappenedAt, CreatedAt | timestamptz | fato; criação |
| ReadAt, ResolvedAt | timestamptz? | |
| Pending, Alert | bool | |
| Outcome | texto? | "Você aceitou às 10:02" |
| DedupKey | texto | |

Único `(RecipientUserId, DedupKey)`. Índices: `(RecipientUserId, ResolvedAt, CreatedAt desc)`, `(SubjectType, SubjectId)`. `actions` não se grava: é calculado na leitura, pelo tipo e pelo papel atual.

**Delivery**: Id, InboxItemId, Channel (`push|email`), DeviceId?, Signal (`notice|stopAlarm|emergencyClosed`), Status (`queued|sent|failed|canceled`), Attempts, NextAttemptAt, SentAt?, Error?. Único `(InboxItemId, Channel, DeviceId, Signal)`, com nulos não distintos. Sai junto com o item. Sem chave estrangeira para o aparelho: o envio de um aparelho removido é cancelado.

**Device**: Id, UserId, PushToken (único), Platform (`android`), AppVersion, LastSeenAt, RevokedAt?.

**Question**: Id (do cliente), PatientId, AuthorUserId, Text, CreatedAt, AnswerText?, AnsweredByUserId?, AnsweredAt?. Índice `(PatientId, AnsweredAt)`.

**CareSignal**: Id, PatientId, Kind (`medicationMissed|mealMissed|symptom`), SubjectKey, WindowEnd (data), Evidence* (ids dos registros), Decision? (`important|dismissed`), DecidedByUserId?, DecidedAt?. Único `(PatientId, Kind, SubjectKey, WindowEnd)`. Criada aqui; quem a preenche é a 5.5.

## 3. Endpoints

| Método e rota (`/api/v1`) | Permissão | Corpo | Resposta | Erros (`code`) |
|---|---|---|---|---|
| GET `/inbox?filter=all\|pending\|alerts&patientId=` | própria caixa | | `InboxItem[]` | `not_found` |
| GET `/inbox/pending-count` | própria | | `{count}` | |
| POST `/inbox/{id}/read` | dono | | 204 | `not_found` |
| POST `/inbox/read-all?patientId=` | dono | | 204 | |
| POST `/inbox/{id}/actions` | dono + permissão da ação | `{action, text?}` | `InboxItem` | `forbidden`, `action_not_available`, códigos do módulo dono |
| POST `/inbox/{id}/undo` | dono | | `InboxItem` | `undo_expired` |
| GET `/patients/{patientId}/questions` | membro; responsável vê todas, os demais as próprias | | `Question[]` | `not_found` |
| POST `/patients/{patientId}/questions` | membro | `{id, text}` | `Question` | `validation`, `consent_required` |
| POST `/patients/{patientId}/questions/{id}/answer` | responsável | `{text}` | `Question` | `forbidden`, `question_already_answered` |
| PUT `/devices` | autenticado | `{pushToken, platform, appVersion}` | 204 | `validation` |
| DELETE `/devices/{pushToken}` | dono | | 204 | |

`actions` despacha para a classe de regras do módulo dono (solicitação, turno, pergunta, mudança do plano, Reposição, sinal); o `Inbox` não repete a regra.

## 4. Regras

### 4.1 Tabela do contrato 6 (C6)

"De plantão" = quem está em turno no paciente; sem turno, os profissionais (sem `family`); sem profissional, o responsável. Toda chave é única **por destinatário**. "Grupo" = chave de agrupamento (regra 4.2.3).

| Situação | Gatilho | Destinatários | `DedupKey` | Como se resolve | Grupo |
|---|---|---|---|---|---|
| Lembrete de dose | job: hora prevista da dose (fuso do paciente), sem registro | de plantão | `dose_reminder:{planItemId}:{data}:{HH:mm}` | registro da dose, ou suspensão do item; ao virar atraso, o lembrete é resolvido | paciente + `dose_reminder` |
| Atraso | job: fim da tolerância (C3.3) sem registro; 2º passo 30 min depois | de plantão; depois, o responsável | `late:{planItemId}:{data}:{HH:mm}` (os dois passos; quem já tem não recebe de novo) | registro: `outcome` "Feito com atraso (12:40)"; sem botão. No fim do turno, os de quem sai passam a quem está em turno, senão aos outros profissionais, senão aos responsáveis | paciente + `late_*` |
| Medicação não dada | ao gravar registro de dose "não feito" | responsável | `medication_missed:{recordId}` | tocar em Ver (lido); desfazer ou corrigir o registro resolve | paciente + tipo |
| Ocorrência | ao gravar registro `incident` | responsável e familiar | `incident:{recordId}` | lido; exclusão do registro resolve | paciente + tipo |
| Novo relato | ao gravar `Account` (a chamada é feita na 5.3) | responsável | `private_note:{accountId}` | lido; relato apagado remove o item | paciente + tipo |
| Turno não iniciado | job: início + 30 min sem turno iniciado | cuidador escalado e responsável | `late_shift_start:{shiftId}` | turno iniciado, cancelado ou fim previsto passado | paciente + tipo |
| Turno sem confirmação | job: 24 h antes (cuidador); 12 h antes (responsável) | cuidador; responsável | `shift_unconfirmed:{shiftId}` | confirmar, "Não posso", cancelar ou início passado | paciente + tipo |
| Turno vago | na criação do vago, se começar em < 24 h; job ao cruzar as 24 h; senão entra no resumo | profissionais; sem profissional, o responsável | `shift_vacant:{patientId}:{início}` | alguém aprovado no horário ou início passado | paciente + tipo |
| Mudança de medicação | ao salvar versão de medicamento no plano | profissionais e quem está na escala; sem ninguém, o responsável | `medication_changed:{planItemVersionId}` | "Vi a mudança" (Caixa, Tarefas ou passagem, C2.6) | paciente + tipo |
| Dúvida ou sugestão; resposta | criar `Question`; responder | responsáveis; quem perguntou | `question:{id}`; `question_answered:{id}` | a 1ª resposta resolve o item de todos os responsáveis; a resposta, ao ler | paciente + tipo |
| Item de Reposição | item urgente criado ou marcado urgente; demais no resumo | todos os membros | `supply_item:{itemId}` | "Chegou" ou remoção (spec 13) | paciente + tipo |
| Resumo do dia | job: 20:00 no fuso do paciente | todos os membros, só na Caixa | `daily_summary:{patientId}:{data}` | lido | não agrupa |
| Emergência | ao receber o disparo | familiares, quem está em turno e responsáveis | `emergency:{emergencyId}` | encerramento (`07-emergencia.md`) | não agrupa |

**Avisos que a spec 05 acrescenta** (ou que o contrato pede fora da tabela):

| Aviso | Destinatários | `DedupKey` | Resolve |
|---|---|---|---|
| Possível dose dupla, registros diferentes da mesma dose, limite passado, plano antigo (C10.4, C10.5, C2.8); nasce pendente | responsável | `record_to_check:{recordId}:{motivo}` | a contradição acaba (dose); registro corrigido ou apagado |
| Fora da escala (só quem é cuidador, C5.2); "Não posso" | responsável | `shift_off_schedule:{shiftId}`; `shift_declined:{shiftId}:{userId}` | lido |
| Resposta ao convite (aceito ou recusado) | responsável | `request_answered:{invitationId}` | lido (o convidado não recebe aviso: só vale o link) |
| "Me prontifico" e resultado | responsáveis; cuidador | `volunteer:{requestId}`; `request_answered:{requestId}` | aprovar, recusar ou vencer (C5.8) |
| Plantão escalado ou alterado; 1 h antes | cuidador | `shift_assigned:{shiftId}`; `shift_changed:{shiftId}` (editar cria outro turno); `shift_reminder:{shiftId}`. Uma série gera um aviso só, que responde por todos os plantões futuros ainda sem resposta | confirmar, recusar, cancelar ou iniciar (o lembrete, só recusar, cancelar ou iniciar) |
| Plano alterado (não medicação) | responsável, profissionais e quem está na escala | `plan_changed:{planItemVersionId}` | lido |
| Sinal (C8) | responsável | `care_signal:{signalId}` | "É importante" ou dispensar |
| Entrou, saiu, mudou de papel | responsável e familiar | `family_changed:{membershipId}:{ms}` | lido |

### 4.2 Gerais

1. C6: nada depende de IA. O resumo é montado por regra, com fontes (link por linha); sem relatos (C9.3a). Para cuidador, sem nomes de outras pessoas sobre horários vagos (C5.5).
2. C6: assunto resolvido sai sozinho. `Notifier.Resolve(subjectType, subjectId, kinds, outcome)` corre na transação que resolveu, para todos os destinatários, e cancela `Delivery` ainda em fila.
3. C6: "3 ou mais iguais viram um". Calculado na leitura, não gravado: mesmo destinatário, paciente e `Kind`, não resolvidos → um item com `count` e `children`, mantendo o `kind`; os `late_*` contam juntos e viram `late_group` ("3 itens atrasados"). No push, mesma *tag* de notificação.
4. Autor da ação não é avisado dela (ver dúvida 3), salvo no aviso de conferir registro: o responsável que registrou é quem confere.
5. `pending-count` conta itens pendentes não resolvidos, sem filtro de paciente (spec 05).
6. `read-all` ignora itens pendentes e a emergência (spec 05).
7. GET omite lidos há mais de 30 dias; ordem: emergência aberta, pendentes, depois `HappenedAt` decrescente.
8. C1.7: itens de paciente a que a pessoa perdeu o acesso não são devolvidos nem enviados. Conferir de novo no envio.
9. C10: aviso de fato vindo do offline sai no recebimento, com a hora do fato. Lembrete e atraso não se criam para dose que já tem registro.
10. Jobs são idempotentes pela `DedupKey`: inserir e ignorar o conflito. Só geram gatilhos das últimas 2 h, para uma parada do servidor não despejar avisos velhos (dúvida 8); o atraso de dose vale até 24 h depois do horário previsto.
11. C2.2: só o responsável responde; uma resposta.
12. C3.3: tolerância vem do plano (padrão 60 min medicação, 30 min o resto). O atraso vale para medicação e rotina; o lembrete, só para dose com hora ("se necessário" não tem).

### 4.3 Push (4.4)

1. `IPushSender` com falso (grava em memória) e, depois, Firebase. Envio pelo job, nunca dentro da transação.
2. Todo item cria `Delivery` por aparelho ativo, **exceto** o resumo do dia (só na Caixa).
3. Texto sem dado de saúde nas telas bloqueadas: "Hora do remédio de Dona Maria". Relato: "Novo relato" (C6). O detalhe o app busca autenticado.
4. Dados do push: `inboxItemId`, `patientId`, `link`, `tag` = `DedupKey`. A mesma *tag* evita tocar duas vezes com o lembrete local (spec 15).
5. Falha: nova tentativa com espera crescente, até 5; token inválido revoga o `Device`. Sair da conta apaga o aparelho.
6. C6: emergência e pendentes não podem ser silenciados. Não há opção de silenciar na API; bloqueio do Android não se contorna, o app avisa.

## 5. Correspondência com o front

| Função (spec) | Endpoint |
|---|---|
| `getInbox(filter, patientId?)` | GET `/inbox` |
| `getPendingCount()` | GET `/inbox/pending-count` |
| `markRead(itemId)` | POST `/inbox/{id}/read` |
| `markAllRead(patientId?)` | POST `/inbox/read-all` |
| `performAction(itemId, action, text?)` | POST `/inbox/{id}/actions` |
| `undoAction(itemId)` | POST `/inbox/{id}/undo` |
| `createQuestion(patientId, text)` | POST `.../questions` (o front gera o `id`) |
| `answerQuestion(questionId, text)` | POST `.../questions/{id}/answer` (passa a exigir `patientId`) |
| `listQuestions(patientId)` | GET `.../questions` |
| `confirmPlanChange(changeId)` | endpoint da passagem (`05-passagem.md`); resolve o item daqui |
| sem função | PUT e DELETE `/devices` |

## 6. Tarefas

### 4.1 Caixa de entrada, dúvidas

Construir: entidades `InboxItem`, `Delivery`, `Question`, `CareSignal`; `Notifier` (`Notify`, `Resolve`); endpoints de caixa e dúvidas; chamadas do `Notifier` nos módulos já prontos (registros, plano, turnos, escala, convites).

**Pronto quando:** cada evento da tabela que nasce de uma ação cria item só para os destinatários certos e some ao ser resolvido por qualquer caminho.

Testes: `C6_<situação>_destinatarios` (um por linha que nasce nesta tarefa; relato na 5.3, emergência na 4.3, Reposição na 8.1); `C6_Resolvido_sai_para_todos`; `C6_Tres_iguais_viram_um`; `C2_2_So_responsavel_responde` (nega cuidador e familiar); `C2_6_Vi_a_mudanca_resolve_nos_tres_lugares`; `C1_7_Sem_acesso_nao_ve_itens`; item de outro usuário dá 404; `read-all` poupa pendentes.

### 4.2 Agendador

Construir: jobs de lembrete, atraso (2 passos), turno não iniciado, sem confirmação, vago, lembrete de 1 h e resumo das 20 h.

**Pronto quando:** avançando o relógio falso, cada linha temporal da tabela aparece na hora, uma vez, mesmo com o job rodando duas vezes.

Testes: `C6_Job_duas_vezes_nao_repete`; bordas "de plantão" (com turno, sem turno, sem cuidador); `C3_3_Atraso_no_fim_da_tolerancia`; dose que atravessa a meia-noite; 20:00 em fuso diferente de São Paulo; dose registrada antes não gera aviso; vigência nova do plano (C2.4) não avisa dose antiga.

### 4.4 Push no Android

Construir: `Device`, `IPushSender` (falso e real quando houver conta), job de envio de `Delivery`.

**Pronto quando:** com o falso, cada item gera um envio por aparelho, sem texto de saúde; o real espera a conta no Firebase.

Testes: `C6_Push_de_relato_sem_texto`; resumo não gera push; falha é reenviada; token inválido é revogado; resolvido antes do envio cancela.

### Decisões tomadas na 4.1

- Dose registrada, com qualquer situação, resolve os avisos da dose (assunto `dose` + `taskId`).
- Aviso resolvido some da caixa; só fica o que o dono fez por ele (`outcome`). Texto livre (dúvida, resposta, ocorrência, motivo) não é copiado para o aviso: o app o busca pela rota do assunto, com `subjectId`.
- Perder um papel resolve as pendências que só ele atendia. Uma versão nova de item do plano resolve os avisos das anteriores.
- Ações no servidor: `approve`, `reject`, `confirm_shift`, `decline_shift`, `reply`, `confirm_change`, `mark_important`, `dismiss`, `checked` ("Está certo", no registro para conferir). `view` é navegação do app. Desfazer só existe para `approve` e `reject` (1 min); os outros pedidos recusados junto continuam recusados.
- **Série:** o aviso tem o assunto `shift_series`; "Confirmar" e "Não posso" valem para todos os plantões futuros da série ainda sem resposta, e "Não posso" encerra a geração de novos dias. Para recusar um dia só, usa-se a Escala. O aviso sai quando não sobra plantão da série sem resposta. Os dias gerados depois não geram aviso novo (o "sem confirmação" da 4.2 os cobre).
- Item resolvido por outro caminho não aceita ação (`action_not_available`); só o reenvio da própria, que devolve o item sem executar de novo (a resposta a dúvida segue, para recusar texto diferente). O desfecho é gravado na transação da ação. Confirmar uma versão do plano já em vigor resolve, para quem confirmou, as anteriores do item.
- Desfazer a aprovação é recusado se o turno criado começou, foi cancelado ou trocado; desfazer a recusa exige que quem pediu ainda seja cuidador e que o horário continue vago.
- Mudança agendada no plano não resolve o aviso da versão ainda vigente.
- Ler o item que representa um grupo marca todos os itens dele.
- A Caixa não entra em `/sync/changes` (precisa de internet, como a spec).

### Decisões tomadas na 4.4

- O título do push é só o tipo do aviso e o apelido do paciente ("Hora do remédio: Dona Maria"), montado do `Kind`, nunca do título ou detalhe do item. O corpo fica vazio; o detalhe o app busca autenticado.
- A fila sai por um serviço próprio (`Jobs/DeliveryDispatcher`, que desde a 4.5 também manda o e-mail da emergência; push e e-mail em laços separados), acordada quando algo entra na fila e na hora de cada nova tentativa. Cada envio é reservado por 2 min antes de sair (`SKIP LOCKED`): duas instâncias não repetem, e uma queda no meio só atrasa. Queda entre o envio e a gravação repete o push, que a *tag* substitui no aparelho.
- Na hora de enviar confere de novo: item não resolvido, aparelho ativo e ainda da pessoa, e acesso ao paciente. O que não passa é cancelado.
- Falha passageira: até 5 tentativas, com 30 s, 2 min, 8 min e 32 min entre elas. Na emergência, até 30 tentativas a cada 10 s (cerca de 5 min).
- Alarme calado não volta a tocar: se o aviso já tem `stopAlarm`, a nova tentativa sai sem `alarm`.
- Cada conta guarda os 10 aparelhos vistos por último; os outros são apagados no registro.
- O laço dos trabalhos agendados apaga a `Delivery` fora da fila há mais de 30 dias.
- `tag` = `DedupKey` (regra 4.3.4); o agrupamento de 3 ou mais iguais no aparelho fica com o app.
- O token é do aparelho: quem o registra o leva. O app chama `DELETE /devices/{token}` antes de sair da conta; redefinir a senha apaga todos os aparelhos da conta. Token com `/` ou espaço é recusado.
- `Device` é dado da conta: não entra na exportação nem no expurgo do paciente. `Delivery` segue o aviso e é apagada com ele; é registro técnico e não se exporta.
- Aviso reaberto por Desfazer não toca de novo, e quem registra o aparelho não recebe o que já estava na caixa.
- Não há conta no Firebase: `FakePushSender` só registra no log o sinal e o id do aviso.

### Decisões tomadas na 4.2

- O agendador só olha o paciente que mudou ou cuja hora chegou (`PatientSchedule`, arquitetura 4), depois das transições de turno. Uma passada sem travas compara o que deveria existir com o que existe; só o paciente com diferença é travado, relido e gravado. **Marco novo numa regra por horário entra também em `NextCheck`**; esquecido, o efeito atrasa até 6 h.
- **Recuperação:** lembrete de dose e "não iniciado" só saem até 2 h depois do gatilho; o atraso (os dois passos), até 24 h depois do horário previsto. Sem confirmação, lembrete de 1 h e turno vago valem enquanto a situação durar e o turno não começar. O resumo sai das 20:00 à meia-noite do paciente.
- Sem consentimento ou em exclusão, nada novo é avisado, e os avisos de dose abertos saem.
- "Sem confirmação" ao cuidador só quando o turno já existia 24 h antes (senão "Plantão escalado" já pede a resposta); ao responsável, sempre que faltarem menos de 12 h. O responsável é só informado, assim como em "não iniciado".
- Os avisos de dose usam como assunto o `taskId` (`item|data|HH:mm`), também na chave.
- Desfeito o único registro da dose, o atraso reabre (até vencer) e o lembrete é apagado, para o agendador recriar se ainda for hora. "Feito com atraso" só quando a hora do fato passou do fim da tolerância.
- O atraso vence 24 h depois do horário previsto (o job o resolve; a dose segue sem registro no dia e no resumo). Antes disso, sai com o registro, ou se o item for suspenso ou excluído. Corrigido o registro para "não feito", perde o "Feito com atraso".
- Confirmar o turno não tira o lembrete de 1 h nem o "não iniciado"; iniciar ou cancelar tira.
- Os três tipos `late_*` de dose agrupam em `late_group`.
- Turno vago é o vago de cobertura que começa em menos de 24 h, para pacientes com duas pessoas ou mais; assunto `paciente:início`. O vago de mais de 24 h é cortado nas meias-noites do paciente, um aviso por dia. Coberto ou começado, o aviso é apagado, para avisar de novo se o horário voltar a vagar. `volunteer` pede o bloco inteiro, usa o id do aviso como id do pedido e não é oferecido a menos de 6 h do início.
- `start_shift` é do app, como `view`: ele usa a rota de iniciar turno, que resolve o aviso.
- Medido na revisão, com 1.000 pacientes de 5 itens: rodada sem novidade em cerca de 0,2 s, sem travar ninguém; rodada com novidade para todos, de 13 a 18 s, um paciente por vez.
- O resumo traz tarefas até as 20h (feitas, não feitas, sem registro), número de ocorrências e vagos dos próximos 7 dias, sem nomes nem texto livre, igual para todos.

## Faltas da API fechadas depois da 7.2, como ficou

- **Um pedido por turno e pessoa.** Quando o job cria "Turno sem confirmação" para o cuidador, o "Plantão escalado" ou "Plantão alterado" pendente dele para o mesmo turno é resolvido (`Notifier.ShiftRequestSupersededAsync`), inclusive o aviso da série a que o turno pertence. Confirmar ou recusar resolve todos os avisos pendentes do turno, como antes.
- **Confirmar este e os seguintes.** O "Turno sem confirmação" de um dia que pertence a uma série traz, depois de `confirm_shift` e `decline_shift`, a ação `confirm_following`: confirma a série como `scope: following` (04-turnos) e o desfecho fica "Você confirmou este e os seguintes às HH:mm". No turno avulso a ação não é oferecida (`InboxQueries.OfferedActions`); assim quem ignorou o "Plantão escalado" da série até o primeiro lembrete não perde o "confirmar tudo" na Caixa.
- **"Sugerir ao responsável".** A dúvida enviada com o id da resposta `no-permission` do assistente (mesma pessoa e paciente) grava `resolved: "sent"` nessa resposta, na mesma transação (`QuestionRules.AskAsync`). Id de resposta de outra pessoa não marca nada.
- **Sem cuidador fixo.** Com `Patient.NoCoverage` não há turno vago a avisar.

## Anotado para depois

- O resumo tem um link só (`/tarefas`); o contrato pede fontes, e um link por linha exige campo novo no aviso e a tela.
- "Me prontifico" pela Caixa não tem Desfazer (a spec 05 mostra 6 s); desiste-se pela Escala.
- Plantão criado a menos de 12 h avisa "sem confirmação" aos outros responsáveis na mesma hora.
- Quem se prontificou e foi recusado não recebe de novo o mesmo vago (o aviso resolvido segura a chave).
- **Sender real do Firebase:** implementar `IPushSender` quando houver conta: dados `inboxItemId`, `patientId`, `link`, `tag` e `signal`; canal próprio e alta prioridade quando `alarm`; sem título, mensagem silenciosa.
- **7.4:** o aparelho continua registrado se o app sair da conta sem internet ou se a sessão vencer (30 dias). O app precisa remover o token ao voltar; avaliar se o servidor deve parar de enviar a aparelho sem uso.
- **Sender real, tempo limite:** o envio é sequencial, em lotes de 20. Dar timeout curto ao provedor: com o padrão de 100 s a emergência espera o lote inteiro e a reserva de 2 min vence, o que duplica envios com duas instâncias.
- Reatribuir ou excluir um plantão não avisa o cuidador que o perdeu (a tabela não pede): perguntar ao usuário.
- A listagem da caixa não tem paginação, e informativo não lido acumula.
- **Sinais (5.5):** a chave da refeição é item e horário; mudado o horário no plano, a contagem recomeça.
- **Sinais (5.5), decidido:** vão a todos os responsáveis, inclusive quem registrou (exceção à dúvida 3).

## 7. Dúvidas

1. **Sintoma repetido (C8):** nenhum registro tem campo de sintoma; `incident.description` é texto livre. *Recomendo:* na v1 só medicação e refeição; sintoma depende de uma lista fechada a definir.
2. **Onde os sinais entram:** contrato e spec 05 tratam como aviso; o README os põe na 5.5. *Recomendo:* entidade e ações na 4.1, regra na 5.5.
3. **Autor entre os destinatários:** o contrato diz "todos"/"responsável" sem excluir quem fez; a spec 13 exclui quem criou. *Recomendo:* excluir o autor.
4. **Familiar e "Plano alterado":** pergunta aberta da spec 05; o contrato não lista. *Recomendo:* seguir a spec (sem familiar) até o usuário decidir.
5. **Reforços** de turno não encerrado, dúvida e prontificação sem resposta (`late_shift_end`, `late_question`, `late_request`): sem prazo no contrato nem na spec. *Recomendo:* não construir na v1.
6. **Desfazer ação da caixa:** a tela mostra 6 s (8 s na Reposição); o servidor não tem prazo definido, e desfazer "Aceitar" remove um vínculo. *Recomendo:* aceitar até 1 min no servidor.
7. **Agrupamento:** `InboxKind` só tem `late_group`; o contrato agrupa qualquer tipo. *Recomendo:* devolver `kind` original com `count` e `children`, mantendo `late_group` nos atrasos.
8. **Avisos após parada do servidor:** nada escrito. *Recomendo:* janela de 2 h (regra 4.2.10); o resumo do dia só sai no mesmo dia.
9. **Lido e resolvido:** a spec não diz se item informativo lido continua na lista. *Recomendo:* continua por 30 dias.
10. A spec 05 cita `getSummary(patientId).unread` e `refreshSummary()`, que não existem no front. *Recomendo:* usar `getPendingCount`.
11. Dúvida sem consentimento: o contrato fala em "registro". *Recomendo:* bloquear (`consent_required`), pois o texto costuma ter dado de saúde.
12. **Latência:** o agendador acorda na hora do aviso; se o anúncio do banco se perder, em até 1 min.
