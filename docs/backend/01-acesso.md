# 01 — Pessoas e acesso (tarefas 1.1 a 1.5)

Nomes e padrões: `00-arquitetura.md`. Regras: `../contrato-de-regras.md` (citado como Cx.y).

## 1. Escopo

- **Contrato:** seção 1; C9.5 (excluir); C10.7 (acesso removido); C14.1, C14.3 e C14.4 (propostas). C14.2 espera a verificação de contato.
- **Specs:** `../specs/09-paciente-e-consentimento.md` (contém a antiga 08); `../planejamento-telas.md` 6.9 (entrar e cadastro).
- **Front:** `frontend/src/api/auth.ts`, `patient.ts`, `people.ts`, `care.ts`.
- **Módulos:** `Auth`, `Patients`, `Team`.
- **Depende de:** 0.2 e 0.3 (erros, relógio, versão, auditoria).
- **Fica para depois:** plantão no convite, "Precisa de você" de turno e turnos vagos (3.2); avisos "aceitou" e "recusou" (4.1); fotos (2.5); assistente (5.x); relatórios e links (6.x).

## 2. Entidades

Todas com `Id` Guid v7; `?` marca nulo permitido.

| Entidade | Campos | Índices e restrições |
|---|---|---|
| `User` | `Name` string(120); `Email` string(254), minúsculas; `PasswordHash` (`PasswordHasher<User>`); `Phone` string(11), só dígitos; `TermsAcceptedAt`; `EmailConfirmedAt?`; `CreatedAt` | único `Email` |
| `RefreshToken` | `UserId`; `TokenHash`; `ExpiresAt`; `RevokedAt?`; `ReplacedById?` | único `TokenHash`; índice `UserId` |
| `SignInFailure` | `EmailHash` (HMAC-SHA256 do e-mail digitado, em minúsculas, tenha ele conta ou não; a chave é derivada de `Reports:LinkKey`); `Count` int; `ExpiresAt` | chave `EmailHash` |
| `PasswordReset` | `UserId`; `TokenHash`; `ExpiresAt`; `UsedAt?` | único `TokenHash` |
| `Patient` | `FullName`, `Nickname`; `BirthDate` date; `Street`, `Complement`, `City`; `HealthPlanName?`, `HealthPlanNumber?`; `Conditions`, `Allergies` text[]; `Mobility`, `Personality`; `WakeUp?`, `Bedtime?` time; `TimeZone` (`America/Sao_Paulo`); `PlanVersion` int, começa em 0 (usado a partir da 2.1, ver `02-plano.md`); `DeleteAt?`; `CreatedAt`, `CreatedByUserId`; `xmin` | índice `DeleteAt` onde não nulo |
| `CoverageWindow` | `PatientId`; `Days` int[] (0 = domingo); `From`, `To` time (`To <= From` cruza a meia-noite; `00:00` a `00:00` = 24 h) | índice `PatientId` |
| `Consent` | `PatientId`; `GivenAs` (`patient`, `curator`, `family`); `GivenByUserId`, `GivenByName`; `OnBehalfOf`; `GivenAt`; `Version` (`1.0`); `HealthData`, `AiProcessing`, `Photos` bool; `RevokedAt?`, `RevokedByUserId?`; `SupersededAt?` | único `PatientId` onde `RevokedAt` e `SupersededAt` nulos |
| `Membership` | `UserId`, `PatientId`; `Roles` flags; `Relation` string(30); `JoinedAt`; `RemovedAt?`; `LastRemovedAt?` | único (`UserId`, `PatientId`); índice `PatientId` |
| `Invitation` | `PatientId`; `Name`, `Relation`; `Roles`; `Contact` (e-mail minúsculo ou dígitos); `CodeHash` (hash do código aleatório de 256 bits); `CreatedByUserId` (quem criou ou reenviou por último); `SentAt`, `ExpiresAt`; `AcceptedAt?`, `AcceptedByUserId?`; `CanceledAt?`; `DeclinedAt?`, `DeclineNote?` | único `CodeHash`; único (`PatientId`, `Contact`) onde não aceito, cancelado nem recusado |

