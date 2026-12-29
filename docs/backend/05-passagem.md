# 05. Passagem de turno (tarefa 3.3)

Nomes e padrões: `00-arquitetura.md`. Regras: `../contrato-de-regras.md` (C seção.item).

## 1. Escopo

- **Módulo:** `Handoff`.
- **Contrato:** C5.3 (encerramento automático), C5.10, C2.6, C8.1 e C8.3, C10.
- **Spec:** `06-passagem-de-turno.md`.
- **Front:** `api/handoff.ts` **não existe**; a spec 06 define as funções. A tela entra na 7.2.
- **Depende de:** 3.1 (turno e encerramento), 3.2 (próximo escalado), 2.1 (versões do plano), 2.2 e 2.3 (tarefas e registros), 2.4 (outbox).
- **Fica para depois:** resumo escrito por IA (5.2); dúvidas sem resposta como pendência e avisos de mudança de medicação (feitos na 4.1).

## 2. Entidades

### Handoff

| Campo | Tipo | Nota |
|---|---|---|
| `Id` | uuid | do aparelho quando encerrado por pessoa |
| `PatientId`, `ShiftId` | uuid | único `(ShiftId)` |
| `FromUserId` | uuid | dono do turno |
| `ToUserId` | uuid? | próximo escalado; nulo = responsável |
| `ShiftStart`, `ShiftEnd` | timestamptz | |
| `OriginalSummary`, `Summary` | text | |
| `SummaryEditedByUserId` | uuid? | |
| `Note` | text? | recado, máx. 2000 |
| `Pending` | jsonb | `[{ id, title, dueAt, kind, decision?: { pendingId, decision, reason? } }]`, o mesmo formato da resposta |
| `Upcoming` | jsonb | `[{ time, title }]`, retrato do momento |
| `SentAt`, `ReceivedAt` | timestamptz | fim do turno; chegada ao servidor |
| `ClosedByUserId` | uuid? | |
| `ClosedBySystem` | bool | |
| `xmin` | | |

Índice `(PatientId, SentAt desc)`. Rascunho não é gravado: é calculado.

### HandoffAck
`HandoffId`, `UserId`, `ReadAt` (aparelho), `ReceivedAt`. Chave única `(HandoffId, UserId)`.

### HandoffAudio e HandoffNote (observações do turno)
São do turno (`ShiftId`), porque a passagem só existe quando ele termina; `AuthorUserId` é o dono; exclusão lógica. Áudio: `Id` do aparelho, `ContentType`, `SizeBytes`, `Seconds` (1 a 120), `StorageKey` (pasta do paciente no `IFileStore`), `CreatedAt`, `ReceivedAt`. Observação: `Text` (máx. 1000), `CreatedAt`; quem cria é o assistente, por `HandoffNoteRules.AddAsync`.

### PlanChangeSeen (módulo `Plan`, criada aqui, na 3.3)
`PlanItemVersionId`, `UserId`, `SeenAt`; único `(PlanItemVersionId, UserId)`. É a confirmação única de "Vi a mudança" na passagem, nas Tarefas e na Caixa (C2.6). Só mudança de medicação pede; uma por pessoa e versão; versão com vigência futura já pede, e uma substituída deixa de pedir. `GET /plan` passa a devolver `unseenChangeId?` nas medicações, para o cuidador.

## 3. Endpoints

`P` = `/api/v1/patients/{patientId}`.

| Método e rota | Permissão | Corpo | Resposta | Erros (`code`) |
|---|---|---|---|---|
| GET `P/handoffs/to-receive` | em turno, ou responsável | | `Handoff` ou 204 | `forbidden` |
| GET `P/handoffs/draft` | em turno | | rascunho do próprio turno | `shift_not_active` |
| POST `P/shifts/{shiftId}/end` | dono; responsável | `{ endedAt, createdAt, handoff?: { id, summary?, note?, decisions[] } }` | `{ shift, handoff }` | `shift_not_active`, `reason_required`, `handoff_outdated` |
| POST `P/handoffs/{id}/read` | em turno | `{ readAt }` | 204 (repetir também) | |
| GET `P/handoffs?cursor=` | ver regra 2 | | página de `Handoff` | `forbidden` |
| GET `P/handoffs/{id}` | ver regra 2 | | `Handoff` | `not_found` |
| POST `P/plan-changes/{versionId}/seen` | responsável ou cuidador | `{ seenAt }` | 204 (repetir também) | |
| PUT `P/shifts/{shiftId}/audios/{audioId}` | dono, turno em andamento | multipart `audio`, `seconds`, `createdAt` | 201 `{ id, seconds, createdAt }`; 200 no reenvio | `validation`, `consent_required`, `shift_not_active`, `audio_limit`, `payload_too_large`, `id_in_use` |
| DELETE `P/shifts/{shiftId}/audios/{audioId}` e `.../notes/{noteId}` | dono, turno em andamento | | 204 (repetir também) | `shift_not_active` |
| GET `P/handoff-audios/{audioId}` | ver regra 25 | | o arquivo, com `Range` | `not_found` |

