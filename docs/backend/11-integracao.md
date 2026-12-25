# 11: integração e publicação (fase 7)

Nomes e padrões: `00-arquitetura.md`. Regras: `../contrato-de-regras.md`.

## 1. Escopo

- **Contrato:** 10, 11, 9.5 (backups), 1.7. **Spec:** 15; e as telas das specs 04, 05, 06, 07 e 09. Reposição (spec 13) é toda da 8.1 (`08-reposicao.md`).
- **Front:** todo `frontend/src/api/`.
- **Antes:** fases 1 a 6. Rotas, corpos e `code` estão nos módulos 01 a 10 e **valem eles**; aqui fica a ordem, o que é comum ao front, hospedagem e Android.
- **Cuidado do usuário:** o front é dele (`CLAUDE.md`). Tela nova segue a spec e a paleta, é combinada antes e passa pelo `code-quality`.

## 3. Endpoints próprios desta fase

| Método e rota | Permissão | Resposta | Tarefa |
|---|---|---|---|
| GET `/health` (fora de `/api/v1`) | anônimo | 200 se a API e o banco respondem, sem detalhe | 7.3 |
| GET `/api/v1/app/version` | anônimo | `{ version, minVersion, url, sha256, size, publishedAt }` | 7.4 |

## 4. Regras

### Cliente HTTP (`api/http.ts`, novo)

1. Um só ponto de `fetch`: base de `VITE_API_URL` (vazia no site: mesma origem; em desenvolvimento, proxy do Vite), JSON, `Authorization: Bearer`, `AbortSignal`.
2. Erro vira `ApiError extends Error { status, code, message, errors?, current? }`, com `message` do servidor em pt-BR.
3. Falha de rede (`TypeError` do `fetch`) vira `Error` com "Não foi possível concluir. Verifique a conexão e tente de novo.". Sem isso, `useAction` mostra o texto em inglês do navegador.
4. Downloads (`Blob`) e fotos passam pelo mesmo cliente; nunca URL com token.
5. Ids criados pelo cliente são Guid (arquitetura 4). `crypto.randomUUID` não existe em HTTP por IP de rede local: uma função `newId()` em `utils/`, usada por todos. O id da emergência hoje não é Guid (07).
6. `version` recebido volta em toda edição. Nunca calcular no front o que o servidor manda (`offShift`, `late`, `canClose`, permissões de ação).

### Autenticação (conforme 01)

7. `Session = { accessToken, user }`. Acesso de 15 min só na memória; renovação (30 dias, com rotação) num cookie `HttpOnly` no site e em armazenamento seguro no Android, que a recebe no corpo (01, R4a e R4b; "Endurecimento da sessão, como ficou"). No `localStorage` fica só o `user`.
8. 401: renovar **uma vez** e repetir. A renovação é única em voo, inclusive entre abas (`navigator.locks`): reusar um token já trocado derruba a cadeia (01, R4).
9. Renovação recusada: limpar a sessão e ir para `/entrar`, guardando a rota. Sem rede não é recusa: manter a sessão.
10. `getCurrentUser()` continua síncrono: `user` em cache (agora com `id`). Sair: limpar o aparelho, POST sign-out (sem corpo e sem token de acesso; o servidor apaga o cookie), DELETE do aparelho de push.

### Tratamento de erros

| Situação | O front faz |
|---|---|
| `validation` | mostra `errors` por campo |
| `forbidden` | mostra a mensagem e recarrega os pacientes (o papel pode ter mudado) |
| `not_found` numa rota de paciente | recarrega os pacientes; sumiu, troca de paciente e apaga o que guardou dele |
| `conflict` | usa `current`, avisa "Isso mudou enquanto você editava." e deixa refazer |
| `consent_required` / `ai_consent_required` | aviso com atalho para Privacidade e dados (responsável) |
| `allergy_match`, `dose_already_recorded`, `as_needed_limit`, `few_records` | não é falha: diálogo de confirmação e reenvio (02, 03, 10) |
| `too_many_attempts`, `email_taken`, 401 no login | a mensagem do servidor, com o texto que o mock usa hoje |
| `ai_unavailable`, `transcription_failed` | texto da spec 11; registro continua disponível |
| `app_outdated` | pede para atualizar o app; mantém a fila |
| `rate_limited`, 5xx | "Tente de novo em instantes."; nada de repetir escrita sozinho sem id de cliente |

11. Toda tela que carrega tem carregando, vazio, erro com "Tentar de novo". `useLoad` e `useDayQuery` já cobrem; `getConversation`, `getActiveEmergency` e `getInvite` hoje não tratam erro.
12. `care.ts` deixa de ser a fonte: `patients` passa a `null` até o primeiro GET, para `AppLayout` não mostrar `NoPatient` enquanto carrega.
13. "Hoje" e "Amanhã" seguem o fuso do paciente, não o do aparelho.

### Ordem de troca (7.1)

Depois do passo 2 os ids viram Guid e os mocks restantes (chaveados por `maria` e `jose`) ficam vazios. Criar no back-end uma semente de desenvolvimento com os mesmos dados do mock e trocar na ordem, um commit por passo, apagando o mock substituído:

| Passo | Arquivos | Documento |
|---|---|---|
| 1 | `http.ts` e `auth.ts` | 01 |
| 2 | `care.ts`, `patient.ts`, `people.ts` (juntos) | 01 |
| 3 | `plan.ts` (menos `readPrescription`) | 02 |
| 4 | `records.ts`; apagar `recordsSeed.ts` | 03 |
| 5 | `schedule.ts` e o turno (`useShifts.ts`) | 04, 05 |
| 6 | `emergency.ts` | 07 |
| 7 | `assistant.ts`, `transcription.ts`, `readPrescription` | 09 |
| 8 | novos: `inbox.ts`, `questions.ts`, `handoff.ts`, `report.ts`, `notes.ts` | 05, 06, 10 (com as telas, 7.2) |

## 5. Correspondência

`P` = `/patients/{patientId}`. "local" = fica no front.

### `auth.ts`
| Função | Destino |
|---|---|
| `signIn`, `signUp`, `signOut` | POST `/auth/sign-in`, `sign-up` (com `acceptedTerms`, `inviteCode`), `sign-out` |
| `getInvite`, `acceptInvite` | GET `/invitations/{code}`, POST `.../accept` |
| `requestPasswordReset` | POST `/auth/password-reset` |
| `getCurrentUser`, `firstName` | local (cache do `user`) |

### `care.ts` e `patient.ts`
| Função | Destino |
|---|---|
| `getPatients`, `subscribePatients` | cache local alimentado por GET `/patients` |
| `addPatient`, `updatePatient`, `removePatient`, `assertResponsible` | removidas |
| `canAddPatient`, `ROLE_LABELS`, `formatAddress` | local |
| `createPatient` | POST `/patients` |
| `getProfile`, `saveProfile` | GET, PATCH `P/profile` |
| `getConsent`, `saveConsentChoices` | GET, PATCH `P/consent` |
| `exportPatientData` | GET `P/export` |
| `requestPatientDeletion`, `undoPatientDeletion` | POST (com `confirmation`), DELETE `P/deletion` |

### `people.ts`
| Função | Destino |
|---|---|
| `listMembers`, `listInvitations` | GET `P/members`, `P/invitations` |
| `createInvitation`, `resendInvitation`, `cancelInvitation` | POST `P/invitations`, POST `.../{id}/resend`, DELETE `.../{id}` |
| `updateMemberRoles`, `removeMember`, `leaveCare` | PUT `P/members/{userId}/roles`, DELETE `P/members/{userId}`, POST `P/leave` |
| `getUpcomingShifts` | continua no front sobre `getSchedule` |
| `addMember` | removida |
| `isLastResponsible` | local |

### `plan.ts`
| Função | Destino |
|---|---|
| `getPlan`, `getPlanHistory` | GET `P/plan`, `P/plan/history` |
| `saveMedication`, `saveRoutine` | POST ou PUT `P/plan/medications`, `P/plan/routines` |
| `suspendPlanItem`, `reactivatePlanItem`, `deletePlanItem` | POST `P/plan/{kind}/{id}/suspend`, `reactivate`; DELETE |
| `saveContact`, `deleteContact` | POST ou PUT, DELETE `P/contacts` |
| `readPrescription` | POST `P/plan/prescription-readings` |
| `isMedication`, `planItemTitle`, `canDeletePlanItem`, `planItemRef`, `DEFAULT_LIMITS` | local |

### `records.ts` e `schedule.ts`
| Função | Destino |
|---|---|
| `getTasks`, `getExtraRecords`, `getVitalsRanges` | GET `P/tasks`, `P/records?scope=extra`, `P/vitals-ranges` |
| `saveRecord`, `updateRecord`, `undoRecord` | POST `P/records`, PUT `P/records/{id}`, POST `.../undo` |
| `TOLERANCE_MINUTES` | removida (`task.lateToleranceMinutes`) |
| `getSchedule`, `getCaregivers` | GET `P/schedule`, `P/caregivers` |
| `saveShift`, `cancelShift` | POST `P/shifts` ou PUT/DELETE `P/shifts/{id}?scope=` |
| `volunteerForGap` | POST `P/shift-requests` |
| `setCaregiver` | removida (o servidor faz ao mudar papéis) |

### `emergency.ts`
| Função | Destino |
|---|---|
| `getActiveEmergency`, `triggerEmergency` | GET `P/emergencies/active`, POST `P/emergencies` |
| `respondToEmergency`, `closeEmergency` | POST `P/emergencies/{id}/responses`, `.../close` |
| `getEmergencySheet` | GET `P/emergency-sheet` |
| `isMyEmergency`, `canMarkMistake`, `canCloseEmergency` | local, lendo as marcas da resposta |

### `assistant.ts` e `transcription.ts`
| Função | Destino |
|---|---|
| `getConversation`, `sendMessage` | GET, POST `P/assistant/messages` |
| `saveConversation` | removida |
| `confirmChange` | POST `.../{id}/confirm` |
| `suggestToResponsible` | POST `P/questions` |
| `transcribeAudio` | POST `P/transcriptions` |

Voz para texto (5.7): `transcribeAudio(patientId, audio)` envia multipart com um só campo `audio` e lê `{ text }`. `useDictation` passa a receber o paciente e para a gravação sozinho aos 2 min. O chat troca `useSpeechRecognition` por `useDictation` (um só caminho), e o texto vai para a caixa, sem enviar. O `ReasonField` já junta o texto ao motivo: cortar no limite do campo, porque vêm até 4000 caracteres. `transcription_failed`, `rate_limited` e `payload_too_large` mostram a mensagem e deixam escrever; sem consentimento de IA ou sem internet, esconder o botão. Enquanto o transcritor for falso, o texto devolvido é um aviso de simulação: não publicar assim. Antes de enviar, o front confere o tamanho (até 10 MB) e para a gravação em 2 min: acima de 10 MB + 64 KB a mensagem do 413 é a genérica, e um cliente sem `Expect: 100-continue` pode ver só a conexão fechada.

`recordsSeed.ts` (`TEMPLATES`, `VITALS_RANGES`) é apagado. As assinaturas que mudam estão em "Ajustes na fase 7" de cada módulo.

## 6. Tarefas

### 7.1 Trocar o mock pela API
Construir: `http.ts`, sessão, os oito passos, semente de desenvolvimento, proxy do Vite e os ajustes de cada módulo (estados de registro, motivo da correção, ids Guid, `roles[]`, `version`), mais: polling da emergência a cada 5 s, `isEmergencyText` local, desfazer e cancelar do assistente chamando o servidor, ditado do chat por `useDictation`.
**Pronto quando:** nenhum dado simulado resta em `src/api/`; recarregar a página mantém tudo; dois navegadores veem a mesma coisa; `npm run build`, `lint` e `format:check` passam.
Testes: roteiro por papel (responsável, cuidador, familiar) nas telas existentes; sessão vencida renova sem perder o formulário; duas abas renovando juntas; API parada mostra erro em cada tela; `conflict` em edição dupla; removido perde o acesso na próxima ação.

