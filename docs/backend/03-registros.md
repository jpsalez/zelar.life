# 03. Tarefas do dia e registros (tarefas 2.2 a 2.5)

Nomes e padrões: `00-arquitetura.md`. Regras: `../contrato-de-regras.md` (citado como C seção.item).

## 1. Escopo

- **Módulo:** `Records`, mais os endpoints de sincronização (parte de servidor da spec 15).
- **Contrato:** C2 (itens 4, 5, 8), C3 (menos 3.11), C10, C1.5 e C1.7.
- **Specs:** `01-tarefas-e-registros.md`; `15-offline-e-android.md` ("Envio e conflitos" e "Dados e estados", só o back-end).
- **Front:** `api/records.ts`. `recordsSeed.ts` some na integração; `VITALS_RANGES` vira constante no servidor.
- **Relato (`Account`):** é deste módulo, mas construído na 5.3 (`09-assistente.md`).
- **Depende de:** 0.3; 1.2 (paciente, fuso, consentimento); 1.3 (`PatientAccess`); 2.1 (`PlanItem`, `PlanItemVersion`).
- **Ainda não existe nesta fase (criar a classe com o corpo mínimo, a tarefa dona completa):**
  - `ShiftRules.IsOnShiftAsync(database, userId, patientId, at)` devolve `false` até a 3.1.
  - `Notifier` sem efeito até a 4.1, quando passou a gravar os avisos.

## 2. Entidades

### CareRecord

| Campo | Tipo | Nota |
|---|---|---|
| `Id` | uuid | criado no aparelho |
| `PatientId`, `AuthorUserId` | uuid | |
| `PlanItemId` | uuid? | nulo no registro avulso |
| `ScheduledDate` | date? | data local da dose ou ocorrência |
| `ScheduledTime` | time? | nulo em "se necessário" e avulso |
| `Type` | text | tipo do registro |
| `Title` | text | cópia do título do plano na versão usada; no remédio fora do plano, o nome escrito; vazio nos outros avulsos |
| `Status` | text | `done`, `partial`, `notDone`, `notObserved` |
| `Reason` | text? | obrigatório fora de `done`; em `done`, o motivo do atraso |
| `Note` | text? | |
| `Data` | jsonb | um formato por `Type`; em `incident`, com `category` (`fall`, `unwell`, `other`) |
| `At` | timestamptz | hora do fato (aparelho) |
| `CreatedAt` | timestamptz | hora do lançamento (aparelho) |
| `ReceivedAt` | timestamptz | hora do recebimento (`TimeProvider`) |
| `PlanVersion` | int? | versão do plano que estava no aparelho |
| `Via` | text | `form`, `assistant`, `system` |
| `OffShift`, `ByFamily` | bool | calculados pelo servidor |
| `OverLimitReason` | text? | |
| `Flags` | text[] | `possibleDoubleDose`, `planChanged`, `overLimit`, `checkTime` |
| `IsDuplicate` | bool | segundo registro ativo da mesma dose |
| `DeletedAt`, `DeletedByUserId` | | exclusão lógica |
| `UpdatedAt` | timestamptz | última mudança no servidor, inclusive de marcas; base do cursor de `/sync/changes` |
| `xmin` | | `version` |

Índices:
- Único parcial `(PatientId, PlanItemId, ScheduledDate, ScheduledTime)` onde `ScheduledTime IS NOT NULL AND DeletedAt IS NULL AND IsDuplicate = false`. É a garantia de C3.10, inclusive em corrida.
- `(PatientId, At)`; `(PatientId, UpdatedAt)`; `(PatientId, ScheduledDate)`; `(PatientId, PlanItemId, At)` para o "se necessário".

### RecordEdit
`Id`, `RecordId`, `UserId`, `At` (lançamento da correção), `ReceivedAt`, `Reason` (obrigatório), `Before` (jsonb: status, reason, note, data, at). Índice `(RecordId, At)`.

### Photo
`Id` (do aparelho), `PatientId`, `RecordId`, `UploadedByUserId`, `ContentType`, `SizeBytes`, `StorageKey`, `CreatedAt`, `ReceivedAt`, `DeletedAt`. Índice `(RecordId)`. O arquivo fica no `IFileStore`; a chave não leva nome de pessoa.

