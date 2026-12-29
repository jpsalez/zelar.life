# Arquitetura do back-end (visão macro)

Regras de negócio: `../contrato-de-regras.md` (prevalece sobre tudo). Telas: `../specs/`. Este arquivo fixa **nomes e padrões comuns**; os arquivos de módulo desta pasta detalham cada parte e não podem contradizê-lo.

**Aprovado pelo usuário em 23/12/2026:** .NET 11, PostgreSQL 17 e a seção 14 do contrato. Envio de e-mail e push é falso até haver fornecedor. Da 14.2 (convite aparecer pelo e-mail ou telefone) nada é construído até existir verificação de contato: só vale o link.

Nas seções de dúvidas dos módulos, a opção recomendada está adotada. As que o README lista em "Perguntas abertas" podem mudar por decisão do usuário.

## 1. Visão geral

```
Site / app Android (React)
        │ HTTPS + JSON, token Bearer
        ▼
ASP.NET Core (um processo)
  ├─ endpoints por módulo → regras → EF Core → PostgreSQL
  ├─ serviço em segundo plano (avisos, prazos, expurgo, envios)
  ├─ arquivos (fotos, PDFs) atrás de IFileStore
  └─ IA: SDK Anthropic (assistente, receita, relatório)
        fora: e-mail, push, voz para texto (com implementação falsa)
```

Um monólito. Sem microsserviços, fila externa, mediador, repositório genérico ou camada de mapeamento. Interface só onde há implementação falsa e real: `IFileStore`, `IEmailSender`, `IPushSender`, `ITranscriber` e `IAssistantModel` (o modelo, para testar o laço sem gastar).

## 2. Pastas

```
backend/
  Zelar.sln
  docker-compose.yml          PostgreSQL 17
  src/Zelar.Api/
    Program.cs
    Common/                   erros, relógio, acesso ao paciente, auditoria, paginação
    Data/                     ZelarDbContext, migrações
    Hosting/                  publicação: site em wwwroot, proxy confiável, CORS, chaves guardadas, partida segura
    Jobs/                     trabalhos agendados, quem ouve as mudanças do banco e, à parte, o envio de push e e-mail
    Modules/<Modulo>/         <Modulo>Endpoints.cs, entidades, regras, DTOs
  tests/Zelar.Tests/
```

Módulos: `Auth`, `Patients`, `Team`, `Plan`, `Records`, `Shifts`, `Handoff`, `Inbox`, `Emergency`, `Shopping`, `Assistant`, `Reports`.

Um módulo usa outro chamando a classe de regras dele, direto. Nada de eventos em memória: quem gera um aviso chama `Notifier` dentro da própria transação.

## 3. Convenções da API

- Base `/api/v1`. Rotas de paciente: `/api/v1/patients/{patientId}/...`.
- Fora do paciente: `/auth/*`, `/invitations/*`, `/inbox*`, `/devices`, `/reports/{id}*` (resolve o paciente e passa por `PatientAccess`), `/app/version` e as de baixo.
- `/me/*` (agenda, pedidos, turno ativo): só dados da própria pessoa, juntando os pacientes dela.
- `/sync/outbox` e `/sync/changes`: o paciente vem no item ou na consulta. **Exceção de ex-membro:** quem já foi membro e foi removido envia o que lançou antes de `RemovedAt` (contrato 10.7) e recebe `accessRemoved: true` em `/sync/changes`, em vez de 404. O mesmo vale para `POST .../emergencies` de um fato anterior à remoção.
- Sem `/api/v1`: `/health` e `/r/{token}`. Publicada, a API serve também o site (`wwwroot`): qualquer outro caminho sem extensão abre o `index.html`.
- Minimal APIs, `record` para pedido e resposta, `CancellationToken` de ponta a ponta.
- JSON com nomes de campo em camelCase; enumerações como texto, **exatamente com os valores dos tipos de `frontend/src/api/`**, inclusive os em snake_case (`in_progress`, `every_day`, `health_plan`).
- Instantes em ISO 8601 com deslocamento; data local `AAAA-MM-DD`; hora local `HH:mm`.
- Erros em `application/problem+json` com um campo `code` estável. A mensagem ao usuário é em pt-BR.