### 7.2 Telas que dependem do back-end
Uma por vez, combinada antes, nesta ordem:

| Tela | Spec | Precisa |
|---|---|---|
| Aceitar convite já logado; nova senha; confirmar e-mail | 09; 01 | 01 |
| Minha agenda do cuidador, confirmar plantão, aprovar pedido | 04, 09 | 04 (a Escala atual usa GET `schedule`, negado a quem só é cuidador) |
| Caixa de entrada e "Sugerir ao responsável" | 05, 03 | 06 |
| Passagem e "Vi a mudança" | 06 | 05 |
| Relatório | 07 | 10 |
| Revogar consentimento e auditoria; ações da IA; "Jeito dela" | 09 | 01, 09 |
| Foto no registro; avisos de alergia e de dose repetida | 01, 03 | 02, 03 |

`/passagem-de-turno` e `/caixa-de-entrada`, que o assistente já manda como fonte das respostas, ainda não existem no front (a rota `*` manda para `/`). Falta também a tela da memória ("Jeito dela", GET e PUT `/memory`).

**Pronto quando:** cada fluxo que hoje existe só na API pode ser feito na tela, em 320px e no computador.
Testes: os "Pronto quando" de cada spec, e acesso direto pela URL sem permissão.

### 7.3 Hospedagem, segredos, backup e HTTPS
Construir:
- Um processo, **uma instância** (o laço de tarefas é único), servindo o front em `wwwroot` (mesma origem, sem CORS no site); fallback de SPA que não engole `/api`, `/r` e `/health`. CORS só para a origem do app Android (`https://localhost`).
- Proxy com HTTPS automático (ex.: Caddy), HSTS, CSP, `nosniff`; `ForwardedHeaders` para o limite de taxa ver o IP real.
- Segredos em variáveis de ambiente, fora do repositório: banco, chave de assinatura do token, chave dos links de relatório, `ANTHROPIC_API_KEY`, e-mail, push, SMS, voz.
- Volume persistente para arquivos e chaves do Data Protection.
- Migrações aplicadas por passo próprio antes de subir a versão.
- Backup diário cifrado, fora da máquina: `pg_dump` e arquivos, guardados por 30 dias; restauração ensaiada e descrita.
- Logs sem dado de saúde, token, e-mail ou corpo de pedido; alerta quando `/health` falha e quando o laço de tarefas para.
- Envio falso **proibido em produção** para recuperar senha e para o SMS de emergência sem aviso: registrar no log de subida o que está falso. Fora de Development a API avisa ao subir (`Serviço simulado em uso: ...`: e-mail, push, SMS, transcrição de voz e modelo sem chave): esses avisos precisam estar zerados antes de publicar.

**Pronto quando:** o site abre por HTTPS no domínio, um backup foi restaurado numa máquina limpa e não há segredo no repositório.
Testes: varredura de segredos; rota inexistente da API devolve 404 em `problem+json`, não o `index.html`; CORS recusa outra origem; reinício no meio do laço não duplica aviso; arquivo sobrevive a nova versão.

### 7.4 App Android
Construir (spec 15; servidor de sincronização já feito na 2.4):
- Capacitor, APK assinado sempre com a mesma chave (com cópia guardada). Antes de lançar, registrar o desenvolvedor no Google (contrato 11.2).
- Banco local cifrado (chave no Keystore) com o que a spec manda baixar, atualizado por `/sync/changes`; conferir que plano, contatos, turnos, passagem, ficha de emergência entraram na resposta.
- Caixa de saída (`OutboxItem` da spec 15) gravada antes de enviar; `/sync/outbox` com `sentAt`; a emergência vai antes, por POST direto (07), fora da fila; foto depois do registro; mensagem ao assistente só com confirmação.
- Lembretes locais com a mesma `tag` do push; push do Firebase; emergência local com SMS pronto.
- Tela `/envios`, faixa de estado, página `/app` de download, aviso de versão nova (`/app/version`, header `X-App-Version`).
- Sair apaga banco e arquivos, avisando dos pendentes. Sessão vencida offline: continua registrando e pede a senha para enviar.

Plugins (dependências a combinar antes): notificações locais, push, armazenamento seguro, SQLite cifrado, tarefa em segundo plano, câmera e rede.

**Pronto quando:** o roteiro "Pronto quando" da spec 15 passa num aparelho real.
Testes: modo avião com fechar e reabrir; reenvio não duplica; ordem com emergência; dose dupla em dois aparelhos; item recusado fica; acesso removido apaga os dados; atualizar o APK com fila; versão mínima recusada mantém a fila; lembrete não toca duas vezes.

## 7. Dúvidas

1. **Hospedagem** não decidida (README). **Recomendo** uma VPS com Docker Compose (API, PostgreSQL, Caddy), em região do Brasil.
2. **Token de renovação no `localStorage`** é legível por script injetado. 01 devolve no corpo. **Recomendo** manter com CSP estrita na v1; a alternativa é cookie `HttpOnly` no site, o que muda 01. **Decidido depois:** cookie `HttpOnly` no site ("Endurecimento da sessão, como ficou").
3. **Backup contra exclusão:** dados apagados (9.5) sobrevivem nos backups. **Recomendo** 30 dias de retenção, dito no termo; confirmar com o advogado.
4. **O front não tem testes automáticos.** **Recomendo** Vitest só para `http.ts` e a caixa de saída (dependência a combinar); o resto é roteiro manual.
5. **Versão antiga do app:** sem `code` definido. **Decidido:** 426 `app_outdated` (00), sem descartar a fila.
6. **Decidido:** uma rota só, `P/plan-changes/{versionId}/seen` (`05-passagem.md`).
7. **Decidido:** POST direto de 07, antes da fila; a outbox não tem emergência.
8. **Cartões do assistente** (`getAssistantCards`, spec 11) não têm endpoint em módulo nenhum. **Recomendo** montar no front com as tarefas do dia e o estado dos sons; o cartão de convite fica de fora (só vale o link).
9. **Fotos, telas de coberturas (`PUT P/coverage`) e exportação de turnos** não têm função no front. Coberturas vão pela ficha (`Profile.coverage`, 01); sem janelas, vale o dia todo.
10. **iPhone** abre no Safari sem push nem offline (11.4): o alarme de emergência só toca com a página aberta. Dizer isso na tela.

## Antes de publicar (achados da revisão da 1.1, para a 7.3)

- Enviar e-mail pelo serviço em segundo plano: hoje o envio é dentro do pedido e, com fornecedor real, revelaria se a conta existe.
- Exigir `App:WebUrl` na partida; fora de Development os links sairiam relativos.
- Guardar as chaves do Data Protection; sem isso, cada publicação invalida acessos e links de confirmação.
- Limitar pedidos por IP (cadastro, login e nova senha).
- O front faz uma renovação de acesso por vez; duas juntas encerram a sessão.

## Ajustes do front vindos da 1.4 (para a 7.1 e a 7.2)

- O link do convite só vem ao criar e ao reenviar. "Copiar link" de um convite já enviado vira "Reenviar", que invalida o link anterior.
- A página do convite não mostra o e-mail do convidado.
- Convite só admite quem está fora do cuidado (`already_member`). Mais um papel para quem já é da equipe sai por "mudar papéis".
- No cadastro, omitir `inviteCode` quando não houver convite; vazio dá `invitation_invalid`.
- O servidor da publicação não pode registrar o caminho de `/invitations/{code}` no log.

## Ajustes do front vindos da 3.3 (para a 7.1 e a 7.2)

- O fim de turno responde `{ shift, handoff }`, e `handoff` pode ser nulo.
- Enviar `summary` só se a pessoa editou: string vazia apaga o resumo e marca como editado.
- No fim tardio (depois do encerramento automático), o id da passagem no servidor difere do id gerado no aparelho e, pela fila, só chega em `/sync/changes`.

## Ajustes do app vindos da 2.4 (para a 7.4)

- Reenviar os itens recusados com `internal_error`.
- Fundir `create` + `update` (ou duas correções) do mesmo registro ainda não enviados; senão a segunda dá `conflict`.
- Com mais de 100 itens, enviados em lotes, o servidor não retém o `dependsOn` de um lote anterior recusado: o app retém.

## Ajustes do front vindos da 4.3 (para a 7.1)

- O item de emergência na Caixa só traz `view`: a tela usa a faixa de emergência, com `GET /emergencies/active` e `canRespond`, `canClose` e `canMarkMistake`.
- O som segue `ringing`, que volta a `true` quando alguém dispara de novo com a emergência aberta.
- Enviar `at` só em resposta ou encerramento feitos sem internet: online vale a hora do servidor, e um `at` de relógio atrasado não pararia o toque.
- Enviar sempre `X-Device-Time` no disparo.

## Ajustes do front vindos da 5.4 (para a 7.1)

- O cartão `rewrite` de uma resposta a dúvida traz também `change` (a dúvida e o texto reescrito): a tela precisa exibi-lo.

## Ajustes do front vindos da 5.5 (para a 7.1 e a 7.4)

- Termos graves repetidos no aparelho enviam `POST /emergencies` com origem `assistant`, que é o caminho do botão e toca sempre: online, cada mensagem voltaria a tocar. O app só dispara por conta própria sem internet, usando o id da mensagem como id da emergência; online, quem dispara é o servidor ao receber a mensagem.
- A resposta do assistente traz `emergency: { id }`: abrir a tela de emergência, consultando `GET /emergencies/active`, também enquanto a resposta não chega.

## Ajustes do front vindos da 5.6 (para a 7.1)

- `readPrescription(patientId, photo)`: POST `P/plan/prescription-readings`, multipart, campo `photo` (JPEG, PNG ou WebP, até 5 MB e 8000 px; reduzir no aparelho a cerca de 2576 px de lado poupa envio). Sem consentimento de fotos também funciona.
- Os itens podem vir com campos vazios (nulo, `""`, `0` ou `times: []`; `09-assistente.md`, "Anotado para depois"): o formulário mostra o campo em branco e exige o preenchimento, sem pôr valor por conta própria. O tipo do retorno deixa de ser `MedicationInput[]` estrito.
- `[]`: "Não consegui ler a receita. Tente outra foto ou preencha à mão.". `photo_type`, `photo_too_large` e `rate_limited` mostram a `message`; `ai_unavailable` oferece tentar de novo (cada tentativa conta no limite diário).
- Salvar cada item é o POST normal do plano, que pode responder `allergy_match`.
- Conferir o tamanho (5 MB) **antes** de enviar: acima do limite do corpo o servidor corta o envio, e o app pode ver só erro de conexão no lugar de `photo_too_large` (visto com 6 MB).
- O POST do plano recusa `form`, `route`, `days`, `condition` e `duration` vazios, mas aceita `strength: ""`: a exigência da força é só do formulário.

## Ajustes do front vindos da 6.1 (para a 7.2)

