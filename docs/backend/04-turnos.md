# 04. Turnos e escala (tarefas 3.1, 3.2 e 3.4)

Nomes e padrões: `00-arquitetura.md`. Regras: `../contrato-de-regras.md` (C seção.item). A passagem (3.3) está em `05-passagem.md`.

## 1. Escopo

- **Módulo:** `Shifts`.
- **`CoverageWindow`:** entidade do módulo `Patients`, criada e editada na 1.2 (`01-acesso.md`); aqui só é lida.
- **Contrato:** C5 (menos 5.10), C6 (linhas de turno), C10 (turno offline), C14.1 e C14.5 (propostas).
- **Specs:** `04-escala.md`; fluxos B, C e D e `ShiftRequest` da `09-paciente-e-consentimento.md`.
- **Front:** `api/schedule.ts`.
- **Depende de:** 1.3 (papéis), 1.4 (membros; convite é de `Team`, não de `ShiftRequest`), 2.4 (`/sync/outbox`).
- **Completa:** `ShiftRules.IsOnShiftAsync(database, userId, patientId, at)`, usada por `Records`.
- **Fica para a 4.2:** envio dos avisos por horário. Aqui ficam as transições de estado no laço de `Jobs/` e as consultas que a 4.2 vai usar.

## 2. Entidades

### ShiftSeries
`Id`, `PatientId`, `CaregiverUserId`, `FirstDate` (date), `StartTime` (time local), `DurationMinutes` (1 a 1440), `Repeat` (jsonb, o tipo do front), `Until` (date?), `Note?`, `AgreementOnFile` (bool), `CreatedByUserId`, `CreatedAt`, `GeneratedThrough` (date: até onde os turnos já foram criados), `xmin`.

### Shift

| Campo | Tipo | Nota |
|---|---|---|
| `Id` | uuid | do aparelho quando iniciado fora da escala |
| `PatientId`, `UserId` | uuid | quem cuida |
| `SeriesId`, `LocalDate` | uuid?, date | `LocalDate` = dia do início (C5.4) |
| `PlannedStart`, `PlannedEnd` | timestamptz? | nulos fora da escala |
| `StartedAt`, `EndedAt` | timestamptz? | hora do fato |
| `StartCreatedAt`, `EndCreatedAt`, `StartReceivedAt`, `EndReceivedAt` | timestamptz? | C10.3 |
| `StartRequestId` | uuid? | id do pedido de início sobre turno escalado (idempotência) |
| `ConfirmedAt`, `CanceledAt` | timestamptz? | |
| `CancelReason` | text? | `removed`, `declined`, `memberLeft`, `replaced` |
| `Unscheduled`, `AutoClosed`, `CheckTime` | bool | |
| `AgreementOnFile` | bool | vale para turno solto |
| `Note` | text? | |
| `UpdatedAt` | timestamptz | cursor do `/sync/changes` |
| `xmin` | | `version` |

- Único `(SeriesId, LocalDate)`: inclusive cancelado, para o job não recriar.
- Único parcial `(UserId)` onde `StartedAt IS NOT NULL AND EndedAt IS NULL`: um turno por vez em todos os pacientes (C5.3).
- Índices `(PatientId, PlannedStart)`, `(UserId, PlannedStart)`.

`status` é calculado, nesta ordem: `canceled` (`CanceledAt`); `done` (`EndedAt`); `in_progress` (`StartedAt`); `not_started` (`PlannedStart + 30 min` passado); `awaiting_confirmation` (`ConfirmedAt` nulo); `scheduled`.

### ShiftRequest ("Me prontifico")
`Id`, `PatientId`, `UserId`, `Start`, `End`, `Status` (`pending`, `accepted`, `declined`, `canceled`, `expired`), `Note?`, `CreatedAt`, `ExpiresAt`, `DecidedByUserId?`, `DecidedAt?`, `ShiftId?`, `xmin`. Único parcial `(PatientId, UserId, Start, End)` onde `Status = pending`.

## 3. Endpoints

`P` = `/api/v1/patients/{patientId}`. "Cuidador" = tem o papel `caregiver`. 401, 404 e 400 valem em todas.