## 3. Endpoints

Base `/api/v1`; `{p}` = `/patients/{patientId}`. Permissões: `anônimo`, `conta` (qualquer autenticado), `membro` (`View`), `resp.` (`Edit` ou `ManageData`). Os erros `validation`, `unauthenticated`, `not_found`, `forbidden` e `conflict` seguem a arquitetura; a tabela lista os próprios.

### 3.1 Auth (1.1)

`Session` = `{accessToken, user}`; `user` = `{id, name, email, phone, emailConfirmed}`. O token de renovação não vem no corpo: vai no cookie `zelar_refresh` (R4a). Só quem pede com o cabeçalho `X-Refresh-Token: body` (o app Android) recebe `Session` com `refreshToken` e nenhum cookie.

| Método e rota | Permissão | Corpo | Resposta | Erros |
|---|---|---|---|---|
| POST `/auth/sign-up` | anônimo | `{name, email, phone, password, acceptedTerms, inviteCode?}` | 201 `Session` | `email_taken`, `invitation_invalid` |
| POST `/auth/sign-in` | anônimo | `{email, password}` | `Session` | 401 `unauthenticated`, `too_many_attempts` |
| POST `/auth/refresh` | anônimo | vazio (cookie) ou `{refreshToken}` | `Session` | 401; 403 `forbidden` (cookie vindo de outra origem) |
| POST `/auth/sign-out` | anônimo | vazio (cookie) ou `{refreshToken}` | 204, sempre | 403 `forbidden` (cookie vindo de outra origem) |
| POST `/auth/password-reset` | anônimo | `{email}` | 202, sempre | `email_unavailable` (503, publicado sem fornecedor de e-mail) |
| POST `/auth/password-reset/confirm` | anônimo | `{token, password}` | 204 | `reset_invalid` |
| POST `/auth/confirm-email` | anônimo | `{token}` | 204 | `token_invalid` |
| GET `/auth/me` | conta | | `user` | |

### 3.2 Pacientes, ficha e consentimento (1.2)

`PatientListItem` = `{id, name, birthDate, roles, hasAllergy, assistantOff, consentRevoked, deleteAt?, timeZone}`. `Profile` = os campos de `PatientProfile` do front mais `timeZone` (IANA) e `version`, com `coverage` em janelas `{days, from, to}[]` (lista vazia = o dia todo). É o único caminho de escrita da cobertura.

| Método e rota | Permissão | Corpo | Resposta | Erros |
|---|---|---|---|---|
| GET `/patients` | conta | | `PatientListItem[]` | |
| POST `/patients` | conta (R9) | `{fullName, nickname, birthDate, address, consent}` | 201 `PatientListItem` | 403 |
| GET `{p}/profile` | membro | | `Profile` | |
| PATCH `{p}/profile` | resp. | campos alterados e `version` | `Profile` | `conflict`, `consent_required` (D8) |
| GET `{p}/consent` | resp. | | `Consent` ou 204 se revogado | |
| POST `{p}/consent` | resp. | `ConsentInput` | 201 `Consent` | |
| PATCH `{p}/consent` | resp. | `{aiProcessing, photos}` | `Consent` | `consent_required` |
| POST `{p}/consent/revoke` | resp. | | 204 | |
| GET `{p}/audit` | resp. | `?cursor` | página de `AuditEntry` | |

`consent` / `ConsentInput` = `{givenAs, givenByName, healthData, aiProcessing, photos, declaredLegitimacy}`.

### 3.3 Equipe e convites (1.3 e 1.4)

`Member` = `{id (= UserId), name, relation, phone, roles, isYou}`. `Invitation` = `{id, name, relation, roles, contact, sentAt, expiresAt, code, expired}`; `code` só vem na resposta de criar e de reenviar, e é nulo na lista (o servidor guarda apenas o hash). `Preview` = `{patientName, invitedBy, roles, expiresAt, status: pending|used|expired|canceled}` (recusado aparece como `canceled`; sem contato). Repetir cancelar, recusar ou remover devolve sucesso.