- `generateReport`: POST `/patients/{patientId}/reports` com `{ id, type, from, to, withoutAi, allowIncomplete }` (`id` gerado no aparelho: o reenvio não cria outro); `type` é `doctor`, `family`, `care` ou `incidents`. O texto por IA está na seção da 6.2, abaixo.
- `no_records` e `few_records` (409) e `rate_limited` (429) mostram a `message`; em `few_records`, "Gerar mesmo assim" repete com `allowIncomplete: true`.
- Lista (GET, mesmo caminho): `{ id, type, from, to, generatedBy, generatedAt }`. Um: GET `/reports/{id}`, com `header { name, age, conditions, allergies }`, `blocks[]`, `questions[]`, `noteIds[]`, `withoutAi`, `incomplete`, `version`.
- Cada bloco tem `key`, `title`, `facts { label, value, sources }`, `items { at, text, by, sources }`, `charts { measure, label, normal, points { at, value, outOfRange, sources } }` (é uma lista, um por sinal), `quotes { at, text, involved, by, sources }` e `sentences` (seção da 6.2, abaixo). Os ids das fontes são Guids.
- `getSources`: POST `/reports/{id}/sources` com `{ ids }` (até 10 000), devolve `{ id, at, by, description }`.
- `setQuestions` (só médico) e `setNotes` (só família): PUT `/reports/{id}/questions` `{ questions, version }` e `/accounts` `{ accountIds, version }`; `conflict` traz `current`. "Escolher": GET `/reports/{id}/selectable-accounts`.
- Familiar que não é responsável só vê os próprios relatórios; cuidador não tem o menu.
- A resposta do `/confirm` de um `propose_report` (e a mensagem no histórico) traz `reportId`: abrir o relatório.
- Relato apagado ou corrigido sai dos relatórios ainda não conferidos: recarregar o relatório ao voltar do chat.
- Fuso do paciente: `timeZone` (IANA, ex.: `America/Sao_Paulo`) em cada item de GET `/patients` e em GET `/patients/{id}/profile`; usar nele o "hoje" e as horas, não o do aparelho.

## Ajustes do front vindos da 6.2 (para a 7.2)

- `generateReport` com `withoutAi: false` pode levar até 90 s: "Montando o relatório…" com Cancelar (abortar o pedido). 503 `ai_unavailable`: "Gerar só com os dados" (`withoutAi: true`) ou "Tentar de novo". 429 `rate_limited` também vale para o limite diário. 409 `in_progress` (reenvio do mesmo `id` com a geração em curso): esperar e repetir. 409 `conflict` sem `current` (o papel mudou durante a geração): recarregar e gerar de novo.
- Sem consentimento de IA, o servidor devolve o relatório com `withoutAi: true` (sem erro): mostrar "O texto por IA está desligado…".
- `sentences`: `{ id, text, sources, originalText?, editedBy?, editedAt?, removed }`. `text` é texto puro (não interpretar HTML nem markdown). Bloco sem frase visível (vazio ou todas tiradas): "Sem registros neste período."; os `facts` aparecem mesmo assim. `removed` não aparece no relatório (o servidor devolve para o **Desfazer**).
- `editSentence` e `setSentenceRemoved`: PUT `/reports/{id}/sentences/{sentenceId}` com `{ text, version }` ou `{ removed, version }`; devolve o relatório. Texto de até 500 caracteres. Erros: `conflict` (com `current`), `validation`, `consent_required`, `not_found`.
- `withoutAi: false` no relatório mostra a faixa "Feito por IA. Confira antes de baixar.".

## Migrações na publicação (para a 7.3)

A API **não** aplica migrações ao subir (não há `Migrate` no `Program.cs`). Em desenvolvimento é `dotnet ef database update --project src/Zelar.Api` (com `dotnet tool restore`); os testes chamam `MigrateAsync`. A publicação precisa aplicá-las antes de trocar a versão em execução: por exemplo, um pacote de `dotnet ef migrations bundle` rodado no passo de publicação, com cópia do banco antes.

## 7.1, como ficou

**O que entrou.** `frontend/src/api/` chama a API real. `http.ts` é o cliente (com `errors.ts` e `transport.ts`), `session.ts` guarda o token (acesso na memória, renovação no navegador, uma renovação por vez), `intent.ts` guarda o id das escritas reenviáveis. O Vite repassa `/api` para `http://localhost:5080`. `recordsSeed.ts` e `useSpeechRecognition.ts` saíram.

**Decisões tomadas na construção**

- Os papéis somam: só quem é apenas cuidador tem a Escala montada de `/me/agenda`; o cuidador que não é responsável vê também os próprios pedidos (`/me/requests`).
- "Precisa de companhia" vira janelas de cobertura: o dia todo (nenhuma janela), 12 h ou horário comercial. "Sem cuidador fixo" saiu, por não ter como ser gravado. "Refeições" na ficha é só leitura (vem do plano).
- Sem ninguém com o papel de cuidador, "Novo turno" e "Quem cobre?" explicam o que fazer.
- `allergy_match` e `dose_already_recorded` viram um segundo toque ("Salvar mesmo assim", "Registrar mesmo assim").
- Corrigir um registro pede o motivo; ocorrência pede o tipo.
- O ditado usa um só caminho, `POST /transcriptions` (pergunta 17 do README). Enquanto não houver fornecedor, o texto devolvido é simulado.
- O id e a hora de uma escrita nascem uma vez por intenção (formulário aberto, toque em "Fiz", toque de emergência, começar e encerrar turno) e são repetidos no reenvio; uma recusa do servidor encerra a intenção. Um reenvio depois de uma queda grava a hora do primeiro toque.
- Registro reenviado com o mesmo id e conteúdo diferente: o front já trata o `conflict` (mostra o gravado e deixa corrigir); até o servidor responder assim, ele mantém o que chegou primeiro.
- Item do plano que saiu enquanto era editado: o painel avisa e mantém o que foi digitado.
- Em `conflict`, a tela busca o que está gravado, avisa "Isso mudou enquanto você editava." e reabre os campos com o atual. Na Escala, em que editar cria outro turno, reabre o que ficou no lugar quando há um só candidato.
- Outra conta no mesmo navegador (inclusive por outra aba) zera o token de acesso e tudo o que estava na memória.
- "Hoje", as horas e a Escala seguem o fuso do paciente (`timeZone`), convertido só em `utils/date.ts`; sem o campo, o do aparelho.

**Ficou de fora**

- Alarme sonoro da emergência (`ringing`): o app não toca som. Um toque novo (`rangAt`) só reabre a tela.
- Regra de termos graves repetida no aparelho (`isEmergencyText`): só vale sem internet, então é da 7.4. Online, quem dispara é o servidor ao receber a mensagem.
- Lembrar que o cartão "Só o familiar responsável" já foi enviado: a API não guarda; ao recarregar, o botão volta (o reenvio não duplica a pergunta).
- Item do plano, turno, contato, convite e paciente são criados sem id do aparelho: reenviar depois de uma resposta perdida pode duplicar (o convite repetido o servidor recusa).
- Atalho para "Privacidade e dados" nos erros de consentimento, redução da foto antes do envio, marca de "mudança vista" (`unseenChangeId`) e escolha de "amanhã" ao reativar.
- Carga de dados de desenvolvimento no back-end.
- Telas da 7.2: os turnos aparecem como "Aguardando confirmação" e o responsável ainda não vê os pedidos de "Me prontifico".

## 7.2 (parte 1), como ficou

**O que entrou.** Convite (`/convite/{código}`: aceitar e recusar, também por quem já tem conta), confirmar plantão e aprovar pedido (na Escala e na Caixa), Caixa de entrada (`/caixa-de-entrada`), Passagem de turno (`/passagem-de-turno`) e "Jeito de {nome}" na Ficha. Encerrar turno passou a ser feito na tela de passagem; `EndShiftConfirm.tsx` saiu. Relatório é da parte 2.

**Decisões de tela**

- A Escala mostra "Precisa de você" com os mesmos avisos da Caixa (confirmar e aprovar), de todos os pacientes.
- "Convite de outra pessoa" aparece como convite já usado ou "Você já faz parte do cuidado", com "Você está como {e-mail}. Não é você? Sair".
- "Resumir com IA" não aparece com o resumo por regra vazio, com o resumo já editado nem com o assistente desligado.
- O resumo só vai como editado quando o texto difere do resumo por regra.
- O que é digitado na passagem fica na memória, por turno, até o envio ou a troca de conta. Se o turno foi encerrado em outro lugar, a página mostra o texto para copiar.
- "Vou cuidar agora" e "Iniciar turno" levam à passagem.
- Quem já é da equipe e abre um convite não vê Aceitar nem Recusar. Como o convite não diz isso, o app reconhece pelo nome do paciente e de quem convidou.
- O familiar só vê "Passagem de turno" no menu enquanto está em turno.

**Pendências do back-end**

- Recusar convite sem conta.
- `GET /invitations/{code}`: estado "recusado" (hoje vem `canceled`) e se a conta já está na equipe.
- Confirmar uma série pela Escala (hoje só pelo aviso da Caixa; as rotas confirmam um turno).
- Aviso duplicado: "Plantão escalado" e "Turno sem confirmação" do mesmo turno.
- Convite na Caixa.
- Familiar que já cuidou ver as próprias passagens pelo menu (o app só mostra o menu enquanto ele está em turno).

**Limites da API**

- Não há pedido de troca: só "Não posso".
- Desfazer na Caixa só existe para aprovar e recusar um pedido (`volunteer_requested`, 1 minuto); confirmar plantão, "Não posso" e "Me prontifico" não têm.
- A Caixa não tem ação de emergência (só "Ligar 192" e abrir).

**Ficou de fora**

- Fazer uma pergunta pela Caixa (as dúvidas nascem no assistente).

## Ajustes do front vindos da 6.3 (para a tela de Relatório)

Contrato completo da tela (`api/report.ts`), somando as seções da 6.1 e da 6.2. Todas as rotas em `/api/v1`, com o token da sessão. Cuidador não tem o menu; familiar que não é responsável só vê os próprios (os outros dão 404).

### Rotas

| Ação | Método e rota | Corpo | Resposta |
|---|---|---|---|
| Gerar | POST `/patients/{patientId}/reports` | `{ id, type, from, to, withoutAi, allowIncomplete }` | 201 `Report` |
| Listar | GET `/patients/{patientId}/reports` | | `{ id, type, from, to, generatedBy, generatedAt }[]`, do mais novo ao mais antigo |
| Ver | GET `/reports/{id}` | | `Report` |
| Fontes | POST `/reports/{id}/sources` | `{ ids }` (até 10 000) | `{ id, at, by, description }[]` |
| Relatos a escolher (família) | GET `/reports/{id}/selectable-accounts` | | `{ id, patientId, text, at, involved?, author, createdAt }[]` |
| Editar, tirar, devolver frase | PUT `/reports/{id}/sentences/{sentenceId}` | `{ text, version }` ou `{ removed, version }` | `Report` |
| Perguntas (médico) | PUT `/reports/{id}/questions` | `{ questions, version }` (até 20, de 300) | `Report` |
| Relatos marcados (família) | PUT `/reports/{id}/accounts` | `{ accountIds, version }` | `Report` |
| "Li e conferi" | POST `/reports/{id}/review` | `{ version }` | `Report` |
| Baixar PDF | GET `/reports/{id}/pdf` | | `application/pdf` |
| Criar link | POST `/reports/{id}/link` | | `Report` com `link` |
| Cancelar link | DELETE `/reports/{id}/link` | | `Report` com `link: null` |

`type`: `doctor`, `family`, `care`, `incidents`. `from` e `to`: `AAAA-MM-DD`, as duas entram, até 90 dias.

### `Report`

```ts
{
  id, patientId, type, from, to, generatedBy, generatedAt,
  header: { name, age, conditions: string[], allergies: string[] },
  blocks: { key, title, facts, items, charts, quotes, sentences }[],
  questions: string[], noteIds: string[],
  withoutAi: boolean, incomplete: boolean, version: number,
  reviewedBy: string | null, reviewedAt: string | null,
  link: { url: string, expiresAt: string } | null  // só o ativo; não há revokedAt
}
```

O formato de cada bloco está nas seções da 6.1 e da 6.2.

### Estados

- **Sem revisão** (`reviewedAt` nulo): "Baixar PDF" e "Criar link" desligados, "Marque Li e conferi para baixar.". Marcar a caixa chama `review`; não há como desmarcar pela API.
- **Conferido:** qualquer mudança (frase, pergunta, relato) devolve `reviewedAt` e `link` nulos: a caixa desmarca e o link enviado **deixa de funcionar** (avisar antes de editar um relatório com link).
- **Link:** mostrar `expiresAt`, "Copiar link" (a `url` é sempre a mesma enquanto ativo) e "Cancelar link". Criar de novo cancela o anterior. Vencido ou cancelado, `link` vem nulo.
- **PDF:** baixar por `fetch` com o token e salvar o blob; o nome está no `Content-Disposition` (`filename*`, UTF-8).
- Antes de baixar ou criar link: "Este relatório tem dados de saúde. Envie só a quem deve ver." Com `noteIds` preenchido: "Inclui assuntos delicados com nome de quem escreveu.".
- Consentimento retirado: ver e baixar continuam; `POST /link` dá `consent_required` e os links antigos caem.