## 3. Endpoints

Todas as rotas abaixo de `/api/v1/patients/{patientId}`, salvo `/sync`. 401, 404 `not_found` e 400 `validation` valem em todas.

| Método e rota | Permissão | Corpo | Resposta | Erros (`code`) |
|---|---|---|---|---|
| GET `/tasks?date=` | ver | | `Task[]` | |
| GET `/records?date=&scope=extra` | ver | | `{ record, taskTitle? }[]` | |
| GET `/records/{id}` | ver | | `CareRecord` | |
| GET `/vitals-ranges` | ver | | `Record<string, { normal, critical }>` | |
| POST `/records` | registrar | `RecordDraft` | 201 `CareRecord`; 200 se repetido | `consent_required`, `future_time`, `retroactive_limit`, `reason_required`, `dose_already_recorded`, `as_needed_limit`, `id_in_use` |
| PUT `/records/{id}` | autor em 24 h, ou responsável | `RecordDraft` + `correctionReason`, `version` | `CareRecord` | `correction_window_closed`, `reason_required`, `future_time`, `retroactive_limit`, `conflict`, `consent_required`, `forbidden` |
| POST `/records/{id}/undo` | autor no prazo, ou responsável | `{ createdAt }` | 204 (repetir também 204) | `undo_expired`, `consent_required`, `forbidden` |
| PUT `/records/{id}/photos/{photoId}` | autor do registro ou responsável | multipart `file`, `createdAt` | 201 `Photo`; 200 se repetida | `photos_consent_required`, `photo_too_large`, `photo_type`, `photo_limit` |
| GET `/photos/{photoId}` | C3.9 | | arquivo | 403 `forbidden` |
| DELETE `/photos/{photoId}` | quem enviou em 24 h, ou responsável | | 204 | `correction_window_closed` |
| POST `/sync/outbox` | por item | `{ sentAt, items: OutboxItem[] }` (máx. 100) | `{ results: [{ id, outcome, flags?, code?, message? }] }` | |
| GET `/sync/changes?patientId=&cursor=` | ver | | `{ cursor, accessRemoved, records, photos, ... }` | |

`RecordDraft`: `id`, `taskId?`, `status`, `reason?`, `at`, `createdAt`, `note?`, `planVersion?`, `data`, `overLimitReason?`, `confirmDuplicate?`, `confirmMedication?`. Todo POST de registro envia o cabeçalho `X-Device-Time` (hora do aparelho no envio); no `/sync/outbox` é o `sentAt`.

`Task`: `id`, `kind`, `recordType`, `title`, `note?`, `time`, `windowEnd?`, `lateToleranceMinutes`, `professionalOnly`, `planVersion`, `status`, `late`, `record?`, `otherRecords`, `asNeeded?: { takenLast24h, maxPerDay, minIntervalHours, availableFrom? }`.

`CareRecord` (resposta): como na spec 01, sem `sync` e `rejection` (são do aparelho). `by = { name, via }`; `corrections` (`{ name, at, reason, before }`) vem de `RecordEdit`; traz também `version`, que o PUT devolve.

`dose_already_recorded` é 409 e devolve em `current` o registro existente. `medication_to_confirm` é 409: o remédio fora do plano parece um do plano ou está nas alergias, ou a dose é do plano e um parecido foi dado por fora há pouco; `confirmMedication` confirma.

## 4. Regras