| Método e rota | Permissão | Corpo | Resposta | Erros |
|---|---|---|---|---|
| GET `{p}/members` | membro | | `Member[]` | |
| PUT `{p}/members/{userId}/roles` | resp. | `{roles}` | `{vacatedShifts: [{id, label}]}` | `last_responsible` |
| DELETE `{p}/members/{userId}` | resp. | | `{vacatedShifts: [{id, label}]}` | `last_responsible`, `use_leave` |
| POST `{p}/leave` | membro | | 204 | `last_responsible` |
| GET `{p}/invitations` | resp. | | `Invitation[]` | |
| POST `{p}/invitations` | resp. | `{name, relation, contact, roles}` | 201 `Invitation` | `invitation_exists`, `already_member` |
| POST `{p}/invitations/{id}/resend` | resp. | | `Invitation` | `invitation_invalid` |
| DELETE `{p}/invitations/{id}` | resp. | | 204 | `invitation_invalid` |
| GET `/invitations/{code}` | anônimo | | `Preview` | 404 |
| POST `/invitations/{code}/accept` | conta | | `PatientListItem` | `invitation_invalid`, `already_member` |
| POST `/invitations/{code}/decline` | conta | `{note?}` | 204 | `invitation_invalid` |

### 3.4 Dados e exclusão (1.5)

| Método e rota | Permissão | Corpo | Resposta | Erros |
|---|---|---|---|---|
| GET `{p}/export` | resp. | | arquivo JSON | |
| POST `{p}/deletion` | resp. | `{confirmation}` | `{deleteAt}` | `validation` (nome diferente) |
| DELETE `{p}/deletion` | resp. | | 204 | `deletion_due` (409, prazo vencido) |

## 4. Regras

**Conta e sessão**
- R1 (C1.1): uma conta por e-mail, comparado em minúsculas.
- R2 (planejamento 6.9): senha com 8 caracteres ou mais, sem outra exigência; celular obrigatório (10 ou 11 dígitos); aceite dos termos obrigatório.
- R3 (6.9): 5 senhas erradas seguidas para o mesmo e-mail bloqueiam o login com esse e-mail por 15 min, mesmo com a senha certa (429 `too_many_attempts`, na 5ª errada e enquanto durar); acerto zera; trocar a senha pelo link libera. Valores em `Auth:MaxFailedSignIns` e `Auth:SignInLockMinutes`. A contagem é do e-mail digitado, não da conta (`SignInFailure`): o e-mail sem cadastro conta e bloqueia igual, então ao entrar nem a mensagem nem o bloqueio dizem se a conta existe (o cadastro continua dizendo, com `email_taken`). Do e-mail fica o HMAC com chave do servidor: não é anonimização, é só para o banco vazado sozinho não servir de lista de e-mails tentados; quem tem a chave confere qualquer e-mail. Trocar `Reports:LinkKey` zera as contagens. Erros com mais de 15 min sem outro erro deixam de contar; o laço de `Jobs` apaga os registros vencidos. As tentativas do mesmo e-mail passam uma por vez (trava consultiva do PostgreSQL na transação), para as paralelas não verem todas a contagem antiga. O bloqueio não derruba as sessões já abertas.
- R4 (6.9): sessão de 30 dias. Token de acesso curto (15 min) e de renovação com rotação, guardado só o hash; reuso de um token trocado revoga a cadeia.
- R4a: no site, o token de renovação vive só no cookie `zelar_refresh`: `HttpOnly`, `Secure` (fora de Development), `SameSite=Strict`, `Path=/api/v1/auth`, com a validade do token. Entrar, cadastrar e renovar o gravam; a resposta não o traz. Renovar e sair sem corpo usam o cookie, e só em pedido da página do próprio site: `Sec-Fetch-Site: same-origin` ou, no navegador que não manda esse cabeçalho, `Origin` com o mesmo endereço (host e porta) do `Host`. Fora disso, 403 e nada muda. O token que chegou pelo cookie nunca volta no corpo, peça o cliente o que pedir. As respostas de entrar, cadastrar e renovar saem com `Cache-Control: no-store`.
- R4b: o app Android abre em outra origem e não usa o cookie. Pede a sessão com `X-Refresh-Token: body` (entrar e cadastrar) e manda `{refreshToken}` no corpo de renovar e de sair; aí a resposta traz o token novo no corpo e nenhum cookie.
- R4c: sair não exige token de acesso: quem sai sem rede só alcança o servidor depois, já sem ele. Ter o token de renovação basta para revogar a cadeia dele. Token desconhecido ou ausente responde 204 igual; no modo do site, o cookie é apagado.
- R5 (6.9): link de senha vale 1 h e uma vez; o pedido responde igual exista ou não a conta; trocar a senha revoga todas as sessões. O e-mail sai pelo `IEmailSender`, fora da transação e depois da resposta (`EmailQueue`, na memória: o que estiver na fila numa queda se perde e a pessoa pede de novo). A busca da conta e a gravação do pedido também são feitas pela fila, e há no máximo um link por conta por minuto (o pedido repetido responde 202 igual).