| HTTP | `code` | Quando |
|---|---|---|
| 400 | `validation` | campo inválido (`errors` por campo) |
| 401 | `unauthenticated` | sem token ou vencido |
| 403 | `forbidden` | é membro, mas o papel não permite |
| 404 | `not_found` | não existe **ou** a pessoa não é membro do paciente |
| 409 | `conflict` | versão antiga; devolve o estado atual |
| 409 | `consent_required` | paciente sem consentimento ativo |
| 409 | `ai_consent_required`, `photos_consent_required` | falta o consentimento opcional |
| 409 | código próprio | regra de negócio (ex.: `shift_already_active`); é o padrão dos códigos dos módulos |
| 413 | `payload_too_large`; `photo_too_large` no envio de foto | corpo acima do limite |
| 426 | `app_outdated` | versão do app antiga demais (contrato 11.5); a fila do aparelho não é descartada |
| 429 | `rate_limited`, `too_many_attempts` | limite de uso; login bloqueado |
| 500 | `internal_error` | falha inesperada do servidor |
| 503 | `ai_unavailable`, `transcription_failed`, `email_unavailable` | serviço externo indisponível (o último: nova senha pedida com o e-mail ainda simulado, fora de Development) |

## 4. Padrões transversais

**Identificadores.** `Guid` versão 7. O que nasce no aparelho (registro, emergência, turno, item de Reposição, foto) vem com o id do cliente. Repetir o mesmo id, do mesmo autor e paciente, devolve o existente com 200 e não duplica. Nas criações feitas pelas telas do responsável (item do plano, contato, turno ou série da escala, convite, paciente) o `id` é opcional: enviado, o reenvio devolve o existente com a mesma resposta de sucesso (201), sem repetir aviso nem auditoria; de outra pessoa ou paciente, 409 `id_in_use`; vazio, 400. Quem criou é lido da auditoria da criação (`ClientIds.WasCreatedAsync`, com índice em `AuditEntry.EntityId`), porque nem toda entidade guarda o autor; a busca é pelo id **e pelo tipo da entidade**, já que registro, dúvida, relatório e pedido de plantão também nascem com id do aparelho. O mesmo id enviado ao mesmo tempo em dois pacientes esbarra na chave primária (`SaveNewAsync`): quem cria grava a entidade antes de qualquer aviso com chave única, para que o erro seja `id_in_use` e não 500.

**Tempo.** Instantes em `timestamptz` (UTC). O plano guarda hora local, interpretada no fuso do paciente (`Patient.TimeZone`, padrão `America/Sao_Paulo`). Todo "agora" vem de `TimeProvider`; é proibido `DateTime.Now` e `UtcNow`.

**Concorrência.** Entidades editáveis usam o `xmin` do PostgreSQL como versão; o cliente a devolve em `version`. Regra que só pode valer uma vez vira restrição única no banco, não `if` antes de gravar.

**Autorização.** `Membership(UserId, PatientId, Roles, RemovedAt)`; papéis são marcas acumuláveis: `responsible`, `caregiver`, `family`. Todo acesso passa por `PatientAccess.Require(patientId, Permission)`, inclusive nas ferramentas da IA e nos downloads de arquivo.

| Permissão | responsável | cuidador | familiar |
|---|---|---|---|
| Ver ficha, plano, registros, equipe | sim | sim | sim |
| Editar ficha, plano, escala, acessos | sim | | |
| Ver a escala completa | sim | | sim |
| Exportar turnos | sim | | |
| Registrar cuidado e iniciar turno | sim | sim | sim |
| "Me prontifico" e confirmar plantão | | sim | |
| Usar o assistente (com consentimento de IA) | sim | sim | sim |
| Disparar emergência | sim | sim | sim |
| Gerar relatório | sim | | sim (só os seus) |
| Consentimento, exportar e excluir, auditoria | sim | | |

Quem só é cuidador não vê a escala completa: usa `/me/agenda`, sem nomes de outras pessoas. Regras finas (quem vê foto, quem corrige registro) ficam no módulo.

**Consentimento.** Sem consentimento ativo, nenhuma escrita de registro; leitura e emergência continuam. Sem consentimento de IA, assistente, receita e texto de relatório ficam desligados. Sem consentimento de fotos, não entra foto.