### Identidade da dose e geração (2.2)
1. Nada de tarefa gravada: calcula-se de versões do plano e registros (arquitetura, seção 5).
2. `taskId` é `{planItemId}|{AAAA-MM-DD}|{HH:mm}`; em "se necessário", `{planItemId}|{AAAA-MM-DD}`. O aparelho offline monta o mesmo texto. O servidor o decompõe e confere se o item é do paciente.
3. Para cada horário vale a versão do item vigente no instante previsto (C2.3, C2.4). Suspenso ou excluído não gera ocorrência a partir da vigência.
4. Registro ativo cujo horário saiu do plano continua na lista do dia, montado pela cópia gravada nele (C2.4).
5. Dias: `every_day`, `weekdays` (0 = domingo) e `every_n_days` (conta de `from`). `duration.period` para depois de `until`, inclusive o dia.
6. Intervalo (C2.5): ocorrências em `âncora + k × X horas`, atravessando a meia-noite; cada uma pertence à data local em que cai. Âncora: `startsAt` no dia `AnchorDate` da versão (`02-plano.md`, R14). As X horas são contadas no relógio local do paciente: o `HH:mm` do `taskId` fica estável e igual offline, e na troca de horário de verão o espaço real muda 1 h (decisão a confirmar com o usuário).
7. Fuso do paciente. Hora local inexistente (horário de verão) avança para a primeira válida; hora repetida usa a primeira.
8. Atraso calculado por instantes, nunca por minutos do dia: `late = sem registro e agora > fim previsto + tolerância`. Fim previsto é o fim da janela (que pode cair no dia seguinte). Tolerância vem da versão do plano, padrão 60 min para medicação e 30 min para o resto (C3.3).
9. "Feita com atraso" não é estado: o front compara `record.at` com o fim previsto mais a tolerância.
10. Ordem: por instante previsto; "se necessário" no fim.
11. "Se necessário" (C2.8): contam os registros ativos `done` ou `partial` do item. O limite é passado quando alguma janela de 24 h que contém a nova dose chega a mais que o máximo, mesmo que ela seja lançada depois de outra mais recente; a correção que muda o `at` ou passa a contar reavalia e marca `overLimit` sem pedir justificativa. `takenLast24h` conta as 24 h anteriores a agora; `availableFrom = último At + intervalo mínimo`.
12. Faixas de sinais vitais: críticas vêm da rotina de sinais do plano, com o padrão da spec 03 quando ausentes; normais são constantes (os valores de `VITALS_RANGES`). Ver dúvida 6.

### Registro (2.3)
13. Os três papéis registram a qualquer hora (C3.4). `OffShift` = autor sem turno neste paciente no instante `At`, comparado por minuto (a tela grava a hora sem segundos); o resumo da passagem também, sem repetir o que o turno anterior já resumiu. `ByFamily` = o único papel do autor é `family`.
13a. Remédio fora do plano (28/12/2026): `medication` sem `taskId` exige `data.name` (até 100), que vira o `Title`. Se o nome parece o de um remédio ativo no plano (a primeira palavra de um está no outro), ou é das alergias, o POST direto pede confirmação (`medication_to_confirm`); a fila grava sempre. No sentido contrário, a dose do plano pede a mesma confirmação quando um parecido foi registrado por fora nas 24 horas antes ou depois; pelo assistente ela grava, e o cartão manda conferir. Corrigir "não feito" para "feito" não pergunta. O responsável é avisado ("Remédio fora do plano", "Remédio parecido com um do plano, registrado por fora" ou "Dado um remédio das alergias"). A correção não pede confirmação: se mudar o nome ou se foi dado, avisa de novo.
14. Sem consentimento ativo, 409 `consent_required` (C1.5).
15. `reason` obrigatório em `partial`, `notDone` e `notObserved` (C3.2). Em `done`, é opcional: o motivo do atraso.
16. `At > CreatedAt` é `future_time` (C3.5).
17. `CreatedAt - At > 24 h` só para o responsável, senão `retroactive_limit` (C3.6). Conta a hora do lançamento, não a do envio.
18. "Registrado depois" é derivado: `CreatedAt - At > 2 min` (valor do front).
19. Uma dose, um registro ativo (C3.10). Ver a tabela da regra 32 para o segundo.
20. "Se necessário" no máximo de doses: sem `overLimitReason`, 409 `as_needed_limit`; com ele, grava com a marca `overLimit` e avisa o responsável (C2.8). Antes do intervalo mínimo, grava sem marca: o aviso é da tela (C14.7). A contagem não corre em paralelo porque toda escrita de registro trava o paciente.
21. Correção (C3.7): autor até 24 h do `CreatedAt` original, medidas pelo `createdAt` enviado na correção; depois, ou de outra pessoa, só o responsável. Motivo obrigatório, `Before` guardado, a resposta mostra "corrigido". `AuditEntry` na mesma transação. A correção repete a regra 17 para o novo `at`. Item, data, hora prevista e tipo não mudam. A regra 17 só é conferida quando a correção muda o `at`.
22. Desfazer (C3.8): `DeletedAt`. Prazo provisório de 24 h, como a correção (dúvida 3). Se o desfeito era o registro principal e há duplicado, o duplicado mais antigo vira principal e a marca sai quando sobrar um.
23. Avisos, via `Notifier`, dentro da transação, com a hora do fato (seção 6 do contrato): medicação `notDone` ao responsável; `incident` ao responsável e à família; `possibleDoubleDose`, registros diferentes da mesma dose, `overLimit` e `planChanged` (2.4) ao responsável.
24. Registro de dose, com qualquer situação, resolve os avisos de lembrete e atraso daquela dose (4.1).
25. Texto de `reason`, `note` e `data` nunca vai para log, erro ou push.

