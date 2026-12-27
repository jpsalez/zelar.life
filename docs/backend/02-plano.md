# 02 — Plano de cuidados (tarefa 2.1)

Nomes e padrões: `00-arquitetura.md`. Regras: `../contrato-de-regras.md` (citado como Cx.y).

## 1. Escopo

- **Contrato:** seção 2; C3.3 (tolerância); C6 ("Mudança de medicação"); C8 nível 3; C10.5 (versão do plano); C14.6 (profissional habilitado).
- **Spec:** `../specs/03-plano-de-cuidados.md`; contatos também na `09` (editados na Ficha).
- **Front:** `frontend/src/api/plan.ts`.
- **Módulo:** `Plan`.
- **Depende de:** 0.3 e 1.1 a 1.3 (conta, paciente, `PatientAccess`, consentimento, auditoria).
- **Fica para depois:** tarefas do dia (2.2); versão do plano no registro offline (2.4); "Sugerir ao responsável" e avisos (4.1); "Está acabando" (8.1); "Vi a mudança" (3.3, `05-passagem.md`); proposta pela IA (5.4); foto da receita (5.6).

## 2. Entidades

`Id` é Guid v7; `?` marca nulo permitido.

| Entidade | Campos | Índices e restrições |
|---|---|---|
| `PlanItem` | `PatientId`; `Kind` (`medication`, `routine`); `CreatedAt`, `CreatedByUserId`; `DeletedAt?`; `xmin` | índice `PatientId` |
| `PlanItemVersion` | `PlanItemId`; `PlanVersion` int (o valor do contador do paciente nesta mudança); `EffectiveFrom`; `AnchorDate?` date (só em "a cada X horas", R14); `AuthorUserId`; `CreatedAt`; `Action` (`created`, `changed`, `suspended`, `reactivated`, `deleted`); `Status` (`active`, `suspended`); `SuspendedReason?`; `Data` jsonb; `SupersededAt?` | índice (`PlanItemId`, `EffectiveFrom`) |
| `Patient.PlanVersion` | contador por paciente, em `Patient` (módulo `Patients`): sobe 1 a cada mudança de medicação ou rotina | |
| `CareNote` | `PatientId`; `Kind` (`restriction`, `protocol`); `Title` (até 120); `Text` (até 2000); versão (`xmin`) | índice `PatientId` |
| `Contact` | `PatientId`; `Kind` (`family`, `doctor`, `emergency`, `health_plan`, `pharmacy`); `Name`; `Phone`; `Note?`; `xmin` | índice `PatientId` |

Os valores `health_plan`, `as_needed`, `every_day`, `before_meal` e afins mantêm o `_` dos tipos do front.

`Data` guarda o item completo daquela versão (nunca um diff), com os tipos de `plan.ts`:

- **medication:** `name`, `strength`, `form`, `amount`, `route`, `schedule`, `days`, `condition`, `duration`, `lateToleranceMinutes`, `prescribedBy?`, `notes?`.
- **routine:** `type`, `name`, `timing`, `recurrence`, `instructions?`, `lateToleranceMinutes`, `vitals?` (`measure`, `critical`).

`Schedule`, `Days` e `timing` são uniões com discriminador `kind`. Horas são `HH:mm` locais, datas `AAAA-MM-DD` (arquitetura 4).

## 3. Endpoints

Base `/api/v1/patients/{patientId}`. `membro` = `View`; `resp.` = `Edit`. Além dos erros padrão, toda escrita pode dar `consent_required` (D1). `{kind}` é `medications` ou `routines`.