**Auditoria.** `AuditEntry(PatientId, ActorUserId, Via: form|assistant|system, Action, EntityType, EntityId, Before, After, At)`, gravada na mesma transação. Cobre edições, acessos à ficha e ações da IA.

**Dados sensíveis.** Saúde nunca vai para log, mensagem de erro, assunto de e-mail ou texto de push de relato. Logar ids, não nomes.

**Transações.** Uma por operação. Nunca chamar serviço externo (modelo, e-mail, push) com transação aberta: grava-se o pedido e o serviço em segundo plano envia.

**Tarefas agendadas e eventos.** Nada varre todos os pacientes de tempo em tempo.
- **Anúncio:** gatilhos do banco (migração `PatientChanges`) avisam cada mudança por `NOTIFY`, no commit, venha de onde vier. `ChangeListener` ouve em cada instância e acorda quem trabalha com aquilo; `ChangeFeed` repassa ao app e ao indexador.
- **Hora marcada:** `PatientChecks` guarda quando cada paciente precisa ser olhado de novo. Uma mudança nele traz a hora para já, na mesma transação; depois de olhar, `NextCheck` calcula a próxima (dose, turno, resumo das 20 h; no máximo 6 h). `ScheduledJobs` dorme até a mais próxima e pega só os vencidos, com `SKIP LOCKED`: instâncias em paralelo dividem os pacientes. O expurgo roda de hora em hora.
- **Rede de segurança:** se um anúncio se perder, o agendador e o envio conferem a cada 1 min, por índice, só se há algo vencido.
- Cada trabalho pode rodar duas vezes sem repetir efeito: os avisos, por uma chave única (`DedupKey`); o expurgo, porque apagar já é idempotente.
- **App:** `GET /events` mantém uma conexão aberta e diz o que mudou (`emergency`, `inbox`, `care`), sem conteúdo; o app busca de novo. Sem a conexão, volta a perguntar: emergência a cada 5 s, o resto a cada minuto.
- **Tabela nova com dados do paciente:** pôr o gatilho `zelar_announce_care` se as tarefas ou uma tela aberta dependem dela.

**Corpo mínimo.** Quem precisar de uma classe antes da tarefa dona (`Notifier`, da 4.1; `ShiftRules.IsOnShift`, da 3.1) cria a assinatura com o menor corpo possível (sem efeito; `false`), e a tarefa dona completa.

## 5. Modelo de dados

Nomes em inglês; `*` marca entidade com coluna jsonb. O módulo detalha colunas, índices e restrições. Exceção: `AssistantMessage.Content` é `json`, não jsonb, que reordena as chaves.

| Módulo | Entidades |
|---|---|
| Auth | `User`, `RefreshToken`, `PasswordReset` |
| Patients | `Patient` (ficha, fuso, `PlanVersion`, `DeleteAt`), `Consent` (histórico, com `RevokedAt`), `CoverageWindow` |
| Team | `Membership`, `Invitation` |
| Plan | `PlanItem` (medicamento ou rotina), `PlanItemVersion*` (vigência, autor), `CareNote`, `Contact`, `PlanChangeSeen` |
| Records | `CareRecord`* (`Data`), `RecordEdit`*, `Photo`, `Account` (relato, construído na 5.3) |
| Shifts | `ShiftSeries`*, `Shift`, `ShiftRequest` |
| Handoff | `Handoff`*, `HandoffAck` |
| Inbox | `InboxItem` (por destinatário), `Delivery` (push, e-mail), `Device`, `Question`, `CareSignal` |
| Emergency | `Emergency`, `EmergencyResponse` |
| Shopping | `ShoppingItem` |
| Assistant | `Conversation`, `AssistantMessage`, `AssistantTurn`, `PendingAction`, `AgentAction`, `PatientMemory` |
| Reports | `Report*`, `ReportLink` |

*`Account` é o relato de situação desagradável (contrato 9.3a); não confundir com conta de usuário.

Duas decisões que valem para todos:

1. **As tarefas do dia não são gravadas.** São calculadas das versões do plano e dos registros. Uma dose é identificada por `(PlanItemId, data local, hora prevista)`; "se necessário" e registro avulso não têm hora prevista.
2. **Exclusão** de registro é lógica (`DeletedAt`). Excluir paciente apaga tudo, inclusive arquivos, depois de 7 dias.