**Paciente e consentimento**
- R6 (C1.5, C1.6): criar paciente grava, numa transação, `Patient`, `Consent` e `Membership` do criador como `responsible`. Sem `healthData: true`, 400.
- R7 (spec 09): com `givenAs` diferente de `patient`, `declaredLegitimacy` é obrigatório. `GivenAt`, `Version` e `OnBehalfOf` (apelido) são do servidor.
- R8 (spec 09): nome, apelido, nascimento (não futuro), rua e cidade obrigatórios, também no PATCH.
- R9 (spec 09, `canAddPatient`): cria paciente quem não tem vínculo ativo ou é responsável de algum. Caso contrário, 403.
- R10 (C1.6): `assistantOff` = sem consentimento ativo com `AiProcessing`. O servidor desliga assistente, receita e texto de relatório.
- R11 (C1.5): mudar IA ou fotos cria novo `Consent` e marca o anterior com `SupersededAt`; nada é sobrescrito.
- R12 (C14.4): revogar preenche `RevokedAt`; registros novos dão `consent_required`, a IA desliga, leitura e emergência continuam. Novo `POST consent` religa.
- R13 (arquitetura 4): toda edição e todo acesso à ficha geram `AuditEntry`.

**Papéis e autorização**
- R14 (C1.1, C1.3): papéis somam; a permissão é a união da tabela da arquitetura. `PatientAccess.Require` é o único ponto. Sem vínculo ativo, 404; com vínculo e sem permissão, 403.
- R15 (C1.2): nenhum caminho (papéis, remover, sair) deixa o paciente sem responsável. Travar a linha do `Patient` na transação (`FOR UPDATE`): duas saídas simultâneas não podem passar.
- R16 (C1.2): ao menos um papel por membro.
- R17 (C1.7, C10.7): remover ou sair preenche `RemovedAt` e corta o acesso na requisição seguinte; o nome continua nos registros. Envio offline feito antes de `RemovedAt` é tratado em 2.4.

**Convites**
- R18 (C1.4): vale 7 dias, uso único, serve para a conta que abrir o link, qualquer que seja o contato. Até existir verificação de contato, só vale o link: nenhuma conta é casada com convite por e-mail ou telefone. O uso é conferido depois de travar o paciente.
- R19 (spec 09): reenviar gera um código novo, invalida o anterior e renova para 7 dias, inclusive vencido; cancelado não volta. Novo convite para o mesmo contato cancela o vencido; com um válido, `invitation_exists`.
- R20: convite só admite quem está fora do cuidado: aceitar cria ou reativa o `Membership` com os papéis e a relação do convite. Membro ativo recebe `already_member`, nada muda e o convite continua pendente; papéis de quem já é membro mudam só pela rota de papéis. Repetir o próprio aceite, estando no cuidado, devolve 200 sem mudar nada; fora dele, `invitation_invalid`.
- R20a (C1.7): quem já saiu ou foi removido só usa convite criado ou reenviado depois da última saída (`LastRemovedAt`, que a readmissão não apaga); os anteriores dão `invitation_invalid`, esteja a pessoa fora ou já de volta.
- R20b: quem perde o papel de responsável (rebaixado, removido ou ao sair) tem cancelados os convites pendentes que criou ou reenviou por último.
- R21 (spec 09): a prévia não traz dado de saúde; `patientName` é o apelido.
- R22 (spec 09 A.6): recusar encerra o convite; o motivo é opcional.