### Erros (`code`)

| Onde | Erros |
|---|---|
| Gerar | `validation` (400), `forbidden` (403), `no_records`, `few_records`, `id_in_use`, `in_progress`, `conflict` (409), `rate_limited` (429), `ai_unavailable` (503) |
| Editar frase, perguntas, relatos | `conflict` (com `current`), `validation`, `consent_required` (relatos não exigem), `not_found` |
| Revisar | `conflict` (com `current`), `not_found` |
| PDF | `review_required` (409), `busy` (503: "Muitos PDFs agora. Tente de novo."), `not_found` |
| Criar link | `review_required`, `consent_required` (409), `not_found` |
| Cancelar link | `not_found` (repetir não é erro) |

`review_required` e `consent_required` trazem a `message` pronta.

### Página pública do link

Não é tela do front: `/r/{token}` é servida pela API (o PDF, ou o texto "Este link não vale mais."). Em desenvolvimento, **acrescentar `'/r/': 'http://localhost:5080'` ao proxy do `vite.config.ts`**, porque a `url` aponta para o endereço do site. O service worker, se houver, não deve responder por `/r/`.

## 7.2 (parte 2), como ficou

**O que entrou.** Relatório (`/relatorio` e `/relatorio/{id}`, `frontend/src/pages/app/report/`, `api/reports.ts`): escolher o tipo e o período, gerar, lista de anteriores, conferir (frases com as fontes, editar, tirar e devolver; perguntas ao médico; relatos marcados; gráficos em SVG), "Li e conferi", PDF e link de 7 dias. O cartão do assistente leva ao relatório gerado. O Vite repassa `/r/` (com a barra final, para não pegar `/relatorio`).

**Decisões de tela**

- "Novo" e "Anteriores" são abas; o tipo e o período são dois passos, também no computador. Não há painel da direita: "De onde veio", perguntas e relatos abrem na folha.
- O item do menu aparece para quem tem papel de responsável ou de familiar, mesmo que também cuide. Fica depois de "Plano de cuidados".
- O link continua visível enquanto está ativo, porque a API o devolve em toda leitura; há só um por relatório.
- Frases tiradas ficam numa lista recolhida, com "Devolver", além do "Desfazer" de 8 s. Os registros de cada seção também ficam recolhidos.
- Desvios da spec 07: "Baixar PDF" não é botão fixo (fica no fim do relatório); "editada por você" virou "Editada por {nome}"; no computador também são dois passos.
- Gerar de novo depois de "Cancelar" uma geração com IA paga outra chamada. Se o relatório já tinha sido gravado, a tela avisa que ele está em "Anteriores".
- Contagens "0" não são listadas na tela; o PDF lista todas.
- "Conferido" ou "Link ativo" na lista dependem de `reviewedAt` e `linkExpiresAt` no item; sem os campos, nada aparece.
- O aviso de conflito fica junto da ação que não gravou. Conferência ou link derrubados em outro lugar: a tela busca o relatório de novo ao baixar, criar ou copiar o link.
- "Sem registros neste período." aparece na seção sem nada, como no PDF, e na que teve todas as frases tiradas.
- O aviso de que não é laudo repete o texto do PDF (a API não o envia).
- Sair da tela durante a geração não a cancela; o relatório fica em "Anteriores". Só "Cancelar" aborta.
- Trocar de paciente com um relatório aberto volta para a lista.

**Faltas da API**

- GET `/patients/{id}/reports` ainda não traz `reviewedAt` nem `linkExpiresAt` (o front já os lê).
- Não há histórico de links (vencidos e cancelados): só o ativo.

**Ficou de fora**

- Ícones à parte, a tela não tem desenho no Penpot.
- Aviso de falta de internet próprio ("Precisa de internet para gerar o relatório."): vale a mensagem comum.

## Faltas da API fechadas depois da 7.2

O que o back-end passou a oferecer e o que o front precisa mudar em cada item. Detalhe nos módulos (01, 02, 03, 04, 06, 09, 10) e em `00-arquitetura.md` (Identificadores).

1. **Id do aparelho na criação.** Gerar um `id` (UUID) no aparelho e enviá-lo no corpo de `POST` de item do plano (ao lado de `input`), contato, turno ou série (`/shifts`), convite e paciente; repetir o **mesmo** id ao tentar de novo depois de erro de rede. O reenvio responde 201 com o que já existe. `409 id_in_use`: o id já foi usado por outra pessoa ou em outro paciente (gerar outro); em `POST /patients` só vem quando o id é de outra conta, porque dois envios simultâneos da mesma conta recebem ambos 201 com o mesmo paciente. Convite reenviado volta com `"code": null` (o campo vem, nulo): se a primeira resposta se perdeu, chamar `POST .../invitations/{id}/resend` para ter o link. A resposta do convite traz `status`; a criação reenviada de um convite já cancelado devolve 201 com `status: "canceled"`: tratar como convite que não existe mais.
2. **Registro com o mesmo id e outro conteúdo.** `POST .../records` pode responder `409 conflict` com `current` (o registro gravado, com `deletedAt` se foi desfeito). Não mostrar "Registrado": para mudar o que foi gravado usar a correção (`PUT`, com `current.version`); para lançar outro, gerar id novo. Na fila, o item volta `rejected` com `code: conflict`.
3. **Dúvida sem permissão.** Enviar a sugestão com `id` igual ao da mensagem `no-permission`; depois disso a mensagem vem com `resolved: "sent"`: esconder o botão.
4. **Sem cuidador fixo.** Ficha: campo `noCoverage` (ler em `GET .../profile`; enviar em `POST /patients` e `PATCH .../profile`). Ao ligar, enviar também `coverage: []`; ligado com faixas é 400 em `errors.noCoverage`. Com ele, `gaps` da Escala e `open` da agenda vêm vazios.
5. **Convite.** `status` ganhou `declined` (tratar à parte de `canceled`). Chamando `GET /invitations/{code}` com o token, vem `alreadyMember`; sem token o campo não vem. Com a sessão vencida a rota responde como anônima (sem 401): o front, logado e sem o campo na resposta, renova a sessão e repete a chamada.
6. **Série confirmada.** `POST .../shifts/{id}/confirm` aceita `{"scope": "following"}` para confirmar a série toda (padrão `this`; o corpo segue opcional). Os dias gerados depois já nascem `scheduled`. Vale também quando os dias já foram confirmados um a um.
7. **Aviso duplicado.** Nada a mudar: a Caixa passa a ter um pedido pendente por turno e pessoa. O aviso da série some quando chega o primeiro "Turno sem confirmação" dela. Ação nova: o "Turno sem confirmação" de um dia de série traz `confirm_following` em `actions` (terceira, depois de `confirm_shift` e `decline_shift`); mostrar como "Confirmar este e os seguintes" e enviar por `POST /inbox/{id}/actions` como as outras.
8. **Limite de relatórios.** Nada a mudar: a espera com `in_progress` e o reenvio do mesmo id não gastam mais o limite.
9. **Lista de relatórios.** Cada item traz `reviewedAt` e `linkExpiresAt` (opcionais), que o front já lê.
10. **Familiar que já cuidou.** O item de `GET /patients` traz `hadShift`: mostrar "Passagem de turno" no menu ao familiar com `hadShift: true`.
11. **Mensagem de `consent_required` no link.** Nada a mudar: o texto do servidor já serve para a ação.

## 7.4, como ficou

Só o código do app na web (`frontend/`). Nenhum APK foi gerado, nada de Android foi instalado e nenhuma dependência entrou: service worker escrito à mão e IndexedDB direto.

**O que entrou**

- `public/sw.js` guarda a casca do app (HTML, JS, CSS, ícone). O build carimba a versão e a lista de arquivos (`vite.config.ts`). `/api`, `/r`, `/health` e outras origens nunca entram no cache. Só é registrado no build de produção.
- `src/offline/`: `db.ts` (IndexedDB `zelar-offline`, de uma conta só), `reads.ts` (cópia das leituras), `outbox.ts` (a fila), `sender.ts` (o envio), `download.ts`, `access.ts` (perda de acesso), `network.ts`, `update.ts` (versão nova), `emergencyTerms.ts` (espelho de `EmergencyTerms.cs`), `start.ts` e `useOffline.ts`.
- `src/pages/app/sync/`: faixa de estado no topo, tela `/envios` (no menu da conta), folha do item recusado e confirmação ao sair com fila.

**O que funciona sem internet**

- Abrir o app (depois de uma visita com rede) e ver o que foi guardado: pacientes, plano, ficha de emergência, faixas de sinais vitais, tarefas e registros avulsos dos dias vistos, passagem a receber, escala e agenda vistas, turno ativo. Ao abrir e ao reconectar, o app baixa de cada paciente o plano e a ficha de emergência (`/sync/changes`) e as tarefas, os avulsos e as faixas de hoje. Baixa hoje e amanhã (no fuso do paciente), para o plantão que vira o dia. A faixa mostra "Sem internet. Dados de hoje, HH:mm. O plano pode estar desatualizado.", com a hora da leitura mais antiga exibida desde que a rede caiu (no celular, sem a última frase)
- Registrar cuidado (Fiz, Não fiz, outro registro, sinais vitais): aparece na hora como "aguardando envio", com a hora do toque. Corrigir e desfazer o que nunca saiu do aparelho mexe só na fila (a criação e a correção saem fundidas). O item que já teve um pedido enviado fica marcado (`tried`): o servidor pode ter gravado sem a resposta chegar, então desfazer pergunta a ele (404: não chegou, sai da fila; sucesso: desfeito lá e sai da fila; sem rede: "Precisa de internet."), com o envio parado em todas as abas. Corrigir um item assim, se já gravado, tira-o da fila e pede para abrir de novo (a correção de registro gravado exige motivo).
- Emergência: 192, SMS pronto e ficha na hora; o aviso da família sai quando a rede volta, antes dos registros, por `POST /emergencies` com o mesmo id e a hora do toque. Sinal vital crítico e termo grave escrito ao assistente disparam no aparelho (o id da emergência é o da mensagem).
- Mensagem ao assistente: fica guardada e só é enviada se a pessoa confirmar depois ("Você escreveu às HH:mm. Ainda é para enviar?").
- O resto responde "Precisa de internet." à ação.

**A fila**

- Gravada antes de qualquer envio, na ordem do lançamento. Sai ao abrir o app, ao voltar a ele, ao reconectar e por nova tentativa (5 s, 15 s, 60 s, 5 min); o que entra durante um envio sai em seguida. Sem rede (pelo navegador) não há tentativa. Uma aba envia por vez (`navigator.locks`); as outras acompanham. Cada pedido de envio tem limite de 30 s.
- A conta é guardada no começo do envio e conferida antes de cada pedido e de cada regravação.
- Depois de um lote aceito, as leituras guardadas de tarefas e registros dos pacientes do lote são apagadas e baixadas de novo.
- A emergência encerrada no aparelho ("Foi engano") durante o envio não espera: o reenvio com o mesmo id leva o encerramento.
- Emergência primeiro, por POST direto; o resto em lotes de 100 por `/sync/outbox`, na ordem de criação.
- `internal_error` nunca vira recusa: o item segue na fila, com a espera crescente. Outra recusa não some: fica em `/envios` com o motivo, "Tentar de novo" e "Descartar". Em `conflict`, a folha mostra o que ficou gravado.
- Com rede e fila vazia a escrita vai direto à API; só entra na fila sem rede, com falha de rede ou com fila pendente (para não passar na frente).

