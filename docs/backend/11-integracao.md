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

7. `Session = { accessToken, refreshToken, user }`. Acesso de 15 min só na memória; renovação (30 dias, com rotação) em `localStorage` no site e em armazenamento seguro no Android.
8. 401: renovar **uma vez** e repetir. A renovação é única em voo, inclusive entre abas (`navigator.locks`): reusar um token já trocado derruba a cadeia (01, R4).
9. Renovação recusada: limpar a sessão e ir para `/entrar`, guardando a rota. Sem rede não é recusa: manter a sessão.
10. `getCurrentUser()` continua síncrono: `user` em cache (agora com `id`). Sair: POST sign-out, DELETE do aparelho de push, limpar cache.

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
2. **Token de renovação no `localStorage`** é legível por script injetado. 01 devolve no corpo. **Recomendo** manter com CSP estrita na v1; a alternativa é cookie `HttpOnly` no site, o que muda 01.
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