**Exclusão e exportação**
- R23 (C9.5): pedir exclusão exige o apelido digitado e grava `DeleteAt` = agora + 7 dias; repetir não adia. Desfazer limpa; passado o prazo não se desfaz (`deletion_due`), mesmo que o expurgo ainda não tenha rodado. Auditoria: `export`, `request_deletion` e `cancel_deletion`.
- R24 (C9.5): o laço de `Jobs` apaga, passado `DeleteAt`, todos os dados do paciente (inclusive auditoria, convites, vínculos e arquivos). Contas de usuário ficam. Idempotente.
- R25 (C9.4): a auditoria vive enquanto o paciente existir.

## 5. Correspondência com o front

| Função | Endpoint |
|---|---|
| `auth.signIn` / `signUp` / `signOut` | sign-in / sign-up / sign-out |
| `auth.getCurrentUser` | cache local do `user` da `Session` (`localStorage`, sem token); `/auth/me` revalida |
| `auth.firstName` | só no front |
| `auth.getInvite` / `acceptInvite` | GET `/invitations/{code}` / accept (no cadastro, vai em `inviteCode`) |
| `auth.requestPasswordReset` | password-reset (a tela de nova senha não existe) |
| `care.getPatients`, `subscribePatients` | GET `/patients` e cache local |
| `care.addPatient`, `updatePatient`, `removePatient` | somem: viram efeito de POST `/patients`, consentimento, exclusão e leave |
| `care.assertResponsible`, `canAddPatient`, `ROLE_LABELS` | só interface; o servidor confere de novo |
| `patient.getProfile` / `saveProfile` / `createPatient` | GET / PATCH `{p}/profile` / POST `/patients` |
| `patient.getConsent` / `saveConsentChoices` | GET / PATCH `{p}/consent` |
| `patient.exportPatientData` | GET `{p}/export` |
| `patient.requestPatientDeletion` / `undoPatientDeletion` | POST / DELETE `{p}/deletion` |
| `patient.formatAddress` | só no front |
| `people.listMembers` / `listInvitations` | GET `members` / `invitations` |
| `people.getUpcomingShifts` | escala, tarefa 3.2 |
| `people.createInvitation` / `resendInvitation` / `cancelInvitation` | POST / resend / DELETE |
| `people.updateMemberRoles` / `removeMember` / `leaveCare` | PUT roles / DELETE member / leave |
| `people.addMember`, `isLastResponsible` | só no mock e na interface |

Ajustes na fase 7: `Patient.role` vira `roles[]` (o principal é responsável, depois cuidador, depois familiar); ids viram Guid; `createPatient` envia `healthData` e `declaredLegitimacy`; `signUp` envia `acceptedTerms`; `saveProfile` envia `version`; a exclusão envia `confirmation`.

## 6. Tarefas

### 1.1 Cadastro, login, renovação e sair
Construir: entidades de Auth, endpoints 3.1, autenticação Bearer, `IEmailSender` falso (confirmação e senha).
**Pronto quando:** cadastrar, entrar, chamar `/auth/me`, renovar e sair funcionam; depois de sair, a renovação dá 401.
Testes: e-mail repetido com outra caixa; senha de 7 caracteres; bloqueio no 5º erro e liberação após 15 min, com e sem conta, em paralelo e pela configuração (`AuthTests.Lock.cs`); rotação e reuso; cookie, origem e modo do app (`SessionCookieTests`); link de senha usado e vencido; resposta igual para e-mail inexistente.