| Método e rota | Permissão | Corpo | Resposta | Erros (`code`) |
|---|---|---|---|---|
| GET `P/schedule?from=&to=` | responsável, familiar | | `{ shifts, gaps, coverage }` | `forbidden` |
| GET `/me/agenda?from=&to=` | o próprio | | `{ shifts: MyShift[], open: OpenShift[] }` | |
| GET `P/caregivers` | responsável | | `{ id, name }[]` | |
| POST `P/shifts/check?shiftId=&scope=` (os dois só na edição) | responsável | `ShiftInput` | `ShiftWarning[]` | `not_a_caregiver` |
| POST `P/shifts` | responsável | `ShiftInput` | 201 `Shift[]` (no horizonte) | `not_a_caregiver` |
| PUT `P/shifts/{id}?scope=` | responsável | `ShiftInput` + `version` | `Shift[]` | `shift_locked`, `not_a_caregiver`, `conflict` |
| DELETE `P/shifts/{id}?scope=` | responsável | | 204 | `shift_locked` |
| POST `P/shifts/{id}/confirm` | o escalado | | `Shift` | `shift_not_pending` |
| POST `P/shifts/{id}/decline?scope=` | o escalado | `{ note? }` | 204 | `shift_locked` |
| POST `P/shift-requests` | cuidador | `{ id, start, end }` | 201 `ShiftRequest`; 200 se repetido | `not_vacant`, `request_too_late` |
| GET `/me/shifts/active` | o próprio | | `Shift` com `patientId`, ou 204 | |
| GET `/me/requests` | o próprio | | `ShiftRequest[]` pendentes: os que fez e os que decide como responsável | |
| POST `P/shift-requests/{id}/answer` | responsável | `{ accept, note? }` | `ShiftRequest` | `request_closed`, `not_vacant`, `not_a_caregiver` |
| DELETE `P/shift-requests/{id}` | quem pediu | | 204 | `request_closed` |
| POST `P/shifts/start` | todos os papéis | `{ id, startedAt, createdAt }` | 201 `Shift`; 200 se repetido | `shift_already_active`, `consent_required` (dúvida 9), `future_time` |
| POST `P/shifts/{id}/end` (`id` do turno ou do início) | o dono; responsável | `{ endedAt, createdAt, handoff? }` | `Shift` (com a 3.3, `{ shift, handoff }`; ver `05-passagem.md`) | `shift_not_active`; com a 3.3, `reason_required`, `handoff_outdated` |
| GET `P/shifts/export?from=&to=` | responsável | | `text/csv` | |

`ShiftInput`: `caregiverId`, `start`, `end`, `repeat`, `until`, `note?`, `agreementOnFile?` (no PUT, também `version`). `Shift`: campos do front mais `startedAt`, `endedAt`, `autoClosed`, `unscheduled`, `note`, `agreementOnFile`, `version`; `caregiver = { id: userId, name: primeiro nome }`. `MyShift` acrescenta `patientName` (`patientId` todo `Shift` já tem). `ShiftRequest` na resposta: `id`, `patientId`, `patientName`, `status`, `from` (`{ id, name }`), `start`, `end`, `createdAt`, `expiresAt`, `note`. `OpenShift`: `patientId`, `patientName`, `start`, `end` e **nenhum nome de outra pessoa**. `from` entra e `to` não; intervalo máximo de 62 dias.

## 4. Regras