| Método e rota | Permissão | Corpo | Resposta | Erros próprios |
|---|---|---|---|---|
| GET `/plan` | membro | | `CarePlan` | |
| GET `/plan/history` | resp. | `?cursor` | `HistoryEntry[]`, mais novo primeiro | |
| POST `/plan/{kind}` | resp. | `{input, effectiveFrom, confirmAllergy?}` | 201 item | `allergy_match` |
| PUT `/plan/{kind}/{id}` | resp. | `{input, effectiveFrom, version, confirmAllergy?}` | item | `allergy_match`, `conflict` |
| POST `/plan/{kind}/{id}/suspend` | resp. | `{reason, effectiveFrom, version}` | item | `already_suspended`, `conflict` |
| POST `/plan/{kind}/{id}/reactivate` | resp. | `{effectiveFrom, version}` | item | `not_suspended`, `conflict` |
| DELETE `/plan/{kind}/{id}` | resp. | `?version` | 204 | `delete_window_expired`, `conflict` |
| POST `/plan/care-notes` | resp. | `{id?, kind, title, text}` | 201 `{id, kind, title, text, version}` | `consent_required` |
| PUT `/plan/care-notes/{id}` | resp. | `{kind, title, text, version}` | o mesmo | `conflict`, `consent_required` |
| DELETE `/plan/care-notes/{id}` | resp. | `?version` | 204 | `conflict`, `consent_required` |
| POST `/contacts` | resp. | `{kind, name, phone, note?}` | 201 `Contact` | |
| PUT `/contacts/{id}` | resp. | os mesmos e `version` | `Contact` | `conflict` |
| DELETE `/contacts/{id}` | resp. | `?version` | 204 | `conflict` |

Respostas:

- `CarePlan` = `{planVersion, medications, routines, notes, contacts}`.
- Item = campos de `Data` mais `id`, `status`, `suspendedReason?`, `createdAt`, `effectiveFrom`, `version`, `upcoming?` (a próxima versão ainda não vigente). A 3.3 acrescenta `unseenChangeId?` nas medicações, para o cuidador.
- `HistoryEntry` = `{id, at, effectiveFrom, by, what, before?, after?, reason?}`, com textos em pt-BR montados no servidor. `before` e `after` trazem também os campos fora do padrão (via, período, tolerância, prescritor, observação, instruções, limites) e, se o nome, a dose ou o tipo mudou, começam por ele.

`allergy_match` é 409 com `allergy` (o nome que bateu). Não grava; o front pergunta e reenvia com `confirmAllergy: true`.

## 4. Regras

**Autoria e vigência**
- R1 (C2.1): o plano gravado é a única origem de tarefas, lembretes, atrasos e respostas.
- R2 (C2.2): só `Edit` altera medicação, rotina e contato. Demais só leem; o Histórico é do responsável (spec 03).
- R3 (C2.3): cada mudança cria uma `PlanItemVersion` com vigência, autor e conteúdo completo; "antes" é a versão anterior. Versões não são editadas nem apagadas; só recebem `SupersededAt`.
- R4 (C2.3): `effectiveFrom` ausente vale agora; mais de 5 min no passado é `validation`. O front oferece "Agora" e "Amanhã" (00:00 no fuso do paciente, calculado com o `TimeZone` dele).
- R5 (D2): nova versão marca `SupersededAt` nas versões ainda não vigentes com `EffectiveFrom` igual ou posterior ao seu.
- R6 (C2.4): a mudança afeta só tarefas pendentes a partir da vigência. A versão vigente num instante é a não substituída com o maior `EffectiveFrom` até ele (desempate por `PlanVersion`). Expor isso numa função do módulo, usada pela 2.2.
- R7 (C10.5): `PlanVersion` sobe na mesma transação. Contatos não a alteram.
- R8 (arquitetura 4): mudança e `AuditEntry` na mesma transação. Contatos só têm auditoria, sem vigência nem Histórico.