**Dado guardado**

- Só as leituras da lista em `reads.ts` (conversa, avisos, equipe e relatórios não ficam) e a fila. Leitura com mais de 8 dias é apagada, com ou sem sessão.
- Tudo é apagado ao sair da conta, antes mesmo de o servidor responder (com aviso se houver fila, em qualquer tela que saia: "Sair e apagar"). Se a limpeza falhar, fica marcada e é refeita na próxima abertura.
- Quando outra conta entra no mesmo aparelho, tudo da anterior é apagado, **inclusive a fila, sem aviso**.
- Sessão derrubada sem sair: os dados ficam para a mesma conta voltar e enviar; ninguém os lê pela tela sem entrar (o IndexedDB é legível por quem abrir as ferramentas do navegador: na web não há cifra).
- Paciente que saiu da lista de `/patients`: a fila é enviada antes (o servidor aceita o que foi feito antes da remoção) e depois leituras e itens dele são apagados, com aviso.

**Limites**

- Na web não há cifra em repouso: o IndexedDB fica como o navegador o guarda. O navegador pode apagar o armazenamento por falta de espaço.
- A fila só sai com o app aberto (sem envio em segundo plano). Sem lembretes locais nem push.
- A fonte (Google Fonts) vem da rede: sem internet na primeira vez, vale a fonte do sistema.
- `sw.js` precisa ser servido sem cache longo, senão a versão nova demora a aparecer (para a 7.3).
- Aba aberta só percebe versão nova ao voltar ao app ou ao reconectar.
- Com Wi-Fi sem internet (o navegador diz que há rede), o envio é tentado e o item fica marcado como tentado: desfazer ou corrigir esse item passa a exigir o servidor.

**Para o dono decidir**

- **Emergência velha.** A rede que volta horas depois envia a emergência e toca a família como nova, como a spec manda. Quem disparou offline só tem "Foi engano", não "Resolvida".

**Faltas da API**

- Não existe `/app/version` nem a recusa `app_outdated` por `X-App-Version` (só importa no APK). O app já mostra "Atualize o app para enviar." se o código vier, mas não envia a versão.
- O item recusado de `/sync/outbox` não traz `current`; em `conflict` o app busca o registro por `GET`.
- Emergência encerrada no aparelho ("Foi engano") enquanto o primeiro envio estava pendurado: se esse envio chega ao servidor, o reenvio com `closed` não a encerra (`closed.at` é anterior ao `RangAt`, que é a hora da chegada). Ela segue aberta para a família; a tela volta a mostrá-la e um novo "Foi engano", já com rede, encerra.
- Registro de item do plano alterado ou apagado depois da `planVersion` enviada deveria ser aceito e **marcado** para o responsável conferir (contrato 10.5); hoje o servidor aceita sem marcar.

**Ficou de fora**

- Na fila: iniciar e encerrar turno, "Li e assumo", "Vi a mudança", foto, reposição. Sem rede respondem "Precisa de internet."
- `dependsOn` e `appVersion` do `OutboxItem` da spec 15 (não há item que dependa de outro entre os que entram na fila).
- Página `/app` de download, lembretes locais, som da emergência.
- Item enviado é apagado, não fica como "enviado" em `/envios`.

**O que falta para o APK** (nada disto foi executado)

1. **Embrulho.** Adicionar Capacitor (`@capacitor/core`, `@capacitor/cli`, `@capacitor/android`), `npx cap init` com o id do app, `webDir: dist`, `npx cap add android`. Instalar JDK 17 e o SDK do Android. A API passa a ser chamada por URL absoluta (hoje é `/api` na mesma origem): variável de build com o endereço e CORS liberado para a origem do app. No APK os arquivos já vêm embutidos: não registrar o service worker.
2. **Armazenamento.** Trocar o IndexedDB por SQLite cifrado com a chave no Keystore (só `db.ts` muda) e guardar ali também o token de renovação.
3. **Permissões** (`AndroidManifest.xml`): `INTERNET`, `POST_NOTIFICATIONS` (Android 13+, pedida na primeira vez), `SCHEDULE_EXACT_ALARM` ou `USE_EXACT_ALARM` para lembrete na hora, `RECEIVE_BOOT_COMPLETED` para reagendar depois de reiniciar, `CAMERA` para a foto, `RECORD_AUDIO` para a voz. Intenções `tel:` e `sms:` já funcionam por link.
4. **Notificações.** Lembretes locais agendados a partir das tarefas guardadas, com a mesma `tag` do push para não tocar duas vezes; push pelo Firebase (projeto, `google-services.json`, registro do token do aparelho na API); canal próprio para emergência. Envio da fila em segundo plano (tarefa periódica) para ela sair com o app fechado.
5. **Versão.** Criar `/app/version` e a recusa `app_outdated` no servidor; enviar `X-App-Version`; página `/app` com o download.
6. **Assinatura.** Gerar uma chave (`keytool`), guardá-la com cópia fora do repositório, configurar `signingConfigs` no Gradle e gerar com `./gradlew assembleRelease` (ou `bundleRelease`). A mesma chave em toda versão, senão o aparelho recusa a atualização. Registrar o desenvolvedor no Google antes de lançar (contrato 11.2).
7. **Teste em aparelho real** com o roteiro "Pronto quando" da spec 15: modo avião com fechar e reabrir, atualização do APK com fila, lembrete que não toca duas vezes.

## Ajustes do front vindos da 8.1 (Reposição: `api/supplies.ts`, tela `/reposicao`, "Está acabando", Caixa e fila)

Regras e decisões em `08-reposicao.md` (seção 8 é o que ficou). Aqui, só o que a tela precisa.

### Rotas

Base `/api/v1/patients/{patientId}/supplies`. Todas respondem o `Supply` abaixo, salvo o `GET` (lista) e o `DELETE` (204).

| Função do front | Método e rota | Corpo |
|---|---|---|
| `getSupplies(patientId)` | `GET` | |
| `saveSupply(patientId, draft)` novo | `POST` | `{id, title, quantity?, notes?, urgent, medicationId?, createdAt?}` |
| `saveSupply(patientId, draft)` edição | `PUT /{id}` | `{title, quantity?, notes?, urgent, version}` |
| `claimSupply(patientId, id)` | `POST /{id}/claim` | vazio |
| `completeSupply(patientId, id)` | `POST /{id}/complete` | vazio |
| `undoSupply(patientId, id)` | `POST /{id}/undo` | vazio |
| `releaseSupply(patientId, id)` (nova: "Não vou conseguir") | `POST /{id}/release` | vazio |
| `removeSupply(patientId, id)` | `DELETE /{id}` | |

- As funções de um item passam a receber `patientId` (a spec 13 só tinha o `id`).
- `id` do item novo é criado no aparelho (UUID v7), como nos registros. `createdAt` é a hora do toque; sem ele vale a do servidor.
- `POST` responde **201** no item novo e **200** quando o `id` já tinha sido enviado ou o nome já estava na lista. Neste último vem `alreadyListed: true` e o item devolvido é o que **já existia** (outro `id`): mostrar "Fralda G já está na lista." e trocar o item local pelo devolvido. O que foi digitado entra só nos campos que estavam vazios; marcar Urgente torna o existente urgente.
- "Está acabando" (no remédio do Plano): o mesmo `POST`, com `medicationId` (id do item do plano) e `title` com o nome do remédio. 200 com `alreadyListed` → "Já está na Reposição.".
- Limites: `title` 1 a 80, `quantity` até 40, `notes` até 500. Campo vazio ou só com espaços conta como não informado.

### `Supply`

```ts
type Claim = { id: string; name: string; at: string }
type Supply = {
  id: string
  patientId: string
  title: string
  quantity?: string
  notes?: string
  urgent: boolean
  medicationId?: string
  status: 'open' | 'claimed' | 'done' | 'removed'
  claimedBy?: Claim              // quem assumiu; continua depois de "Chegou"
  doneBy?: Claim                 // quem marcou "Chegou"
  createdBy: { id: string; name: string; via: 'form' | 'assistant' }
  createdAt: string
  version: number                // devolver no PUT
  alreadyListed?: boolean        // só na resposta do POST
}
```

`GET` traz os abertos, os assumidos e os concluídos dos últimos 7 dias, já na ordem da tela: os que faltam primeiro (urgentes antes, depois os mais antigos), concluídos por último. Removido nunca vem na lista.

### Permissões (conferidas no servidor)

| Ação | Responsável | Cuidador | Familiar |
|---|---|---|---|
| Ver a lista | sim | sim | sim |
| Adicionar, "Está acabando" | sim | sim | sim |
| "Eu compro", "Chegou" | sim | sim | sim |
| Soltar ("Não vou conseguir") | só quem assumiu | só quem assumiu | só quem assumiu |
| Desfazer | só quem fez o passo, até 1 min | idem | idem |
| Editar, Remover | sempre | só o item que pediu | só o item que pediu |

Na tela: mostrar **Editar** e "Remover" quando `createdBy.id` é a pessoa ou ela é responsável; "Não vou conseguir" quando `claimedBy.id` é a pessoa e o item está `claimed`. Não há exigência de turno. Quem não é membro (ou saiu) recebe 404 em tudo.

### Estados do item

`open` → `claimed` ("Eu compro") → `done` ("Chegou"). "Chegou" vale também direto de `open`. `claimed` → `open` ao soltar ou desfazer. `open`/`claimed` → `removed` (sai da lista). Depois de `done` ou `removed`, o mesmo nome cria item novo.

Desfazer volta **o último passo da própria pessoa**: de `done` para `claimed` (se alguém tinha assumido) ou `open`; de `claimed` para `open`. O servidor aceita até 1 minuto depois do toque; a tela mostra o botão por 8 s. Não repetir o pedido de desfazer sozinho depois de falha de rede: um segundo pedido pode desfazer também o passo anterior.

### Erros (`code`)

| HTTP | `code` | Quando | O que mostrar |
|---|---|---|---|
| 400 | `validation` | nome vazio, texto longo, `medicationId` que não é remédio do plano | a mensagem do servidor |
| 403 | `forbidden` | editar ou remover item de outro; soltar o que outro assumiu | a mensagem |
| 404 | `not_found` | item ou paciente inexistente; sem acesso | "Não consegui carregar a lista." |
| 409 | `already_claimed` | outra pessoa assumiu antes | a mensagem ("Carla já assumiu.") e recarregar |
| 409 | `item_closed` | o item já chegou ou foi removido | a mensagem e recarregar |
| 409 | `item_already_listed` | no `PUT`, o novo nome é o de outro item aberto | a mensagem ("Luvas já está na lista.") |
| 409 | `conflict` | `PUT` com `version` antiga, ou `POST` com um `id` já enviado e outro nome (o item gravado vem em `current`); nada a desfazer; desfazer "Chegou" quando o nome já foi pedido de novo | recarregar; no `PUT`, reabrir o formulário com `current` |
| 409 | `undo_expired` | passou 1 minuto | "O prazo para desfazer acabou." |
| 409 | `consent_required` | paciente sem consentimento ativo (a lista continua visível) | a mensagem |
| 409 | `id_in_use` | o `id` já foi usado por outra pessoa ou paciente | gerar outro `id` e tentar de novo |

Repetir "Eu compro" já dado pela própria pessoa (em item removido, `item_closed`), "Chegou" já dado por qualquer um, soltar item aberto e remover item removido respondem sucesso sem mudar nada.

### Caixa de entrada