### Turno em andamento (3.1)
1. Os três papéis iniciam; não exige papel de cuidador (C5.1, C5.2).
2. Início escolhe o turno escalado da pessoa neste paciente com `PlannedStart - 30 min <= startedAt < PlannedEnd` (o de início mais próximo). Sem nenhum, cria com `Unscheduled` (C5.2). Iniciar um turno sem confirmação também o confirma.
3. Aviso ao responsável só quando é fora da escala e quem inicia tem papel de cuidador (C5.2).
4. Já em turno (em qualquer paciente): `shift_already_active` (C5.3), sem revelar dados de outro paciente além do nome que a própria pessoa já vê. A violação do índice único vira esse erro.
5. Idempotência pelo `id` do corpo: igual a `Shift.Id` (fora da escala) ou `StartRequestId`.
6. `startedAt > createdAt` é `future_time`. `CheckTime` como em `03-registros.md`, regra 28. Mais de 24 h entre o início e o lançamento, só o responsável (`retroactive_limit`, C3.6). Quem foi removido e envia um início antigo não esbarra no turno em andamento em outro paciente, porque o dele nasce encerrado (C10.7).
7. Fim: pelo dono; o responsável encerra o de outra pessoa (spec 06). `endedAt >= startedAt`; com `CheckTime`, o fim anterior ao início é aceito e `EndedAt` = `StartedAt` (C10.3). Início ou fim mais de 5 min à frente do servidor é aceito, marcado `CheckTime` e gravado como a hora do servidor, para ninguém ficar em turno até a data do aparelho. Repetir o fim com o mesmo `createdAt` devolve 200; outro fim depois do de uma pessoa é `shift_not_active`. A rota e a fila aceitam o `id` do turno ou o do início: quem iniciou sem internet um turno da escala não conhece o id dele. Quem foi removido não encerra o de outra pessoa. `handoff` é tratado pela 3.3.
8. Encerramento automático (C5.3), no job: com `PlannedEnd`, quando `agora >= PlannedEnd + 2 h`; sem ele, `StartedAt + 12 h`. Grava `AutoClosed`, `EndedAt` = instante do limite, ator `system`. O mesmo teto vale para o encerramento por perda de acesso (`EndedAt` = o menor entre a remoção e o limite, nunca antes do início), e chama a passagem por regra (3.3). Idempotente: só atinge `EndedAt IS NULL`.
9. Fim real que chega depois do automático (offline): vale a hora real em `EndedAt` até o limite da regra 8; acima dele, fica o limite (uma tela velha não cria um turno de dias). `AutoClosed` continua verdadeiro (spec 15, pergunta 1; C10).
10. `IsOnShift(user, patient, at)`: existe turno com `StartedAt <= at` e (`EndedAt` nulo ou `at <= EndedAt`).
11. No `/sync/outbox`, `kind = shift`: `create` = início (`{ id, startedAt, createdAt }`), `update` = fim (`{ id, endedAt, createdAt }`). Início recusado devolve o `code` e os itens dependentes ficam retidos. Início lançado antes da remoção do acesso é aceito e já nasce encerrado na hora da remoção (C10.7).

`/sync/changes` devolve `shifts`: sem cursor, os dos 7 dias anteriores aos 7 seguintes; com cursor, os alterados. Quem só é cuidador recebe apenas os próprios (C5.5).

### Escala (3.2)
12. Só o responsável cria, edita e cancela (C1.2). O escalado precisa estar no cuidado, senão `not_a_caregiver`.
13. Escala direta nasce sem confirmação (C5.6). Se o responsável escala a si mesmo, nasce confirmada.
14. Série é materializada até 90 dias à frente, ao salvar e uma vez por dia no job; a chave `(SeriesId, LocalDate)` torna a geração idempotente. GET não grava.
15. `repeat`: `daily`; `weekdays` (ao menos um dia); `rotation` (a cada `(hoursOn + hoursOff) / 24` dias, múltiplo inteiro, senão `validation`); `every_n_days`. O noturno pertence ao dia do início (C5.4); horários no fuso do paciente.
16. `scope=this`: altera ou cancela só aquele turno (na edição, sai da série). `scope=following`: corta a série (`Until` = véspera), cancela os futuros não iniciados e, na edição, cria nova série. Turno solto ignora o escopo. Editar ou cancelar turno iniciado ou passado é `shift_locked` (spec 04, pergunta 6).
17. Turnos sobrepostos de pessoas diferentes são permitidos (aviso `overlap`). Da mesma pessoa no mesmo paciente, `validation`.
18. "Não posso" cancela (`declined`), o horário volta a vago e o responsável é avisado (C5.6). `scope=following` vale para a série dali em diante. Pode ser usado antes ou depois de confirmar, enquanto não iniciado.
19. Vagos são calculados, por dia local: cobertura necessária menos turnos não cancelados (os sem confirmação contam como ocupando). Sem nenhuma `CoverageWindow` (`Patients`), a cobertura é o dia todo, como no front (C14.1); com `Patient.NoCoverage` ("sem cuidador fixo"), nenhuma, e não há vago. Pedido de "Me prontifico" pendente **não** cobre (C5.7). O relatório do cuidado (10), que olha o passado, desconta só o trabalhado.
20. Quem perde o acesso tem os turnos futuros não iniciados cancelados (`memberLeft`), as séries cortadas e os pedidos pendentes cancelados; o passado fica com o nome (C1.7). Se a pessoa perdeu o acesso (removida ou saiu), o turno em andamento é encerrado como no encerramento automático (regra 8). Expor `ShiftRules.RemoveCaregiver` para `Team`, que devolve os turnos que ficaram vagos.
21. Cuidador sem outro papel não lê `P/schedule` (C5.5). `/me/agenda` junta os pacientes dele: os próprios turnos, os vagos futuros e o resto do vago em andamento (início = agora, sem segundos).
22. "Me prontifico": o intervalo pedido precisa estar contido num vago futuro, ou num em andamento pedido há até 1 h, senão `not_vacant`. Pessoas diferentes podem pedir o mesmo vago.
23. Aprovar cria o `Shift` já confirmado, reconfere o vago na transação (trava por paciente, `pg_advisory_xact_lock`) e encerra como `declined` os outros pedidos que se sobrepõem, avisando quem pediu. Só o responsável.
24. `ExpiresAt = min(CreatedAt + 2 dias, Start - 6 h)` (C5.8). Se isso já passou na criação, `request_too_late` (dúvida 2), exceto no vago em andamento, que vale até `End` e não duplica o pedido pendente para o mesmo fim. O job marca `expired`; a resposta a um vencido é `request_closed`.
25. Avisos (C6), enviados pela 4.2: confirmação 24 h antes (cuidador) e 12 h antes (responsável); não iniciado 30 min depois; vago no resumo do dia, ou na hora se começar em menos de 24 h; pedido criado, aprovado ou recusado e "Não posso", na hora (estes já chamam `Notifier` aqui). O aviso de plantão escalado de uma série é um só: responder por ele confirma ou recusa todos os dias futuros ainda sem resposta, e "Não posso" por ali também encerra a geração da série (`06-avisos.md`). Os avisos de jornada (descanso, 12x36, 44 h) só saem para profissional.
26. Toda mudança de escala grava `AuditEntry`.