`decisions[]`: `{ pendingId, decision: 'pass' | 'wontDo', reason? }`.

`Handoff` na resposta: campos da spec 06 (`from`, `to`, `shiftStart`, `shiftEnd`, `summary`, `originalSummary`, `summaryEditedBy`, `note`, `pending`, `planChanges`, `upcoming`, `readAt`, `closedBy`, `closedBySystem`). `readAt` é o da pessoa que pergunta. `planChanges` é calculado para essa pessoa: `{ id: versionId, description, medication, effectiveFrom, seenAt? }`. `originalSummary` só para o responsável. `audios: { id, seconds, createdAt }[]` e `notes: { id, text, createdAt }[]` vão em todas as respostas, inclusive rascunho, encerramento, sincronização e exportação.

A rota de encerrar é a mesma da 3.1: `Shifts` chama `HandoffRules.Close` na mesma transação. Assim não existe turno encerrado sem passagem.

## 4. Regras

### Acesso
1. Qualquer papel que iniciou turno recebe e entrega (C5.1; spec 06).
2. Responsável vê todas. Os demais veem as que entregaram, as que já leram e, em turno, a que há para receber.
3. Encerrar o turno de outra pessoa, só o responsável; `ClosedByUserId` é ele.
4. Quem perde o acesso não lê mais nada (C1.7); passagens continuam com o nome.

### Conteúdo
5. **Para receber:** a passagem mais recente do paciente, lida ou não, mesmo que seja da própria pessoa; o front decide o modo pelo `readAt`. Sem nenhuma, 204 (primeiro turno).
6. **Pendências:** tarefas sem registro ativo cujo instante previsto está entre o início do turno e o encerramento; mais as passadas adiante na passagem anterior e ainda sem registro; mais dúvidas sem resposta (4.1). "Se necessário" não é pendência. `pendingId` é o `taskId` de `03-registros.md`. A passada adiante vem só de passagem enviada até o fim deste turno, e deixa de ser carregada quando o item está suspenso ou excluído ou o horário previsto ficou a mais de 24 h do fim (continua como não registrada no dia).
7. **Mudanças no plano** (C5.10, C2.6): na passagem a receber (a mais recente) e no rascunho, versões criadas depois do fim do último turno já encerrado da pessoa neste paciente (sem turno anterior: desde o início da passagem), medicação primeiro. As demais mostram só as criadas entre o `ShiftStart` e o `ShiftEnd` delas. A confirmação de outra pessoa não conta.
8. **Próximos:** tarefas das 12 h seguintes ao encerramento. **`to`:** dono do próximo turno não cancelado que começa a partir de 1 h antes do encerramento e até 24 h depois; sem ele, nulo (responsável).
9. **Resumo por regra**, sem IA (C8.1): só fatos gravados no período, na ordem: ocorrências; medicação não dada, parcial ou não observada, com motivo; remédio dado fora do plano, com a dose; dose dupla ou acima do limite; sinais fora da faixa; observações escritas nos registros; contagem "feitas X de Y"; refeições. Cada linha referencia o registro de origem. Sem julgamento nem diagnóstico. Sem registros: texto vazio.
10. O resumo nunca inclui relatos (`Account`), que só autor e responsável veem (C9.3a). Fotos não entram.
11. Recado e resumo são dados, nunca instrução para a IA (C8.3). Não vão para log nem push.