### Offline (2.4)
26. Idempotência: mesmo `id`, mesmo autor e paciente devolve o existente (200, `duplicate`) sem repetir aviso, se o conteúdo for o mesmo; com outro conteúdo, 409 `conflict` com o gravado (ver "Faltas da API fechadas depois da 7.2"; o `at` é comparado até o microssegundo, que é o que o banco guarda). `id` de outro autor ou paciente é `id_in_use`, sem revelar dado (C10.1).
27. Três horários (C10.3): `At`, `CreatedAt`, `ReceivedAt`.
28. `checkTime`: marcar quando `|X-Device-Time - agora do servidor| > 5 min`, ou `CreatedAt > ReceivedAt + 5 min`. Comparar `CreatedAt` antigo com o recebimento não serve: a fila envelhece sem o relógio estar errado. Com `checkTime`, o registro é aceito (C10.3).
29. `planChanged` (C10.5): o registro tem `PlanItemId` e existe versão desse item posterior a `PlanVersion`, vigente quando o registro chega (`ReceivedAt`; antes, em `At`, o que deixava sem marca a dose dada offline antes de uma mudança que o aparelho não viu), que mudou ou suspendeu (ou o item foi excluído). Mudança em outro item não marca. Só se compara quando `planVersion` veio; reativação posterior também marca. Vale no POST direto e na fila, só no lançamento (não na correção). Por isso é aceito o horário (ou o "se necessário") de qualquer versão do item, mesmo suspensa, excluída ou substituída.
30. `/sync/outbox` processa na ordem recebida (a de criação), uma transação por item. `outcome`: `accepted`, `duplicate`, `flagged`, `rejected` com `code` e `message`; no `conflict` vem também `current`, o que está gravado, como na rota direta. Item com `dependsOn` rejeitado nesta chamada também é `rejected` (`dependency_rejected`). Cada `kind` chama a classe de regras do módulo dono; nesta tarefa só `record` (`create`, `update`, `delete`). `shift`, `handoff` e `supply` entram em 3.1, 3.3 e 8.1; até lá, `unsupported_kind`. Emergência não passa pela caixa de saída: o app a envia antes da fila, por POST direto (`07-emergencia.md`). `assistant_message` nunca é aceito aqui. Em `record`, `payload` é o DTO da rota com `id` = id do registro (`create`: `RecordDraft`; `update`: `RecordChange` + `id`; `delete`: `{ id, createdAt }`). Reenvio pela fila de correção já feita (mesmo autor e `createdAt`) ou de desfazer já feito é `duplicate`.
31. Recusa não grava nada; o item fica na fila do aparelho (C10.6).
32. Dose dupla. A origem é o endpoint, não um campo do cliente:

| Segundo registro ativo da mesma dose | Resultado |
|---|---|
| POST direto, sem `confirmDuplicate` | 409 `dose_already_recorded` com o existente; a tela mostra e oferece corrigir ou "registrar mesmo assim" |
| POST direto, com `confirmDuplicate` | grava com `IsDuplicate`, marca os dois, avisa |
| `/sync/outbox` | sempre grava (C10.4), marca os dois, avisa; `outcome = flagged` |