**Validações** (as mesmas de `medicationDraft.ts` e `routineDraft.ts`)
- R9: nome obrigatório; `amount` > 0; horários fixos: ao menos um, sem repetir; `interval`: `everyHours` de 1 a 24 e `startsAt`; `duration.period` exige `until`.
- R10 (C2.8): `as_needed` exige `reason`, `minIntervalHours` > 0 e até 168 (uma semana; sem teto a conta de datas das tarefas estoura) e `maxPerDay` >= 1; `days` não se aplica. O limite (24 h corridas) é cobrado no registro (2.3).
- R11: `weekdays` com ao menos um dia de 0 a 6; `every_n_days` com `every` >= 2 e `from`.
- R12 (spec 03): janela com `to` < `from` termina no dia seguinte (23:00 a 00:30) e `from` igual a `to` é recusada; `vitals` obrigatório só no tipo `vitals`, com ao menos uma medida; pressão crítica exige `max` e `diastolic`. O servidor grava os limites recebidos; os padrões (180/110; glicemia 54 a 300; saturação 90) vêm do formulário.
- R13 (C3.3): `lateToleranceMinutes` >= 0; ausente, 60 para medicação e 30 para rotina.
- R14 (C2.5): o plano guarda `everyHours` e `startsAt`, e a versão guarda `AnchorDate`: a data local de `effectiveFrom` quando o item é criado ou quando `everyHours` ou `startsAt` mudam; nas demais versões é copiada da anterior. A expansão que atravessa a meia-noite é da 2.2.

**Situações**
- R15 (spec 03): suspender exige motivo; suspender e reativar são versões novas. Editar item suspenso o mantém suspenso.
- R16 (spec 03): excluir só até 24 h após `CreatedAt`; é lógico (`DeletedAt` e versão `deleted`), sai do plano e fica no Histórico.
- R17 (C2.9): ao criar ou mudar o nome de um remédio, comparar com `Patient.Allergies`, sem diferenciar caixa e acentos: o nome do remédio contém a alergia como palavra. Não reconhece classes. Avisa, não impede.
- R18 (C2.7, C14.6): `route: injectable` é aceito; o aviso "só profissional habilitado" é da interface e das tarefas. Rotina não tem essa marca.
- R19 (spec 03): doses a menos de 1 h não bloqueiam; o aviso é calculado no front.
- R20 (C2.6): a confirmação "Vi a mudança" (dado, rota e regra) está em `05-passagem.md`.
- R21 (C6): mudança de medicação avisa os cuidadores na hora; deixar uma chamada única no módulo, ligada ao `Notifier` na 4.1.
- R22 (C8): a IA usa as mesmas classes de regra, só propondo (nível 3).

## 5. Correspondência com o front

| Função de `plan.ts` | Endpoint |
|---|---|
| `getPlan` | GET `/plan` |
| `getPlanHistory` | GET `/plan/history` |
| `saveMedication` | POST ou PUT `/plan/medications` (PUT se há `id`) |
| `saveRoutine` | POST ou PUT `/plan/routines` |
| `suspendPlanItem` / `reactivatePlanItem` | POST suspend / reactivate |
| `deletePlanItem` | DELETE `/plan/{kind}/{id}` |
| `saveContact` / `deleteContact` | POST ou PUT / DELETE `/contacts` |
| `readPrescription` | tarefa 5.6 |
| `isMedication`, `planItemTitle`, `canDeletePlanItem`, `planItemRef`, `DEFAULT_LIMITS` | só no front |

`PlanItemRef.kind` (`medication`, `routine`) vira o trecho `medications` ou `routines` da rota.

Ajustes na fase 7: enviar `version`; tratar `allergy_match` (o front não tem o aviso hoje); calcular "Amanhã" no fuso do paciente; enviar a vigência ao reativar (hoje não envia); mostrar `upcoming`; "Vi a mudança" não tem função nem tela.

## 6. Tarefa 2.1: plano, contatos, vigência e histórico

**Construir**
1. Entidades e migração, inclusive o contador `Patient.PlanVersion` e a `AnchorDate`.
2. Regras do plano (validação, versão vigente, alergia, textos do Histórico equivalentes a `describeMedication` e `describeRoutine` de `utils/planText.ts`).
3. Endpoints da seção 3.
4. Acrescentar o plano e os contatos à exportação e ao expurgo (1.5); devolver as refeições na ficha (`01-acesso.md`, D7).