Detalhes fechados na 3.2:

- **Editar** é cancelar (`replaced`) o que o escopo alcança e criar de novo: os turnos mudam de `id` e voltam a pedir confirmação.
- **Travado** (`shift_locked`): iniciado ou com o fim previsto já passado. Um turno atrasado e ainda não iniciado pode mudar.
- **Passado:** não se cria turno cujo fim já passou.
- **Sobreposição** só é recusada no mesmo paciente. O job e a edição "este e os próximos" pulam o dia em que a pessoa já está escalada.
- **Dias cancelados:** editar "este e os próximos" não recria os dias já cancelados da série (apagados, "Não posso" ou editados com "só este"). Vale para a série editada: uma segunda edição, já sobre a nova, pode recriá-los.
- **Cancelados** não aparecem em `P/schedule` nem na agenda; chegam pelo `/sync/changes` para o aparelho apagar.
- **Vago:** o pedido pode atravessar a meia-noite. Aprovar e recusar repetidos devolvem 200.
- O job não grava `AuditEntry` para os turnos que a série ganha; a criação da série já está auditada.

### Jornada e exportação (3.4)
27. Avisos não impedem salvar (C5.9). Calculados sobre os turnos planejados da pessoa, incluindo os gerados pela entrada:
    - `short_rest`: menos de 11 h entre o fim de um turno e o começo do seguinte;
    - `rotation_without_agreement`: repetição `rotation` 12x36 sem `agreementOnFile` (C14.5);
    - `over_44h`: mais de 44 h na semana (segunda a domingo, dúvida 4);
    - `overlap`: outra pessoa no mesmo horário do paciente.
28. Descanso e 44 h somam os turnos da pessoa no paciente e nos outros em que **quem consulta é responsável** (dados que já vê); os de outras famílias ficam de fora, pois os códigos revelariam a agenda. Horas simultâneas contam uma vez. A resposta traz só o código, sem paciente, hora ou nome.
29. Para série, avaliar as próximas 8 semanas. Na edição, ignorar o que ela substitui: o turno de `shiftId` ou, com `scope=following`, ele e os seguintes não iniciados, sem avaliar os dias já cancelados, que a edição não recria.
30. Exportação (C5.11): turnos com `EndedAt` e início no período (máx. 366 dias; `to` não entra). Colunas: nome completo, data, início real, fim real, duração, início e fim previstos, fora da escala, encerrado pelo sistema. CSV com BOM, separador `;`, horas no fuso do paciente, primeira linha "Não é folha de ponto.". Texto que começa com `= + - @`, tabulação ou retorno é prefixado com apóstrofo.