- Aviso `kind: "supply_item"`, título "Reposição urgente", detalhe com o nome do item, `link: "/reposicao"`, `pending: false`, `alert: false`, `subjectId` com o id do item. Sai para todos os membros, menos quem pediu ou marcou urgente. Item sem urgência não gera aviso: entra como uma linha do resumo das 20 h ("Itens novos na Reposição: 2.").
- `actions: ["buy", "arrived"]` ("Eu compro" e "Chegou"), pelo `POST /inbox/{id}/actions` de sempre. A resposta traz `outcome` ("Você assumiu às 10:02" ou "Você marcou que chegou às 10:05") e o aviso sai da lista de abertos de quem tocou. `buy` pode responder 409 `already_claimed`.
- O aviso sai sozinho com "Chegou" ou remoção, e volta se o "Chegou" for desfeito. Não há desfazer pela Caixa (`/inbox/{id}/undo` responde `action_not_available`): desfazer é na tela da Reposição.
- Push: "Item urgente na Reposição: {apelido}", sem o nome do item.

### Offline (fila `/sync/outbox`)

Entram na fila: **adicionar** (inclusive "Está acabando"), **"Eu compro"** e **"Chegou"**. Editar, soltar, desfazer e remover pedem internet ("Precisa de internet."); desfazer o que ainda não foi enviado é tirar o item da fila.

| O quê | `kind` | `operation` | `payload` |
|---|---|---|---|
| Adicionar | `supply` | `create` | o corpo do `POST`, com `createdAt` (hora do toque) |
| "Eu compro" | `supply` | `update` | `{id, action: "claim", at}` |
| "Chegou" | `supply` | `update` | `{id, action: "complete", at}` |

- `at` é a hora do toque e vira `claimedBy.at` ou `doneBy.at`. Hora à frente da do servidor vale como a do servidor; hora anterior à criação do item vale como a da criação.
- "Eu compro" ou "Chegou" sobre um item criado offline usa o mesmo `id` do `create` e `dependsOn` apontando para ele. Se o nome já estava na lista do servidor, o `create` volta `accepted` se juntou algo (quantidade, observação, urgente) e `duplicate` se não trouxe novidade; nos dois casos os passos seguintes caem no item que existia; depois do envio, recarregar a lista (`/sync/changes`) e trocar o item local pelo do servidor.
- Resultado por item: `accepted`, `duplicate` (reenvio; tratar como enviado) ou `rejected` com `code` e `message` (os da tabela de erros; os mais comuns são `already_claimed`, `item_closed` e `consent_required`; em `conflict` vem também `current`, o item gravado). O recusado fica em `/envios` com o motivo, como os registros.
- Quem foi removido do cuidado ainda envia o item novo e o "Chegou" que tocou **antes** da remoção; o que tocou depois volta `rejected` com `forbidden`. O "Eu compro" de quem foi removido não vale: volta `duplicate` e o item segue aberto.
- `GET /sync/changes` ganhou `supplies`: sempre a lista inteira (a mesma do `GET`), com ou sem `cursor`. Substituir a lista guardada; o que não veio saiu (removido ou concluído há mais de 7 dias). Com `accessRemoved: true` vem vazia.

### Assistente

- Cartão `saved` com `kind: "supply"`: `title` é o nome do item; `detail` começa por "Pedido na Reposição", "Você vai comprar", "Chegou" ou "Já estava na Reposição; juntei o que você disse", seguido de quantidade, observação e "urgente". Marcar "via assistente" como nos registros; **Desfazer** é o `POST .../messages/{id}/undo` de sempre (prazo de 24 h; pode responder `conflict` se o item mudou depois, ou se era um item que já existia).
- Remover pelo assistente chega como cartão `kind: "confirm"` (`tool: "propose_supply_removal"`, título "Remover da Reposição", antes com o item, depois "Fora da lista"), confirmado ou cancelado pelos endpoints de proposta; sem permissão, `kind: "no-permission"`.
- Fonte das consultas: `{label: "Reposição", to: "/reposicao"}`.
- Depois de um cartão `supply` ou de uma confirmação de remoção, recarregar a lista se a tela estiver aberta.

### Exportação

`GET /patients/{id}/export` ganhou `supplies` (todos os itens, inclusive concluídos e removidos).

## Front ligado às faltas fechadas, como ficou

O front passou a usar o que a seção "Faltas da API fechadas depois da 7.2" descreve (commit `333e977`).

**O que mudou**

- **Id do aparelho na criação** (`api/intent.ts`, `createOnce`): item do plano, contato, turno ou série, convite e paciente mandam `id`. A intenção é o conteúdo do formulário: salvar de novo o mesmo conteúdo depois de uma queda repete o id; mudar o conteúdo gera outro. `id_in_use` num reenvio vira "Isso já tinha sido salvo e foi apagado depois. Confira antes de salvar de novo."; a tentativa seguinte usa outro id.
- **Convite:** a criação reenviada que volta sem código chama `resend` e mostra o link dele. Se o convite já foi cancelado ou respondido, o `resend` recusa ("Este convite não vale mais.") e a tela não mostra convite pronto; criar de novo faz outro.
- **Registro com outro conteúdo:** no `409 conflict` de um lançamento, a folha reabre com o que ficou gravado, em modo de correção (pede o motivo), com a mensagem do servidor. Se o gravado foi desfeito, avisa e pede para abrir de novo. Em `/envios`, o item recusado por `conflict` mostra o gravado e "Corrigir com o que você registrou" (um `PUT` com o motivo; depois o item sai da fila).
- **Cartão "sem permissão":** nada mudou na tela; `resolved: "sent"` vem do servidor.
- **"Sem cuidador fixo":** quarta opção de "Precisa de companhia" na Ficha. Grava `noCoverage: true` com `coverage: []`; as outras opções gravam `noCoverage: false`.
- **Convite aberto por quem já entrou:** `declined` tem título próprio ("Você recusou este convite"). `alreadyMember` vem da API: a leitura vai com o token e, sem o campo na resposta, renova a sessão e repete. O contorno por nome saiu.
- **Série:** "Confirmar" num dia de série, na Escala, pergunta "Só este turno" ou "Este e os próximos" (`scope` no corpo). Na Caixa, `confirm_following` aparece como "Confirmar este e os seguintes".
- **`hadShift`:** o familiar que já cuidou vê "Passagem de turno" no menu; a lista de pacientes é lida de novo quando ele inicia um turno.
- Lista de relatórios e mensagem de `consent_required`: nada a mudar; conferidos contra a API.

**Ainda falta**

- Com "Sem cuidador fixo", o painel da Escala diz "Todos os horários têm alguém." (a Escala não lê a ficha).
- `POST /patients` não manda `noCoverage`: o cadastro não tem o campo; fica para a Ficha.
- O reenvio de um item do plano excluído ou de um turno cancelado, com o mesmo conteúdo e na mesma sessão, recebe 201 com o que foi apagado: a tela fecha como se tivesse criado.
- Em `/envios`, "Tentar de novo" continua no item recusado por `conflict`, onde só repete a recusa.

## Pendências do offline fechadas

Três faltas da API anotadas na 7.2 foram fechadas no servidor. O que muda no front:

- **"Foi engano" antes de o primeiro envio completar.** O reenvio do disparo (mesmo `id`, mesmo autor) com `closed: {outcome: "mistake", at}` agora encerra a emergência, mesmo que o primeiro pedido já a tenha aberto no servidor. A resposta traz `closed`, com `at` na hora do servidor, e a família recebe o "encerrada" de sempre. O front só precisa reenviar o disparo com `closed` e confiar na resposta: se vier com `closed`, tirar a tela de emergência aberta; se vier sem (outra pessoa pediu ajuda depois, ou o alarme tocou de novo), a emergência segue aberta e a tela a mostra. O "Foi engano" repetido com rede deixa de ser necessário.
- **Registro de item do plano que mudou.** Registro enviado com `planVersion` anterior a uma alteração, suspensão ou exclusão do item já em vigor quando ele chega é aceito e volta com `flags: ["planChanged"]`: na fila, `outcome: "flagged"`; na rota direta, no próprio registro. Vale também para a dose dada antes da mudança. O front precisa mandar `planVersion` (a do `CarePlan` que estava no aparelho) em todo registro de tarefa do plano e mostrar "Para conferir: o plano mudou" no item marcado. O responsável recebe o aviso "Registro com plano antigo".
- **`current` no item recusado da fila.** O resultado `rejected` com `code: "conflict"` traz `current`, o que está gravado (registro ou item da Reposição), como a rota direta. O `GET` que o app fazia para buscar o registro pode sair; nos outros códigos o campo não vem.

## 8.1 (front), como ficou

A tela de Reposição e o que a seção "Ajustes do front vindos da 8.1" pedia, mais as três "Pendências do offline fechadas" e as sobras de "Front ligado às faltas fechadas".

**O que entrou**

- `api/supplies.ts`: `getSupplies`, `addSupply`, `editSupply`, `claimSupply`, `completeSupply`, `undoSupply`, `releaseSupply`, `removeSupply`. A criação usa `createOnce` (id e hora uma vez por intenção); o `PUT` leva `version`.
- `pages/app/supplies/`: tela `/reposicao`, no menu dos três papéis, depois de Tarefas. Lista do que falta (urgente com ícone e texto), um botão por linha ("Eu compro"; no item assumido, "Chegou"), "Concluídos" recolhidos, "Nada faltando." no vazio. O nome abre o detalhe: campos, quem pediu ("via assistente" quando for o caso), quem vai comprar, "Chegou" no item sem dono, "Não vou conseguir" para quem assumiu, **Editar** e "Remover" para quem pediu e para o responsável.
- "Eu compro" e "Chegou" mostram **Desfazer** por 8 s; o servidor aceita até 1 minuto e a recusa (`undo_expired`) aparece com a mensagem dele. O pedido de desfazer não é repetido sozinho.
- Nome repetido: a resposta com `alreadyListed` vira o aviso "Fralda G já está na lista." e a lista mostra o item que existia. Sem rede, o aviso sai quando o nome já está na lista guardada no aparelho (o item novo vai para a fila e o servidor junta os dois). `already_claimed` e `item_closed` mostram a mensagem do servidor e recarregam. `conflict` no `PUT` mantém o formulário aberto, já com o que ficou gravado (`current`).
- **"Está acabando"**: botão no detalhe do remédio, no Plano, para qualquer membro (`plan/RunningLow.tsx`), depois de "Editar" e "Suspender" do responsável. Cria com `medicationId` e o nome do remédio; se já estava, "Já está na Reposição.". A confirmação usa o `InlineNotice` com `done` (ícone de feito, não o de alerta).
- **Caixa de entrada**: `supply_item` com as ações `buy` ("Eu compro") e `arrived` ("Chegou"); o corpo do aviso leva a `/reposicao`. `already_claimed` e `item_closed` aparecem como os outros avisos de "já resolvido".
- **Assistente**: o cartão `saved` de `kind: "supply"` e a proposta `propose_supply_removal` usam os cartões que já existiam; o desfeito da Reposição diz "Desfeito".

**Offline**

- A fila ganhou o tipo `supply`: criar (`create`, com `createdAt`), "Eu compro" e "Chegou" (`update`, `{id, action, at}`). O passo sobre um item criado sem rede leva `dependsOn` com o id do envio da criação. `OutboxItem` passou a ter `operation` e `dependsOn`.
- A lista fica guardada (`/patients/{id}/supplies`), também pela `supplies` de `/sync/changes` ao abrir o app e ao reconectar. O que espera envio aparece na lista como "aguardando envio"; o item novo de nome repetido não aparece duas vezes.
- Desfazer um passo que nunca saiu do aparelho só o tira da fila. O passo já tentado e ainda na fila (pedido enviado, resposta perdida) espera o envio e então pede o desfazer ao servidor; sem rede, "Precisa de internet."; com rede e o envio falhando, "Ainda não foi enviado. Tente de novo.". Editar, soltar e remover respondem "Precisa de internet.". O item que ainda espera envio não oferece editar nem remover.
- Recusa definitiva fica em `/envios`, tipo "Reposição", com o motivo. `dependency_rejected` só é recusa definitiva quando o envio de que o passo depende foi recusado de verdade no mesmo lote: se ele teve `internal_error` (ou ficou sem resposta), os dois continuam na fila e são tentados de novo (`offline/sender.ts`).

**Pendências do offline fechadas**