**Pronto quando**
- O responsável cria, edita, suspende, reativa e exclui medicação e rotina, e cada ação gera uma linha no Histórico com autor, vigência, antes e depois.
- Uma mudança com vigência amanhã não altera a versão vigente hoje e aparece em `upcoming`; com o relógio adiantado, passa a valer.
- `planVersion` sobe a cada mudança de medicação ou rotina.
- Editar um item "a cada X horas" sem mexer no horário mantém a `AnchorDate`.
- Cuidador e familiar leem plano e contatos e recebem 403 nas escritas e no Histórico. Exceção: a rotina de um dia só (`recurrence: {kind: "once", date}`, data de hoje em diante), que qualquer membro cria e quem criou muda ou apaga; ela não vira rotina nem o contrário, não avisa ninguém e sai do `GET plan` depois do dia. No `GET plan`, ela traz `canEdit`, e nunca define limites críticos de sinais.

**Testes obrigatórios**
- `C2_2_Cuidador_nao_altera`, `C2_2_Familiar_nao_altera`, não membro recebe 404.
- `C2_3_Historico_guarda_antes_e_depois`, `C2_4_Vigencia_futura`, R5.
- Ida e volta de cada variante de `Schedule`, `Days`, `timing` e `vitals` pelo jsonb.
- Cada validação de R9 a R13.
- `C2_9_Alergia_avisa_e_confirma`, inclusive com acento e caixa diferentes.
- Excluir antes e depois de 24 h; suspender duas vezes; versão antiga dá 409 com o estado atual.
- R14; sem consentimento (D1).

## 7. Dúvidas (com a opção recomendada)

- **D1. Plano sem consentimento ativo:** a arquitetura só bloqueia "escrita de registro"; C14.4 diz que o existente fica para leitura. *Recomendo:* bloquear medicação, rotina e cuidados; liberar contatos (emergência).
- **D2. Mudança "agora" com outra agendada:** contrato e spec silenciam. *Recomendo:* R5 (a mais nova vence), e o Histórico mostra as duas.
- **D3. Vigência no passado:** o front não permite; nada proíbe. *Recomendo:* recusar mais de 5 min no passado.
- **D4. O que a tela mostra com mudança agendada:** o mock mostra o valor novo na hora. *Recomendo:* o vigente, com `upcoming` indicado (a spec 15 pede os dois no aparelho).
- **D5. Cuidados (`notes`):** com escrita desde 27/12/2026 em `/plan/care-notes`, como os contatos, mas com consentimento. Não mudam a `planVersion`. O assistente os lê em `get_plan`. A alergia da ficha não vira `CareNote`.
- **D6. Rotina "a cada X horas":** spec 03 e planejamento preveem; `plan.ts` não tem. O C2.5 não diz se vale só para remédio. *Recomendo:* não construir na v1.
- **D7. Faixa normal dos sinais:** a spec 03 tem `normal` e `critical`; o front só `critical`. *Recomendo:* só `critical`.
- **D8. Excluir item com registros nas primeiras 24 h** (spec 03, pergunta 1): *Recomendo:* permitir, por ser exclusão lógica; os registros ficam.
- **D9. Decidido:** "Vi a mudança" é descrito e construído só em `05-passagem.md` (3.3).
- **D10. Nome de campo:** a spec chama de `version` a versão do plano; a arquitetura usa `version` para concorrência. *Recomendo:* `planVersion` no `CarePlan` e `version` no item.
- **D11. Alergia por nome:** só o nome comercial ou digitado é comparado; dipirona não acusa um nome de marca. É o que C2.9 pede; a tela não deve prometer mais.

## 8. Faltas da API fechadas depois da 7.2, como ficou

- `POST .../plan/medications`, `.../plan/routines` e `.../contacts` aceitam `id` opcional (regra em `00-arquitetura.md`, Identificadores). O reenvio do mesmo id por quem criou devolve o item ou o contato como está agora, com 201, sem nova versão do plano, aviso ou auditoria. O corpo do reenvio não é comparado com o gravado.
- O contato apagado e o item excluído continuam "criados" para o id: o reenvio tardio do contato apagado dá 409 `id_in_use`, e o do item excluído também (corrigido na 7.3: devolvia 201 com o item como ativo, e o formulário fechava como se tivesse criado). O turno cancelado reenviado volta com `status: "canceled"`, que o front trata.