Detalhes fechados na 3.4:

- **Só quem cuida do paciente** pode ser avaliado (`not_a_caregiver`): sem isso, os códigos revelariam a agenda de um estranho.
- **Só turnos planejados** (regra 27): os fora da escala não somam horas nem descanso. Turnos de série além do horizonte de 90 dias não entram na conta.
- **Aviso só do que a entrada cria:** horários já terminados não são avaliados, e um descanso curto entre turnos antigos não aparece.
- **12x36** é `rotation` com 12 h e 36 h. Ele passa de 44 h nas semanas de quatro plantões, então `over_44h` aparece mesmo com o acordo.

## 5. Front e endpoints

| Função | Endpoint |
|---|---|
| `getSchedule` | GET `P/schedule` |
| `getCaregivers` | GET `P/caregivers` |
| `setCaregiver` | não vira endpoint: `ShiftRules.RemoveCaregiver`, chamado por `Team` |
| `saveShift` | POST `P/shifts`, ou PUT `P/shifts/{id}?scope=` |
| `cancelShift` | DELETE `P/shifts/{id}?scope=`; no "Desfazer" do pedido, DELETE `P/shift-requests/{id}` |
| `volunteerForGap` | POST `P/shift-requests` |
| spec: `getMyAgenda`, `checkShift`, `confirmShift`, `declineShift`, `startShift`, `endShift`, `exportShifts`, `listRequests`, `answerRequest`, `cancelRequest`, `volunteerForShift` | as linhas correspondentes da seção 3; ações por turno passam a precisar do `patientId` |

Diferenças do simulado a ajustar na fase 7: id de turno deixa de ser `regra@data`; id de cuidador passa a ser `Guid`; `getSchedule` hoje mostra o pedido pendente como turno `awaiting_approval` (no servidor o vago continua vago e o pedido vem de `/me/requests`); `useShifts.ts` mantém o turno em memória e precisa do GET `/me/shifts/active` (3.1).

## 6. Tarefas

### 3.1 Iniciar e encerrar turno
Construir: `Shift`, start, end, GET `/me/shifts/active`, job de encerramento, `IsOnShift`, `kind = shift` no outbox. A passagem é uma chamada vazia até a 3.3.

Pronto quando: os três papéis iniciam e encerram, ninguém tem dois turnos, e o relógio falso mostra o encerramento automático.

Testes: `C5_1_Familiar_inicia_turno`; `C5_2_Ate_30_min_antes_usa_o_escalado`; `C5_2_Fora_da_escala_avisa_so_se_cuidador`; `C5_3_Um_turno_por_vez_entre_pacientes` (inclusive simultâneo); `C5_3_Encerra_2h_apos_o_previsto`; `C5_3_Sem_previsto_encerra_em_12h`; `C10_1_Reenvio_do_inicio_nao_duplica`; fim real após o automático; familiar não encerra o turno de outro; registro durante o turno perde a marca "fora do turno".

### 3.2 Escala
Construir: `ShiftSeries`, `ShiftRequest`, rotas de escala, agenda, pedidos, materialização, vencimento, `RemoveCaregiver`.

Pronto quando: criar série, editar "só este" e "este e os próximos", "Não posso", pedir, aprovar e vencer funcionam, e os vagos batem.

Testes: `C1_2_Cuidador_nao_edita_escala` e o mesmo para familiar; `C5_1_So_cuidador_e_escalado`; `C5_4_Noturno_pertence_ao_dia_do_inicio`; `C5_5_Cuidador_ve_vagos_sem_nomes`; `C5_6_Nao_posso_volta_a_vago`; `C5_7_Pedido_nao_cobre`; `C5_8_Vence_em_2_dias_ou_6h_antes`; duas aprovações simultâneas; job rodando duas vezes; turno cancelado não é recriado; remoção de cuidador deixa vagos.

### 3.4 Avisos de jornada e exportação
Construir: `shifts/check` (calculador puro) e `shifts/export`.

Pronto quando: cada um dos quatro avisos aparece no limite certo sem bloquear, e o CSV abre com os turnos realizados.