### 1.2 Pacientes, ficha e consentimento
Construir: `Patient`, `Consent`, `CoverageWindow`, `Membership` e o `PatientAccess` mínimos (membro e responsável; a 1.3 completa), endpoints 3.2.
**Pronto quando:** criar paciente o devolve na lista com `responsible`; editar a ficha gera auditoria; revogar faz a checagem de consentimento recusar.
Testes: `C1_5_Sem_consentimento_nao_cria`, `C1_6_Sem_IA_assistantOff`, R7, R9, versão antiga dá 409, histórico preservado após R11 e R12.

### 1.3 Papéis e autorização
Construir: enum `Permission` com todas as linhas da tabela da arquitetura, `PatientAccess.Require` completo, filtro reutilizado pelas rotas `{p}`, GET `members`, checagem de consentimento (registro e IA).
**Pronto quando:** há um teste por linha da tabela e por papel, permitindo ou negando; nenhuma rota de paciente consulta `Membership` por fora.
Testes: `C1_3_*` por papel; não membro e membro removido recebem 404; papéis acumulados somam.

### 1.4 Convites e equipe
Construir: `Invitation`, endpoints 3.3 (inclusive recusar), envio por `IEmailSender` só se D3 pedir (hoje quem envia é o responsável, por `wa.me` ou `mailto`).
**Pronto quando:** convite criado, aberto sem login, aceito no cadastro e por conta existente; remover corta o acesso na hora.
Testes: `C1_4_Uso_unico`, `C1_4_Vence_em_7_dias`, `C1_4_Outra_conta_aceita`, aceite simultâneo, reenviar e cancelar, recusar encerra o convite (R22), `C1_2_Ultimo_responsavel` nos três caminhos e em concorrência, `C1_7_Removido_nao_le`.

### 1.5 Exportar e excluir
Construir: endpoints 3.4 e o trabalho de expurgo. O JSON leva ficha, consentimentos, membros, convites (sem códigos) e auditoria; de quem saiu do cuidado, sem contato. Cada módulo posterior acrescenta a sua parte à exportação e ao expurgo, com teste.
**Pronto quando:** com o relógio 7 dias à frente, nenhuma linha com aquele `PatientId` resta; antes disso, desfazer mantém tudo.
Testes: `C9_5_Nome_errado`, `C9_5_Desfaz`, `C9_5_Apaga_apos_7_dias`, rodar o trabalho duas vezes, outro paciente intacto, cuidador não exporta nem exclui.

## 7. Dúvidas (com a opção recomendada)

- **D1. Decidido:** 1.2 cria `Membership` e `PatientAccess` mínimos; 1.3 completa.
- **D2. Decidido:** até existir verificação de contato, só vale o link; não há `/invitations/mine` nem casamento por e-mail ou telefone (README, Perguntas abertas).
- **D3. Confirmação de e-mail (6.9):** o planejamento a exige para recuperar senha; contrato e front não falam dela. *Recomendo:* enviar na 1.1, sem bloquear; redefinir senha pelo link também confirma.
- **D4. Prévia do convite:** `auth.Invite` (`inviterName`, `role` em texto, `valid`) difere da `InvitationPreview` da spec 11. **Decidido:** a da spec 11, sem `email`, porque a prévia pública não revela contato; o front adapta.
- **D5. Decidido:** recusar convite entra na 1.4.
- **D6. Decidido:** `Profile.coverage` em janelas; `CoverageWindow` é do módulo `Patients`, criada na 1.2. O front grava texto ("12 h") e se ajusta na 7.1.
- **D7. Refeições e contatos:** o front grava refeições como texto na ficha; a spec diz que vêm do Plano. *Recomendo:* não gravar; devolver calculado a partir das rotinas `meal` (2.1) e ignorar na escrita. Contatos ficam no `Plan` (ver `02-plano.md`).
- **D8. Revogado, a ficha pode mudar?** C14.4 fala em "registros novos" e "o que existe fica para leitura". *Recomendo:* recusar mudanças de saúde; permitir endereço e contatos, usados na emergência.
- **D9. Desmarcar Fotos** apaga as fotos (spec 09), mas o contrato não diz; e revogar tudo? *Recomendo:* apagar só no desmarcar explícito (implementar na 2.5); revogar não apaga.
- **D10. "Jeito dela":** é `Patient.Personality` ou `PatientMemory`? *Recomendo:* `Personality` é o texto da ficha; `PatientMemory` é o que o assistente guardar (5.x), com as mesmas permissões (C8, proteção 6).
- **D11. Excluir a própria conta** não está em lugar nenhum. *Recomendo:* levar ao advogado (C13); fora da v1.
- **D12. Exclusão pendente** bloqueia escritas? *Recomendo:* não; só mostra o aviso.
- **D13. Plantões de quem perde o papel:** se a pessoa perdeu o acesso, o turno em andamento é encerrado (3.1); a 3.2 cancela os futuros e os devolve em `vacatedShifts` (`04-turnos.md`, regra 20).
- **D14. Foto do paciente** (spec 09, "Fora"): não construir.