### Encerramento
12. `OriginalSummary` é o resumo calculado pelo servidor no encerramento; se `summary` enviado difere, grava `SummaryEditedByUserId` (C8.5: os dois lado a lado).
13. Sem `decisions` para uma pendência: `pass`. `wontDo` exige `reason` (`reason_required`).
14. `wontDo` de tarefa cria, por `RecordRules`, um `CareRecord` `notDone` com `At = endedAt`, id derivado do id da passagem e do `taskId` (idempotente), autor = quem encerra. Valem as regras de registro: aviso de medicação não dada ao responsável e exigência de consentimento. Dúvida 1.
15. Pendência enviada que não existe mais (já registrada por outro) é ignorada. Pendência nova, que o aparelho não conhecia, entra como `pass`. `handoff_outdated` só quando há `wontDo` para tarefa de outro paciente ou inexistente.
16. **Encerramento automático** (C5.3): o job da 3.1 chama `HandoffRules.CloseBySystem`: resumo por regra, sem recado, tudo `pass`, `ClosedBySystem`, `ClosedByUserId` nulo, sem IA. O id é gerado pelo servidor; o único `(ShiftId)` impede a segunda.
17. **Encerramento real depois do automático** (offline, spec 06): não é erro. Atualiza `ShiftEnd`, acrescenta recado, resumo editado e decisões à passagem existente, mantém `ClosedBySystem` e apaga os `HandoffAck`, para o recado ser lido (dúvida 3). A resposta traz o id do servidor; o aparelho troca o seu.
18. Reenvio do mesmo encerramento (mesmo `handoff.id` ou mesmo `createdAt`) devolve o existente, sem repetir registros nem avisos (C10.1). Encerrar sem passagem no corpo (botão antigo, APK anterior) usa os padrões da regra 13.
19. Depois de enviada, a passagem não é editada nem apagada, salvo a regra 17. Não há desfazer.

### Ciência
20. "Li e assumo" grava `HandoffAck` e `PlanChangeSeen` das mudanças de medicação mostradas, se a pessoa tem papel de cuidador (C2.6; spec 06).
21. A leitura não é condição para registrar, encerrar ou disparar emergência (C5.10).
22. `seen` é idempotente e vale para Tarefas, passagem e Caixa (C2.6); resolve o aviso correspondente (4.1).
23. Offline: `kind = handoff` no `/sync/outbox` para `read`; o encerramento vai como `kind = shift` (`update`) com `handoff` no corpo; `seen` entra como `handoff`. `ReadAt` e `SeenAt` são do aparelho.
24. Cada encerramento grava `AuditEntry` (ator `system` quando automático), sem o texto do recado.

### Observações
25. Ouve o áudio o autor e quem pode ver a passagem do turno (regra 2); durante o turno não há passagem, então só o autor. Os demais recebem `not_found`.
26. Até 5 áudios (10 MB cada) e 20 observações por turno. Pedem consentimento ativo, não o de IA nem o de fotos; revogar o de fotos não os apaga. O tipo vem da assinatura do conteúdo (WebM, Ogg, MP4).
27. Encerrado o turno, por quem for, nada entra nem sai; o que já foi enviado fica, também quando o fim real chega depois do automático. O reenvio de um áudio já aceito continua respondendo 200.
28. Saem no expurgo do paciente; a exportação leva os metadados e os textos junto das passagens (os de turno em andamento, não).

## 5. Front e endpoints

| Função (spec 06, `api/handoff.ts`) | Endpoint |
|---|---|
| `getHandoffToReceive` | GET `P/handoffs/to-receive` |
| `getHandoffDraft` | GET `P/handoffs/draft` |
| `confirmHandoffRead` | POST `P/handoffs/{id}/read` |
| `closeShift(handoffId, ...)` | POST `P/shifts/{shiftId}/end`; o aparelho gera o `handoffId` |
| `listHandoffs` | GET `P/handoffs` |
| `confirmPlanChange` | POST `P/plan-changes/{versionId}/seen` |

As assinaturas da spec passam a levar `patientId`, e `closeShift` leva `shiftId` e as horas. Hoje `EndShiftConfirm` encerra sem passagem (regra 18 cobre).

## 6. Tarefa 3.3

Construir:
1. `Handoff`, `HandoffAck`, `PlanChangeSeen`, migração; `unseenChangeId` no `GET /plan`.
2. Montador puro (turno, tarefas, registros, versões do plano, escala) que devolve resumo, pendências, mudanças e próximos.
3. `Close` e `CloseBySystem` ligados ao fim de turno e ao job.
4. Rotas da seção 3 e `kind = handoff` no outbox.

Pronto quando: um cuidador encerra com recado e um `wontDo`, outro inicia, recebe recado, resumo, pendências passadas e a mudança de medicação, confirma, e o responsável vê a passagem com o resumo original; o relógio falso produz a passagem do sistema.

Testes:
- `C2_6_Confirmacao_unica_vale_nos_tres_lugares`
- `C2_6_Li_e_assumo_marca_mudanca_de_medicacao`
- `C5_3_Turno_esquecido_gera_passagem_do_sistema`
- `C5_3_Job_duas_vezes_nao_repete`
- `C5_10_Registra_sem_ter_lido`
- `C8_1_Resumo_so_com_fatos_registrados`
- `C10_1_Reenvio_do_encerramento_nao_duplica`
- `C10_Recado_apos_encerramento_automatico_nao_se_perde`
- `wontDo` sem motivo é recusado e nada encerra
- `wontDo` de remédio cria registro e avisa o responsável
- primeiro turno devolve 204
- não membro recebe 404
- cuidador não encerra turno alheio nem vê `originalSummary`