Testes: `C5_9_Descanso_10h59_avisa_11h_nao`; `C5_9_12x36_sem_acordo`; `C5_9_44h_nao_avisa_44h01_avisa`; `C5_9_Soma_outros_pacientes_sem_expor`; `C5_11_Exporta_so_realizados`; cuidador e familiar não exportam.

## 7. Dúvidas

1. **Decidido:** enumerações com os valores exatos do front, inclusive snake_case (`00-arquitetura.md`).
2. **Pedido com menos de 6 h para o início** já nasce vencido (C5.8). *Recomendo:* manter `request_too_late` (regra 24), que segue C5.8.
3. **Turno sem confirmação conta como coberto?** (spec 04, pergunta 2). *Recomendo:* sim, com a situação visível; o aviso de 12 h cobra o responsável.
4. **Semana das 44 h** e se soma entre pacientes: o contrato não diz. *Recomendo:* segunda a domingo, somando tudo.
5. **"Qualquer cuidador"** (`caregiverId: null`, spec 04) conflita com vago calculado. *Recomendo:* retirar a opção na v1 (`validation`); vago vem da cobertura. Com cobertura definida, um "Não posso" fora das janelas não vira vago: confirmar se é aceitável.
6. **Hora de fim no encerramento automático:** o limite (2 h depois) ou o fim previsto? Afeta a exportação. *Recomendo:* o limite, com a coluna "encerrado pelo sistema".
7. **Início offline com outro turno ativo:** a spec 04 manda ficar na fila com o motivo; a spec 15 (pergunta 2) sugere aceitar e marcar. *Recomendo:* recusar, pois C5.3 é regra.
8. **Quem exporta** (spec 04, pergunta 4): *Recomendo* só o responsável. As permissões "ver a escala completa" e "exportar turnos" estão em `00-arquitetura.md`.
9. **Iniciar turno sem consentimento:** C1.5 fala em registro. *Recomendo:* bloquear, como registro, e permitir sempre o encerramento.
10. **Quem tem cuidador e responsável ou familiar** vê as duas visões (spec 04, pergunta 1): a API já atende as duas; a escolha é da tela.

## Faltas da API fechadas depois da 7.2, como ficou

- **Id do aparelho.** `POST .../shifts` aceita `id` opcional: é o do turno ou, com repetição, o da série (regra em `00-arquitetura.md`, Identificadores). O reenvio devolve os turnos daquele id como estão agora, com 201, sem novo aviso. Na edição (`PUT`) o `id` do corpo é ignorado.
- **Série confirmada.** `ShiftSeries.ConfirmedAt` (migração `ApiGapsAfterIntegration`) é gravado quando o cuidador confirma a série, pela Caixa ou por `POST .../shifts/{id}/confirm` com `{"scope": "following"}` no corpo (`this` é o padrão; sem corpo vale `this`). `following` tem o efeito da ação da Caixa: confirma todos os plantões futuros da série ainda sem resposta. Os dias que o job gera depois nascem confirmados. Trocar o cuidador ou o horário dos seguintes já cria outra série, que nasce sem confirmação; não há o que apagar na antiga.
- `following` num turno já confirmado, sem nada da série esperando resposta, ainda grava a confirmação da série (uma vez): é o caso de quem confirmou os dias um a um. Repetir responde 200 com o turno.
- Na Caixa, o "Turno sem confirmação" de um dia de série oferece também `confirm_following`, com o mesmo efeito (06-avisos).

### Anotado para depois (destas faltas)

- Confirmar dia a dia todos os plantões de uma série, sem nunca pedir `following`, não a marca como confirmada: os dias gerados depois voltam a pedir confirmação.
- A resposta do turno não diz se a série está confirmada.
- Turno avulso não guarda quem o criou: o reenvio por id usa a auditoria da criação.

## Anotado para depois

- **Confiança no aparelho:** recuar também o `createdAt` contorna o limite de 24 h do início, como nos registros.
- **Jornada em outras famílias:** o aviso não soma o que o responsável não pode ver (regra 28).
- **12x36 com acordo e as 44 h:** os avisos são independentes (C5.9) e o acordo tira só o do 12x36. Ponto para o advogado (contrato 13).
- **Turno iniciado sem internet e enviado após a remoção:** se o turno da escala já foi cancelado pela remoção, entra como fora da escala.
- **Agenda:** um vago que já começou não aparece em `open`.