Com o paciente travado, o servidor procura o registro ativo da dose antes de gravar; o índice único é a garantia final. A marca `possibleDoubleDose` vale para medicação com duas doses tomadas (`done` ou `partial`) e é revista quando um deles muda ou sai; tomada com não tomada só avisa "Registros diferentes da mesma dose: confira".
33. `Task.status` com duplicados: o do registro principal; se algum for `done`, `done`. Os demais vão em `otherRecords`.
34. "Se necessário" acima do limite vindo da fila: grava com `overLimit` mesmo sem justificativa, e avisa (C10.4).
35. Acesso removido (C10.7): item com `CreatedAt < Membership.RemovedAt` é aceito; depois disso, `forbidden`. `PatientAccess` precisa de uma checagem "era membro em".
36. `/sync/changes`: registros e fotos alterados desde o cursor, com os excluídos (`deletedAt`). Primeira chamada: hoje e os 7 dias anteriores. O cursor é a hora do servidor menos 1 min de folga; o aparelho funde por `id`. A 2.4 devolve `{ cursor, accessRemoved, records, plan? }`, com o plano inteiro (contatos dentro) a cada chamada; as fotos entram na 2.5; turnos (3.1, 3.2), passagem (3.3), ficha de emergência (4.3) e Reposição (8.1) entram com as suas tarefas (contrato 10). Membro removido recebe `accessRemoved: true` e listas vazias (dúvida 8).

### Fotos (2.5)
37. Só com consentimento de fotos, senão `photos_consent_required`. Desmarcar Fotos apaga as fotos (spec 09; revogar o consentimento inteiro não apaga): expor `PhotoRules.DeleteAll(patientId)` para `Patients`.
38. Ver (C3.9): quem está no cuidado, todas; quem saiu, só as que enviou. Vale no download e nas listagens. Download sempre passa por `PatientAccess`; sem URL pública.
39. A foto sobe depois do registro (spec 15). Limites: até 4 por registro, 10 MB, JPEG, PNG ou WebP, conferidos pelo conteúdo do arquivo; remover os metadados EXIF.
40. Foto de registro desfeito não é servida. Apagar o paciente apaga os arquivos (C9.5).
41. `Photo` (resposta): `id`, `recordId`, `contentType`, `sizeBytes`, `createdAt`, `deletedAt?`; o `CareRecord` traz `photoIds`. A exportação de dados leva os dados das fotos, sem os arquivos.
42. O prazo de 24 h para quem enviou apagar conta do recebimento no servidor; apagar não exige consentimento ativo.
43. Dos metadados fica só a orientação do JPEG, sem a qual a foto do celular aparece deitada.

## 5. Front e endpoints

| Função (`records.ts`) | Endpoint |
|---|---|
| `getTasks` | GET `/tasks` |
| `getExtraRecords` | GET `/records?date=&scope=extra` |
| `saveRecord(patientId, draft, offShift)` | POST `/records`; `offShift` sai da assinatura |
| `updateRecord` (spec 01: `correctRecord`) | PUT `/records/{id}`, com motivo e `version` |
| `undoRecord` | POST `/records/{id}/undo`; passa a precisar do `patientId` |
| `getVitalsRanges` | GET `/vitals-ranges` |
| (não existe) | fotos e `/sync/*` |
| `TOLERANCE_MINUTES` | substituída por `task.lateToleranceMinutes` |

Ajustes da fase 7: `skipped` vira `status` + `reason`; `TaskStatus` `late` e `doneLate` viram `status` + `late`; `takenInDay` e `availableAt` viram `takenLast24h` e `availableFrom`; `overLimit.reason` vira `overLimitReason`; `edits` vira `corrections`; o front passa a gerar `id` e `createdAt`. Na tarefa "se necessário", `time` é opcional. Nas faixas de sinais, o lado sem limite vem `null` (o front hoje leria como 0) e a temperatura vem sem `critical` (o front faz `range.critical[0]`). O limite de pressão é inclusivo (≥ 180/110): o front usa `>` e precisa de `>=`.

## 6. Tarefas

### 2.2 Geração das tarefas do dia
Construir: gerador puro (versões + registros + data + fuso + agora, sem banco), GET `/tasks` e `/vitals-ranges`, entidade e migração de `CareRecord` (a leitura precisa dela).

Pronto quando: para um plano com horários fixos, intervalo de 8 h iniciando às 22:00, janela 23:00 a 00:30, dias da semana, período e "se necessário", a lista de três dias seguidos bate com a esperada, com relógio e fuso controlados.