- **"Foi engano" com o envio pendurado**: o reenvio já levava o encerramento; agora o servidor encerra. A tela deixou de trazer de volta a emergência encerrada no aparelho enquanto o reenvio não sai (`getActiveEmergency`). Quando o envio levou o encerramento, a faixa diz "Emergência das HH:mm encerrada como engano. A família foi avisada.", e não "enviada às". O trecho de "7.4, como ficou" que diz que esse reenvio com `closed` não encerra a emergência (e pede um segundo "Foi engano" com rede) deixou de valer.
- **`planVersion`**: os registros de tarefa do plano já iam com ela, pela rota e pela fila. O registro que volta com `flags: ["planChanged"]` mostra "para conferir: o plano mudou", junto das outras marcas.
- **`current` na recusa da fila**: fica guardado no item recusado e `/envios` mostra o gravado a partir dele; o `GET` do registro saiu.

**Sobras fechadas**

- Escala: o painel de horários vagos diz "Nenhum horário vago." (vale com e sem "Sem cuidador fixo"; a Escala continua sem ler a ficha).
- Cadastro de paciente: "Precisa de companhia" com "O dia todo" e "Sem cuidador fixo"; vai `noCoverage` no `POST /patients`. As faixas continuam só na Ficha.
- `/envios`: item recusado por `conflict` não oferece "Tentar de novo".
- Turno: o reenvio que devolve o turno já cancelado mostra "Isso já tinha sido salvo e foi apagado depois. Confira antes de salvar de novo." e mantém o formulário; a tentativa seguinte usa outro id (`createOnce` com `isGone`).
- `createOnce`: a intenção vale 2 minutos. Dentro da janela, salvar o mesmo conteúdo de novo é reenvio (mesmo id); passada a janela, é outra criação, com id novo. Vale para todas as criações que o usam (paciente, turno, remédio, rotina, contato, convite, Reposição).
- Convite recusado: a página diz "Este convite foi recusado" (o link abre para qualquer pessoa).
- O aviso de desfazer (`UndoToast`), no celular, fica abaixo da faixa de estado quando ela está à vista (posicionamento por âncora do CSS; navegador sem suporte mantém a posição antiga).

**Faltas da API**

- `POST /patients/{id}/plan/medications` (e `/routines`) reenviado com o `id` de um item já excluído responde 201 com o item como `status: "active"`, sem `deletedAt` nem outra marca. O front não tem como saber que foi apagado: o formulário ainda fecha como se tivesse criado. Quando a API passar a responder `id_in_use`, as duas telas já mostram a mensagem do item apagado e a tentativa seguinte cria com outro id (conferido com resposta simulada).

**Não exercitado em execução**

- Os cartões `claim_supply` e `complete_supply` do assistente (só o `saved` de criação e a proposta de remoção foram vistos na tela).
- Na Reposição, os erros `id_in_use`, `consent_required` e `item_already_listed`: aparecem no formulário com a mensagem do servidor, pelo caminho comum de erro (`id_in_use` num reenvio vira a mensagem do item apagado, pelo `createOnce`).

**Ficou de fora**

- "Está acabando" no detalhe da tarefa (pergunta 2 da spec 03, em aberto): só no Plano.
- A lista não busca sozinha de tempos em tempos: recarrega a cada ação, ao voltar para a aba (`visibilitychange`), ao reconectar e quando a fila muda.

## 7.3, como ficou

Nada foi publicado nem contratado. O roteiro do dono é `deploy/README.md`.

**O que entrou**

- **Site na mesma origem** (`Hosting/StaticSite.cs`): a API serve `wwwroot` (o `dist` do front). Caminho sem extensão, por GET, fora de `/api`, `/r` e `/health`, abre o `index.html`; o resto segue o roteamento, então rota inexistente da API continua 404 em `problem+json`. `assets/` (nome com hash) sai com cache de um ano, imutável; `index.html`, `sw.js` e o resto, `no-cache`. Todo arquivo do site leva `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy` e a CSP `default-src 'self'; style-src 'self' https://fonts.googleapis.com; font-src https://fonts.gstatic.com; img-src 'self' blob:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'`, sem `unsafe-inline`: o front atual cumpre (conferido num navegador, com login, as telas e o service worker). HSTS fica no Caddy.
- **CORS** (`Hosting/AppCors.cs`): só `Cors:Origins` (vírgulas; padrão `https://localhost`, a origem do app Android). Expõe `Content-Disposition`.
- **Proxy** (`Hosting/TrustedProxies.cs`): `X-Forwarded-For` e `X-Forwarded-Proto` só valem vindos de `Proxy:Known` (endereços ou redes) ou da própria máquina. No compose é a rede interna.
- **Limite por endereço** (`Common/AddressLimit.cs`): o do link público (30 por minuto) virou classe comum e passou a valer também para cadastro, login e nova senha (pedido e confirmação): 20 por minuto, `Auth:RequestsPerMinute`, 429 `rate_limited`.
- **Partida segura** (`Hosting/ProductionSettingsCheck.cs`): fora de Development a API não sobe sem `ConnectionStrings:Zelar` (ou com a senha `zelar_dev`), sem `App:WebUrl` em https, sem `DataProtection:KeysPath` ou sem `Files:Path`; a mensagem diz o que falta, sem valor. A chave dos links segue conferida em `ReportLinkTokens`. Os testes tiram essa conferência (`ApiFactory`), porque o banco deles tem a senha de desenvolvimento.
- **Chaves guardadas** (`Hosting/PersistedKeys.cs`): o token de acesso é assinado pelo Data Protection; a "chave de assinatura do token" é a pasta `DataProtection:KeysPath` (volume), sem cifra em disco.
- **Serviços simulados:** o aviso de subida de e-mail e SMS passou a ser de nível erro. Fora de Development, com o e-mail simulado, `POST /auth/password-reset` responde 503 `email_unavailable` (`00-arquitetura.md`, `01-acesso.md`). O SMS simulado só avisa: a emergência continua tocando no app.
- **E-mail fora do pedido** (`Common/EmailQueue.cs`): cadastro e nova senha põem o trabalho numa fila em memória e respondem; `EmailDispatcher` envia e, no desligamento, ainda tenta por até 5 s o que ficou. Na nova senha, a busca da conta e a gravação do pedido também vão para a fila: o pedido responde 202 sem tocar no banco. Um link de nova senha por conta por minuto; pedido repetido antes disso responde igual e não gera outro. Não foi para a fila de envios do banco (`Delivery`) porque ela é presa a um item da Caixa e porque o corpo leva o link secreto, que hoje só existe no banco como hash. Falha de envio é registrada (só o tipo) e não é repetida.
- **Uma instância:** a rodada do laço pega uma trava consultiva do PostgreSQL (`ScheduledJobs.RunAloneAsync`); duas instâncias não rodam a mesma rodada juntas, e a que ficou de fora registra erro. Não impede a segunda instância de existir.
- **Log:** `appsettings.json`, comum a todo ambiente, para valer também em `Staging` (linha única, sem escopos, ASP.NET e EF em `Warning`; em desenvolvimento isso tira do console os comandos do EF); o middleware de arquivos estáticos fica em `Warning` no código, porque escreve o caminho e uma linha por arquivo servido.
- **Empacotamento:** `Dockerfile` (front com Node 22, API e pacote de migrações com o SDK 11, imagem final com o runtime, usuário `app`, `/data` para arquivos e chaves), `.dockerignore`, e `deploy/`: `docker-compose.yml` (app, PostgreSQL 17, Caddy; só o Caddy publica porta), `docker-compose.ensaio.yml` (portas presas a `127.0.0.1`), `Caddyfile` (HSTS e `nosniff` em toda resposta; `/r/*`, `/convite/*` e `/api/v1/invitations/*` fora do log de acesso; log sem cabeçalhos), `.env.example`, `migrar.sh` (cópia local do banco e `./migrate`, o `dotnet ef migrations bundle` que vai na imagem), `backup.sh` (gpg por chave pública, comando de envio configurável, 7 dias na máquina e 30 no destino, funciona com a API parada), `restaurar.sh` (pede `RESTAURAR`, recria o esquema antes de restaurar, aceita `.tar.gpg`, `.tar` decifrado e `.dump`), timer do systemd. Contêineres com teto de memória e imagens base com a versão fixada.

**Testes novos:** `StaticSiteTests`, `ProductionSettingsTests`, `TrustedProxiesTests`, `SingleInstanceTests`, `RepositorySecretsTests` (varre os arquivos do git atrás de formatos de chave e de `.env`).

**Ensaiado em execução** (máquina de desenvolvimento, domínio `localhost`): está descrito no fim de `deploy/README.md`, com a lista do que não foi testado.

**Ficou de fora**

- "Reinício no meio do laço não duplica aviso" e "arquivo sobrevive a nova versão" (testes pedidos na 7.3) não ganharam teste novo. Do primeiro, o que há são os testes de "o job rodado duas vezes não repete" de cada tipo de aviso; **não há teste de uma rodada interrompida no meio**. O segundo é o volume `/data`, visto no ensaio de restauração.
- A fonte vem do Google (`fonts.googleapis.com`): entrega o IP de cada pessoa ao Google e não funciona offline. Hospedar a fonte no próprio site é mudança do front, para depois; a CSP perde então as duas exceções.
- Memória dos testes: um filtro de cerca de 350 testes ocupa perto de 800 MB, patamar que já existia antes da 7.3.
- O prazo de 1 h do link de nova senha conta de quando a fila o grava, instantes depois do pedido.
- Alarme automático para o laço parado: o `/health` só olha a API e o banco. O roteiro manda olhar o log.
- Cifra das chaves do Data Protection em disco.
- A fila de e-mails não sobrevive a uma queda nem repete o envio que falhou.
- O limite por endereço em IPv6 é por endereço, não por /64 (já anotado em `10-relatorios.md`).

## Endurecimento da sessão, como ficou

Dois pontos fracos fechados, no back-end e no front. Regras em `01-acesso.md` (R3, R4a, R4b, R4c). Migração `SignInFailures` (tira `FailedAttempts` e `LockedUntil` de `Users`, cria a tabela).

**Token fora do `localStorage`**

- **Site:** o token de renovação vive só no cookie `zelar_refresh` (`HttpOnly`, `Secure` fora de Development, `SameSite=Strict`, `Path=/api/v1/auth`), que o script da página não lê. O token de acesso fica só na memória da página. No `localStorage` fica só quem é a pessoa (`zelar-user`: id, nome, e-mail, telefone), que é o que deixa o app abrir sem rede. Nada de token em `localStorage`, `sessionStorage` ou IndexedDB.
- **Abrir e recarregar:** havendo pessoa guardada, o primeiro pedido à API renova pelo cookie (`POST /auth/refresh` sem corpo) e segue. Sem rede a renovação falha como falta de rede, a sessão fica e as leituras guardadas respondem; quando a rede volta, a fila renova e envia.
- **Pedido forjado:** além do `SameSite=Strict`, renovar e sair pelo cookie só valem em pedido da página do próprio site (`RefreshCookie.cs`): o navegador atual diz isso em `Sec-Fetch-Site: same-origin`; para o que não manda esse cabeçalho (antigo, ou página aberta por HTTP pelo IP da rede), vale `Origin` com o mesmo endereço do `Host`. Fora disso, 403. A comparação é de host e porta, não do esquema, porque atrás do proxy o pedido pode chegar à API por HTTP. O proxy do Vite passou a manter o `Host` da página (`changeOrigin: false` em `vite.config.ts`); o proxy da publicação tem de fazer o mesmo (o Caddy faz).
- **App Android:** escolhe o modo antigo com o cabeçalho `X-Refresh-Token: body` ao entrar e ao cadastrar, e manda `{refreshToken}` no corpo de renovar e de sair. Nesse modo não há cookie. Na renovação quem decide é de onde o token veio: o que chegou pelo cookie volta só no cookie, mesmo que o pedido traga o cabeçalho; uma página do site não consegue trocar o cookie por um token legível. O front ainda não tem esse modo: entra com o embrulho do APK (7.4).
- **Sair:** `POST /auth/sign-out` passou a ser anônimo e sem corpo no site: revoga a cadeia do token do cookie e apaga o cookie. O aparelho é limpo antes, como na 7.4. Sem alcançar o servidor (sem rede), a pessoa sai do aparelho assim mesmo e fica a marca `zelar-sign-out-pending`: ao abrir o app e quando a rede volta, a saída é refeita. Enquanto isso o cookie ainda existe, mas sem pessoa guardada o app não renova.
- **Sessão derrubada** (renovação recusada com 401 ou 403): a pessoa guardada é apagada e os dados do aparelho ficam para a mesma conta voltar, como antes.
- **Duas abas:** dividem o cookie; entrar, renovar e sair passam um por vez entre abas (`api/lock.ts`, trava `zelar-session-turn`) e cada aba guarda o seu token de acesso. A saída pendente confere a marca já na vez e o pedido dela é abortado em 5 s antes de a vez passar: a resposta atrasada de uma saída não apaga o cookie de quem entrou em seguida, e não saem dois pedidos de saída juntos. Se a resposta da renovação for de outra conta (duas abas trocaram de conta ao mesmo tempo), a aba encerra a sessão em vez de mudar de conta.
- **Service worker:** não mudou. Ele não toca em `/api`, e o cookie só acompanha `/api/v1/auth`.
- **Quem já tinha sessão:** a chave antiga `zelar-session` é apagada ao abrir o app e a pessoa entra de novo; os dados guardados no aparelho, inclusive a fila, ficam para ela. O token antigo não é revogado no servidor: vence sozinho em até 30 dias, sem ninguém que o tenha.