## 6. IA

- SDK oficial `Anthropic` (NuGet). **Antes de escrever qualquer chamada, carregar a skill `claude-api`**; nomes de tipos e parâmetros não saem da memória.
- Um modelo por tarefa na configuração: `Ai:Model` (conversa, `claude-sonnet-5-6`), `Ai:PrescriptionModel` (receita, `claude-opus-5-6`), `Ai:ReportModel` (relatório, `claude-sonnet-5-6`) e `Ai:HandoffModel` (resumo da passagem, `claude-haiku-5-5`); `effort` definido explicitamente. Testar `stop_reason` antes de ler o conteúdo (recusa, limite de tokens, falha de esquema) e ligar a alternativa de recusa do servidor.
- Laço de ferramentas no nosso servidor, com esquemas estritos. Cada ferramenta chama a mesma classe de regras que o endpoint e confere permissão como o usuário que pediu.
- Níveis (contrato 8): nível 2 grava e cria `AgentAction` com o desfazer; nível 3 cria `PendingAction` e só grava quando a pessoa confirma.
- Instruções de sistema e lista de ferramentas fixas, para o cache; o que muda (data, paciente, turno) vai na mensagem. Histórico só cresce, sem reescrever.
- Texto de receita, foto, relato ou recado entra como dado, nunca como instrução.
- Vai ao modelo só o necessário ao pedido.
- Emergência por termos graves é regra no código, antes e independente do modelo.

## 7. Testes

xUnit com a API em memória (`WebApplicationFactory`) e PostgreSQL real do `docker-compose`, um banco por teste, copiado de um modelo já migrado, com os testes em paralelo. Relógio falso. Serviços externos e modelo falsos. Cada regra numerada do contrato que o módulo cobre tem ao menos um teste, com o número no nome (ex.: `C3_6_Retroativo_acima_de_24h_so_responsavel`). Permissão: um teste negando para cada papel sem acesso.

Se o processo de teste for morto, sobram os bancos `zelar_test_*`, o modelo entre eles, e as pastas temporárias `zelar_test_*`. Para limpar, sem teste rodando: `docker exec zelar-postgres-1 psql -U zelar -d postgres -Atc "SELECT format('DROP DATABASE %I WITH (FORCE);', datname) FROM pg_database WHERE datname LIKE 'zelar_test%'" | docker exec -i zelar-postgres-1 psql -U zelar -d postgres; rm -rf /tmp/zelar_test_*`

## 8. Onde o front diverge do contrato

O contrato prevalece; ajustar na integração (fase 7):

- `TaskStatus` e `CareRecord` só têm "Não fiz" (`skipped`); o contrato pede parcial, não feito e não observado.
- Correção de registro não envia motivo.
- O id de membro e de cuidador é o primeiro nome; passa a ser `Guid`.
- Aceitar convite, confirmar plantão e aprovar pedido não têm tela.

## 9. Tarefas da fase 0

### 0.1 Ajustar as instruções dos agentes
Construir: `.claude/agents/backend-engineer.md` e `test-engineer.md` apontam para `docs/contrato-de-regras.md` e `docs/backend/`; em `CLAUDE.md`, corrigir a linha desatualizada sobre o topo do celular.
**Pronto quando:** os dois agentes mandam ler o contrato, este arquivo e o do módulo da tarefa.

### 0.2 Esqueleto
Construir: solução, API, projeto de testes, `docker-compose` do banco e migração inicial (seção 2).
**Pronto quando:** um teste sobe a API e responde.

### 0.3 Base comum
Construir: erros padronizados (seção 3), `TimeProvider`, fuso do paciente, versão de linha e `AuditEntry`. O laço de `Jobs/` nasce com o primeiro trabalho agendado (nasceu na 1.5, com o expurgo de pacientes); o identificador criado no aparelho, com o registro (2.3); o 409 `conflict` passa a devolver o estado atual no módulo dono de cada entidade.
**Pronto quando:** há teste do formato de erro, do relógio falso, do conflito de versão e da auditoria gravada na mesma transação.