Testes: `C2_4_Mudanca_vale_so_para_pendentes`; `C2_4_Registro_de_horario_removido_continua`; `C2_5_Intervalo_atravessa_meia_noite`; `C2_8_Se_necessario_conta_24h_corridas`; `C3_1_Atrasada_e_calculada`; `C3_3_Tolerancia_do_plano`; janela que cruza a meia-noite; paciente em fuso diferente do servidor; item suspenso; membro de outro paciente recebe 404.

### 2.3 Registros
Construir: POST, PUT, undo, GET de avulsos e por id, `RecordEdit`, marcas, auditoria, chamadas a `Notifier` e `ShiftRules`.

Pronto quando: os três papéis registram os quatro estados, corrigem dentro das regras, e cada recusa devolve o `code` da tabela.

Testes: `C1_5_Sem_consentimento_nao_grava`; `C2_8_Limite_exige_justificativa`; `C3_2_Motivo_obrigatorio`; `C3_4_Familiar_registra_e_leva_marca`; `C3_5_Hora_futura_recusada`; `C3_6_Retroativo_acima_de_24h_so_responsavel`; `C3_6_Conta_o_lancamento_e_nao_o_envio`; `C3_7_Autor_corrige_ate_24h`; `C3_7_Correcao_guarda_o_anterior`; `C3_8_Desfazer_e_logico`; `C3_10_Segundo_registro_online_devolve_409`; duas requisições simultâneas da mesma dose.

### 2.4 Offline no servidor
Construir: regras 26 a 36, `/sync/outbox`, `/sync/changes`.

Pronto quando: a mesma fila enviada duas vezes deixa o banco igual; dois autores na mesma dose pela fila geram dois registros marcados e uma chamada de aviso.

Testes: `C10_1_Reenvio_nao_duplica`; `C10_2_Fila_respeita_a_ordem`; `C10_3_Guarda_tres_horas`; `C10_3_Relogio_divergente_marca_conferir_hora`; `C10_3_Fila_antiga_com_relogio_certo_nao_marca`; `C10_4_Dose_dupla_mantem_os_dois`; `C10_4_Se_necessario_acima_do_limite_entra_marcado`; `C10_5_Remedio_mudado_marca_para_conferir`; `C10_6_Recusado_devolve_motivo_e_dependente_retido`; `C10_7_Anterior_a_remocao_e_aceito`; `C1_7_Removido_nao_le`.

### 2.5 Fotos
Construir: `IFileStore` com disco local, `Photo`, três rotas, `DeleteAll`.

Pronto quando: enviar, baixar e apagar funcionam, e um familiar não baixa a foto de um cuidador.

Testes: `C1_6_Sem_consentimento_de_fotos_nao_entra`; `C3_9_Familiar_ve_so_as_suas`; `C3_9_Cuidador_ve_todas`; reenvio da mesma foto; arquivo que não é imagem; acima do tamanho; não membro recebe 404.

## 7. Dúvidas