## 8. Faltas da API fechadas depois da 7.2, como ficou

- **Id do aparelho.** `POST /patients` e `POST /patients/{id}/invitations` aceitam `id` opcional (regra em `00-arquitetura.md`, Identificadores). O paciente reenviado pela mesma conta devolve o já criado (o consentimento não é gravado de novo); o id de paciente de outra conta dá 409 `id_in_use`. O convite reenviado com o mesmo id devolve o convite com `"code": null` (o campo vem, nulo): o servidor só guarda o hash e gerar outro invalidaria o link que talvez já tenha sido entregue. Quem perdeu a resposta chama `POST .../invitations/{id}/resend` para ter um link. A resposta do convite traz `status` (`pending`, `expired`, `used`, `canceled`, `declined`): na lista só aparecem os dois primeiros; a criação reenviada de um convite já cancelado ou respondido devolve 201 com a situação dele.
- **"Sem cuidador fixo".** `Patient.NoCoverage` (migração `ApiGapsAfterIntegration`): `noCoverage` em `POST /patients` (padrão `false`), em `PATCH .../profile` e na resposta da ficha. Ligado, a cobertura esperada é nenhuma (`Coverage.Gaps` devolve vazio: Escala, agenda, "Me prontifico", aviso de turno vago e relatório). Ligado com faixas de cobertura é 400 (`errors.noCoverage`): para ligar numa ficha com faixas, enviar junto `coverage: []`.
- **Convite.** `GET /invitations/{code}` responde `declined` para o recusado (antes vinha `canceled`). Com token, traz `alreadyMember` (vínculo ativo com o paciente do convite); sem token o campo não vem. A rota é anônima: com a sessão vencida ela responde como a quem não tem conta, sem 401 e sem o campo.
- **"Já cuidou".** O item de paciente (`GET /patients`, criar e aceitar convite) traz `hadShift`: a conta já iniciou algum turno com aquele paciente. É a mesma consulta que libera a lista de passagens ao familiar (`ShiftRules.HadShiftAsync`).

### Anotado para depois

- O cookie da sessão não leva o prefixo `__Host-` (exigiria `Path=/`, e ele iria em todo pedido). Sem o prefixo, um subdomínio irmão do site, se um dia existir e for comprometido, consegue gravar um cookie com o mesmo nome. Não criar subdomínio com conteúdo de terceiros sem rever isso.
- O que o cookie protege: o script injetado na página não lê o token de renovação, então não leva a sessão de 30 dias embora. O que não protege: com a página aberta, esse script consegue pedir a renovação e usar o token de acesso de 15 min que volta. A defesa contra o script injetado é a CSP (`StaticSite.cs`), não o cookie.

- Dois `POST /patients` simultâneos com o mesmo id e a mesma conta: não há paciente para travar antes de ele existir, então o que esbarra na chave primária procura de novo e devolve 201 com o paciente que o outro criou. `id_in_use` fica só para o id de outra conta.
- `hadShift` não é recalculado no aparelho: muda quando a lista de pacientes é lida de novo.