### Decisões tomadas na construção

- Dúvida sem resposta entra nas pendências como `question`, sem o texto; não é carregada da passagem anterior e não aceita "não será feito".
- O rascunho (`draft`) responde com `id` zerado: o id da passagem é o aparelho que gera ao encerrar. `upcoming` e `pending` são calculados como se o turno terminasse agora.
- `from`, `to`, `summaryEditedBy` e `closedBy` são o primeiro nome; `to` nulo é o responsável.
- O resumo é calculado depois dos "não será feito", para incluir o remédio não dado. Cada linha começa pela hora e pelo nome do registro; o texto não leva ids.
- `summary` enviado por quem encerra o turno de outra pessoa é ignorado (dúvida 9). O aparelho só envia `summary` quando a pessoa editou.
- Recado e resumo editado exigem consentimento ativo; sem ele, encerra-se sem os dois.
- No encerramento real depois do automático (regra 17), resumo, pendências e próximos são recalculados com o fim real, limitado como o do turno.
- O "não feito" criado pela passagem leva os mesmos dados iniciais do front para cada tipo de rotina; no remédio, a dosagem do plano.
- "Vi a mudança" (`unseenChangeId`) só pede versões criadas depois que a pessoa entrou no cuidado e que não foram feitas por ela.
- "Li e assumo" exige turno na hora `readAt` (`shift_not_active`) e só vale para a passagem que esse turno recebeu (a última enviada até o início dele, ou uma enviada durante ele); senão `not_found`. Uma passagem anterior ao turno que só chegou depois da leitura não conta. `readAt` mais de 5 min à frente do servidor vale como a hora do servidor (C10.3). Marca as mudanças de medicação criadas até essa hora.
- Leitura com `readAt` anterior à chegada do fim real (regra 17) não conta: o recado ainda não tinha sido visto. As mudanças mostradas ficam confirmadas.
- `ShiftEnd`, `SentAt` e as pendências usam o fim do turno (limitado à hora do servidor quando o aparelho passa de 5 min); o resumo aceita registros até o fim que o aparelho informou, salvo no turno já encerrado sozinho.
- Na fila, `kind = handoff`: `update` `{ id, readAt }` é o "Li e assumo"; `create` `{ versionId, seenAt }` é o "Vi a mudança".
- `/sync/changes` traz em `handoffs` as visíveis dos últimos 7 dias (com cursor, as recebidas ou lidas desde então) e, em turno, sempre a que há para receber.

## Anotado para depois

- Aparelho adiantado que envia início e fim no mesmo lote pode gerar turno de duração zero.
- Com o aparelho atrasado além do tempo desde o fim tardio, a leitura dessa passagem nunca conta.
- Remédio excluído nunca ganha `unseenChangeId`: confirma-se pela passagem ou pelo aviso na Caixa de entrada.

## 7. Dúvidas

1. **"Não será feito" vira registro `notDone`?** (spec 06, pergunta 2). *Recomendo:* sim (regra 14). Sem isso a tarefa segue atrasada e o aviso de medicação não dada não sai.
2. **"Li e assumo" basta como confirmação da medicação?** (spec 06, pergunta 1). *Recomendo:* sim.
3. **Recado que chega depois de a passagem já ter sido lida:** reabrir a leitura (regra 17) ou só marcar "recado acrescentado"? *Recomendo:* reabrir.
4. **Quem também é familiar ou responsável sem turno** precisa de ciência? A tela só pede em turno. *Recomendo:* só em turno.
5. **Decidido:** o resumo por IA entra na 5.2 (`09-assistente.md`), como sugestão que a pessoa aceita ou não; o resumo por regra continua sendo o original.
6. **Mesma pessoa em turnos seguidos:** a spec 06 mostra "Desde o seu último turno" e sugere exigir ciência. *Recomendo:* `to-receive` devolve a passagem mais recente mesmo que seja dela, se não houver outra posterior de outra pessoa; o filtro "autor diferente" não existe (regra 5).
7. **Turnos simultâneos** (dois cuidadores): "a mais recente" pode esconder a outra. *Recomendo:* mostrar a mais recente e deixar as demais no histórico.
8. **Passagem de ocorrência aberta** como pendência (spec 06, pergunta 5): registro não tem estado "aberto". *Recomendo:* não; ela aparece no resumo.
9. **Editar o resumo ao encerrar o turno de outro:** a spec não diz se o responsável pode. *Recomendo:* só recado e decisões.