1. **Decidido:** a data-âncora fica em `PlanItemVersion.AnchorDate` (`02-plano.md`, R14).
2. **Dose dupla: a que se aplica.** C10.4 não diz o que acontece com rotina (dois banhos) nem com `notDone` de um e `done` de outro. *Recomendo:* guardar sempre os dois; marcar e avisar "dose dupla" só em medicação com ambos `done` ou `partial`; no caso contrário, marcar para conferir sem dizer que houve dose dupla. Até decidir, seguir o texto: marca em qualquer par de medicação.
3. **Prazo do desfazer** no servidor (spec 01, pergunta 2; a tela mostra 8 s). *Recomendo:* 24 h, igual à correção.
4. **Recusa do segundo registro online** (409) não está no contrato, que só descreve o offline; a spec 01 diz "ficam os dois". *Recomendo:* a regra 32, que não descarta nada e evita duplicar por tela desatualizada.
5. **Os prazos confiam no relógio do aparelho** (C3.6): atrasá-lo abre o retroativo. *Recomendo:* manter e, com `checkTime`, o responsável confere.
6. **Faixas de sinais:** `recordsSeed.ts` tem crítica para diastólica e temperatura; a spec 03 não dá padrão de temperatura, e o front dos limites usa 180/110. *Recomendo:* padrão da spec 03; sem padrão para temperatura, sem faixa crítica.
7. **Sinal crítico:** quem dispara a emergência? A spec 01 põe a confirmação na tela. *Recomendo:* o aparelho dispara (4.3); o registro não dispara sozinho no servidor.
8. **Decidido:** a exceção de ex-membro da regra 36 está em `00-arquitetura.md`, seção 3.
9. **Consentimento revogado** com fila pendente: o registro é anterior à revogação. *Recomendo:* recusar (C1.5); fica na fila.
10. **Tipos sem formato:** `hygiene`, `hydration`, `repositioning`, `diaper`, `walk`, `other` não têm `data` no front, e "observação solta" não tem tipo; `visit` sobrou das consultas. *Recomendo:* `data` só com `type` (texto em `note`); observação solta é `other`; recusar `visit`.
11. **Refeição pela metade** vira `partial` sozinha? (spec 01, pergunta 1). *Recomendo:* não; a pessoa escolhe.
12. **Decidido:** contador por paciente (`Patient.PlanVersion`), gravado em cada `PlanItemVersion`.
13. **Foto:** quantidade e tamanho (spec 01, pergunta 3): a regra 39 é provisória. **`GET /app/version`** (spec 15) fica para a 7.4.

## Faltas da API fechadas depois da 7.2, como ficou

- **Mesmo id, outro conteúdo.** `POST .../records` com o id de um registro que a pessoa já gravou só é reenvio se o conteúdo for o mesmo: `taskId`, `status`, `at`, `data`, `reason`, `note` e, quando o gravado tem justificativa, `overLimitReason`. `createdAt`, `planVersion` e `confirmDuplicate` não contam. Diferente, responde 409 `conflict` com `current` (o registro gravado) e nada muda. Igual, segue devolvendo o existente com 200.
- A comparação é com o que o registro dizia **ao nascer** (o "antes" da primeira correção, se houver; `RecordResend.Matches`): a fila reenvia o lançamento junto com a correção e o desfazer que vieram depois dele, e isso continua `duplicate`.
- **Registro desfeito.** Pela rota direta, reenviar o id de um registro já desfeito dá 409 `conflict` com `current` (que traz `deletedAt`). Pela fila (`/sync/outbox`) o lançamento de um registro desfeito com o mesmo conteúdo segue `duplicate`, porque o desfazer está na mesma fila; com outro conteúdo, o item é `rejected` com `conflict`.
- O assistente (`record_care`) não passa por essa conferência: a repetição dele é resolvida antes, pelo id da ação (`AgentWrites`).

## 8. Anotado para depois

- Corpo acima do limite: o servidor responde 413 `photo_too_large` e pode fechar a conexão antes de o aparelho terminar de enviar; o app deve conferir o tamanho antes.
- Foto enviada ou apagada não muda `version` nem `updatedAt` do registro: o aparelho a recebe pela lista `photos` de `/sync/changes`.
- Arquivo sem linha (commit que falhou sem reenvio) só sai no expurgo do paciente.
- Linha de foto ativa sem arquivo (commit que falha depois de apagar o arquivo) faz o download dar 500 até repetirem a exclusão.
- Ex-membro não envia foto de registro lançado antes da remoção (a rota dá 404): a exceção de ex-membro vale só para a fila e emergências, como diz a arquitetura. A foto pendente fica no aparelho.
- Faixas para valores absurdos em `data` (ex.: sono negativo) não estão definidas.
- `checkTime` é marcado só no lançamento; correção e desfazer com relógio errado não marcam.
- A fila não confere `appVersion` (426 `app_outdated`): entra na 7.4.
- A fila aceita `create` de ex-membro com data recuada sem prazo (confiança no relógio): decidir um prazo após a remoção.
- `createdAt` recuado estica as 24 h do autor na correção e no desfazer sem deixar marca (`checkTime` não é marcado nesses dois).
- `/sync/changes` devolve o plano inteiro a cada chamada; otimizar por `PlanVersion` se pesar.
- Item que já foi "se necessário" e hoje tem horário ainda aceita dose sem hora (fora do índice único; sem `planVersion`, sem marca).