**Bloqueio por senhas erradas** (01, R3)

- Já existia por conta (5 erros, 15 min), mas e-mail sem cadastro nunca bloqueava: o bloqueio revelava se a conta existia. Agora conta pelo e-mail digitado, com ou sem conta, numa tabela que guarda o HMAC do e-mail (chave derivada de `Reports:LinkKey`, que já é obrigatória para a API subir; não é anonimização). Vale para entrar: o cadastro continua respondendo `email_taken`; valores em `Auth:MaxFailedSignIns` e `Auth:SignInLockMinutes`.
- A tela de entrar mostra a mensagem do servidor: "Muitas tentativas. Tente de novo em 15 min."
- O limite de 20 pedidos por minuto por endereço continua valendo antes.

**Testes:** `SessionCookieTests`, `AuthTests.Lock.cs` e os ajustados em `AuthTests`. Pela tela, o roteiro de fumaça da sessão (fora do repositório).

**Mudou para quem usa a API**

- `Session` sem `refreshToken`, salvo no modo do app. `sign-out` não exige mais token de acesso; antes recusava (sem efeito) o token de renovação de outra conta, agora quem tem o token o encerra.
- `too_many_attempts`: a mensagem diz "15 min." e também vale para e-mail sem conta.

**Anotado**

- Quem conhece o e-mail de alguém consegue mantê-lo bloqueado com 5 erros a cada 15 min, de vários endereços. É o custo do bloqueio por conta; as sessões abertas continuam, e a nova senha por e-mail libera. O segundo fator e a confirmação de e-mail são outra tarefa.
- Se a resposta de uma renovação se perde (aba fechada ou rede caindo no meio), o cookie fica com o token já trocado e a próxima renovação derruba a sessão. Já era assim com o `localStorage`. Uma tolerância curta para o token recém-trocado resolveria; não foi feita.
- O 401 da renovação não apaga o cookie morto (o tratamento de erros limpa os cabeçalhos da resposta); ele some ao entrar de novo, ao sair ou ao vencer.
- O cookie não leva o prefixo `__Host-`, que exigiria `Path=/` e o mandaria em todo pedido; sem ele, um subdomínio irmão comprometido poderia gravar um cookie de mesmo nome (`01-acesso.md`, "Anotado para depois").
- O cookie tira do script injetado o token de renovação, não o uso da sessão enquanto a página está aberta (ele pode pedir um token de acesso de 15 min). A defesa disso é a CSP.
- As respostas com token saem com `Cache-Control: no-store`.
- Fora de desenvolvimento a API não pode ser exposta por HTTP puro: o navegador descarta o cookie `Secure` e a sessão some ao recarregar (`deploy/README.md`, seção 9).
- Entrar e cadastrar não conferem `Origin`: não agem por cookie, e o corpo em JSON de outra origem já esbarra no CORS.

## Segundo fator e e-mail confirmado, como ficou

Os dois pontos que o endurecimento da sessão deixou anotados. Regras em `01-acesso.md` (R5a, R5b). Migração `TwoFactorAndConfirmationResend` (tabela `TwoFactors`, coluna `Users.ConfirmationsSentAt`).

**Segundo fator (verificação em duas etapas), opcional por conta**

- **Sem fornecedor e sem dependência no back-end:** código de aplicativo autenticador (TOTP). O cálculo é um HMAC e cabe em `Modules/Auth/Totp.cs`, conferido pelos vetores da RFC 6238; a base 32 da chave, pelos da RFC 4648.
- **Arquivos:** `Totp.cs` (o código), `TwoFactorCodes.cs` (segredo cifrado, conferência, códigos de recuperação, pedido do segundo passo), `TwoFactorEndpoints.cs` (as rotas). O `AuthEndpoints.cs` só ganhou o desvio no entrar e perdeu a confirmação de e-mail, que foi para `EmailConfirmation.cs`; a revogação de todas as sessões virou `Sessions.RevokeAllAsync`, usada também pela nova senha.
- **Entrar em dois passos:** a senha certa devolve 202 com um `challenge` e nada mais. O estado entre os passos fica na linha `TwoFactors` da conta (hash do `challenge` e validade de 5 min): um por conta, apagado no primeiro acerto. Preferi isso a um token assinado sem estado porque só o estado no servidor garante o uso único.
- **Ativar pede a senha** (não estava no pedido): sem ela, quem pegasse a sessão aberta ativaria o segundo fator no próprio aplicativo e trancaria o dono do lado de fora, sem recuperação.
- **Ativação pendente vence em 10 min** e o código errado de `enable` conta no bloqueio: sem isso, a sessão roubada adivinharia por força bruta o código de um segredo pendente esquecido e trancaria o dono.
- **Tentativas:** o mesmo bloqueio de entrar (5 erros, 15 min, por e-mail). A senha certa de quem tem segundo fator não zera a contagem, senão cada login daria novas tentativas de código.
- **Sessões:** ativar e desativar revogam todas as renovações (o token de acesso já emitido vale até vencer, 15 min) e devolvem uma sessão nova a quem pediu (o token de acesso não diz de qual sessão veio, então "as outras" é "todas, menos a nova"). No site, a troca do cookie passa pela vez entre abas (`restartSession` em `api/session.ts`).
- **Auditoria:** a auditoria do sistema é por paciente. Ativar e desativar gravam uma entrada em cada paciente de que a pessoa é membro; a conta sem paciente não deixa entrada (fica o `EnabledAt`).
- **Front:** "Segurança" no menu da conta (`/seguranca`, `pages/app/security/`): situação, ativar (senha, QR e chave por extenso, primeiro código), códigos de recuperação mostrados uma vez (com "Copiar"), gerar novos e desativar (senha e código). Entrar ganhou o passo do código (`pages/auth/SignInCode.tsx`), que aceita também o código de recuperação. Sem rede a tela avisa e desabilita os botões; nada disso entra na fila.
- **Dependência nova no front: `uqr` 0.1.3** (MIT, sem dependências, ~80 kB no pacote), só para montar a matriz do QR; o desenho é um `<svg>` do próprio React, sem `innerHTML`, e a CSP não mudou. Escrever o codificador de QR à mão (Reed-Solomon, máscaras, versões) seriam centenas de linhas. A chave por extenso aparece sempre, abaixo do QR.

**Confirmação de e-mail obrigatória, por configuração**

- `Auth:RequireConfirmedEmail` (`REQUIRE_CONFIRMED_EMAIL` no `deploy/.env`), **desligada por padrão**: sem fornecedor de e-mail, ligada trancaria todos. Por isso a API se recusa a subir, fora de Development, com ela ligada e o e-mail simulado.
- Ligada, as rotas fora de `/auth` são marcadas (`RequireConfirmedEmail`, em `Program.cs`) e um middleware depois da autorização (`UseConfirmedEmail`) consulta a conta a cada pedido: confirmou, liberou na hora, sem esperar token novo. Custa uma leitura por chave primária por pedido, só com a exigência ligada. É middleware, e não filtro de rota, para a recusa vir antes da leitura do corpo (um filtro deixaria o pedido malformado receber 400 antes do 403).
- **A emergência fica de fora da exigência** (`AllowUnconfirmedEmail`): as rotas de emergência, a ficha de emergência e `GET /patients`. Conta antiga, já membro, não pode ficar sem pedir socorro. Na tela "Confirme seu e-mail", cada paciente da pessoa aparece com o botão de Emergência (`pages/app/emergency/HeldEmergency.tsx`), com a confirmação e a tela cheia de sempre.
- Reenvio: um por minuto e cinco por dia por conta.
- O cadastro com convite, com a exigência ligada, não aceita o convite: a pessoa confirma o e-mail e aceita depois.
- **Front:** qualquer resposta `email_unconfirmed` troca o app pela tela "Confirme seu e-mail" (`api/emailGate.ts`, `pages/auth/UnconfirmedEmail.tsx`), com "Já confirmei" (confere em `/auth/me`), "Reenviar e-mail" e "Sair". O endereço da página fica: confirmado, a pessoa segue de onde estava (inclusive na página do convite). O link do e-mail abre `/confirmar-email#token=...` (`pages/auth/ConfirmEmail.tsx`), que confirma, tira o código do endereço e, no mesmo navegador, já libera a tela. A fila do aparelho não trata `email_unconfirmed` como recusa definitiva: espera a confirmação.
- Em Development o e-mail simulado escreve o link no log da API; é de lá que o roteiro de fumaça o lê.

**Testes:** `TotpTests`, `AuthTests.TwoFactor.cs`, `AuthTests.TwoFactorSignIn.cs`, `ConfirmedEmailTests` e os novos de `ProductionSettingsTests`. Pela tela, o roteiro de fumaça do segundo fator e do e-mail (fora do repositório).

**Mudou para quem usa a API**

- `POST /auth/sign-in` pode responder 202 `{challenge}` em vez da sessão (só para a conta que ativou o segundo fator). O app Android precisa do segundo passo quando existir.
- `POST /auth/confirm-email/resend` é nova. Com a exigência ligada: 403 `email_unconfirmed` fora de `/auth`, e o `inviteCode` do cadastro não é aceito na hora.
- Nada muda para quem não ativa o segundo fator, com a exigência desligada.

**Anotado**

- Perdeu o celular e os códigos de recuperação: não há recuperação (`01-acesso.md`, "Anotado para depois"). É decisão do dono, e depende do fornecedor de e-mail.
- A conta sem paciente não alcança a tela de Segurança (o menu da conta só existe dentro de um cuidado).
- O segredo é cifrado com as chaves de `DataProtection:KeysPath`, que em disco não são cifradas (`deploy/README.md`, seção 9): protege do banco vazado sozinho, não de quem leva o banco e a pasta.
- Ao ligar a exigência num sistema em uso, as contas antigas sem confirmação caem na tela de confirmação no pedido seguinte, com a emergência ao alcance; nada é perdido, e a fila do aparelho espera (a emergência não: sai na hora).
- Com o tipo de conteúdo errado, o roteamento responde 415 antes da conferência do e-mail.
- O reenvio do e-mail de confirmação, publicado sem fornecedor e com a exigência desligada, responde 204 e o link vai só para o log (omitido): a tela que o chama só aparece com a exigência ligada.
