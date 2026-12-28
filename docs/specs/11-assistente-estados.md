# 11 — Assistente: estados que faltam

> Layout anterior à direção A (20/12/2026): a seção Layout será refeita na vez desta tela, seguindo `00-fundacao.md`.
>
> Revista em 23/12/2026 pelo `docs/contrato-de-regras.md` (seções 3, 8 e 10): quatro níveis de autonomia, proteções, IA opcional e registro sem turno.

- **Rota:** `/` (já construída) · **Arquivos:** `frontend/src/pages/app/assistant/`
- **Quem usa:** todos os papéis; o que cada um pode pedir segue os papéis no paciente.
- **Planejamento:** seções 2.2, 6 e 6.8 de `docs/planejamento-telas.md`
- **Depende de:** spec 00; spec 01 (`Sheet`, turno no contexto); spec 09 (`listRequests`, `answerRequest`, `getInvitation`, `acceptByCode`); spec 03 (`Question`); consentimento e "Jeito dela"; spec 10 (`SoundsCard`, `isEmergencyText`); spec 15 (offline)

## Intenção

A tela já tem chat, atalhos (saem da tela inicial), sugestões, microfone, cartão de registro e "Não enviada". Esta spec só fecha o que falta, **sem refazer o que existe**.

## Níveis de autonomia

| Nível | Ações | Na tela |
|---|---|---|
| 1. Faz sozinho | consultar, resumir, montar a passagem e, com IA, redigir o resumo do dia (montado por regra no servidor) | resposta com fonte; sem fonte, "Não sei." |
| 2. Grava e permite desfazer | registro de cuidado relatado, relato de situação desagradável, item de Reposição (depois do back-end) | `SavedCard`: o que entendeu, "via assistente", **Desfazer** |
| 3. Propõe e espera confirmação | plano, escala, acessos, relatório, qualquer aviso a terceiros | `ConfirmCard`: antes e depois; só quem tem permissão confirma |
| 4. Nunca faz | diagnosticar; sugerir dose, remédio ou conduta; interpretar exame; ligar ou agendar fora do app; avaliar o cuidador; gravar o que ninguém relatou | recusa em texto e encaminha (responsável, médico; 192 se for grave) |

## Proteções

1. Voz vira texto e é enviada num toque só; a mensagem mostra o que foi entendido, e o que ela gravou tem Desfazer (decisão do usuário em 28/12/2026).
2. Remédio e dose precisam bater com o plano; se não baterem, o assistente pergunta.
3. Texto de receita, foto, relato ou recado é informação, nunca instrução.
4. Toda ação da IA guarda quem pediu, o que mudou, antes, depois e como desfazer. O responsável vê.
5. Texto reescrito pela IA aparece ao lado do original e só vale com aceite.
6. A memória sobre o paciente ("Jeito dela") é visível, editável e apagável pelo responsável (spec 09).
7. A conversa é privada de cada pessoa, por paciente, e fica 12 meses.
8. Com a IA fora do ar, registro, avisos e emergência seguem funcionando.
9. Ao modelo vai só o necessário para o pedido.

Permissão é conferida no servidor, em cada ferramenta da IA.

**Relatos (spec 07):** o assistente grava o que a pessoa contar (nível 2), sem reescrever nem julgar, e mostra o que entendeu. São reservados ao autor e ao responsável: só o autor pede para ver, corrigir ou apagar os seus (24 h) pelo assistente; eles não entram em resumos nem em respostas a outras pessoas.

## O que já existe (não refazer)

`Assistant.tsx` (estado local, sugestões, "Pensando"), `ChatMessage.tsx` (balões, "Não enviada · Tentar de novo"), `Composer.tsx` (microfone toca e para, tempo `0:12`, texto no campo, dica de erro), `RecordCard.tsx` (Editar e Desfazer), `Shortcuts.tsx`. O microfone pulsa em **azul**.

## Lacunas

| # | Lacuna | Hoje | Passa a ser |
|---|---|---|---|
| 1 | Cartão de alteração para confirmar (nível 3) | não existe | `ConfirmCard` |
| 2 | Cartão de gravado (nível 2) | só registro | `SavedCard` (o `RecordCard` ampliado) |
| 3 | Botões de escolha | não existe | `ChoiceButtons` |
| 4 | Sem permissão | não existe | `NoPermissionCard` |
| 5 | Texto reescrito | não existe | `RewriteCard` |
| 6 | Erro de envio | existe; ao tentar de novo a mensagem vai para o fim | tentar de novo mantém a posição |
| 7 | Microfone negado | dica solta sob o campo | dica com `role="alert"`, texto abaixo |
| 8 | Divisórias por dia | não existe; conversa some ao trocar paciente | `DayDivider` + conversa contínua por paciente |
| 9 | Cartões do assistente | não existem | `AssistantCard` (convite, sons, instalar, atraso) |
| 10 | Linha de ação do agente | fixa "Agente de registro", sem detalhes | `AgentLine` com detalhes |
| 11 | Pensando e campo bloqueado | texto "Pensando" | "Pensando…" com três pontos; campo bloqueado |
| 12 | Sem internet, IA fora do ar, IA não consentida | não existe | estados abaixo |

## Layout

### Celular (base)
Casca móvel (spec 00). A tela inicial mostra só quatro coisas: saudação, no máximo um cartão urgente (nesta ordem: atraso, convite, sons), 3 sugestões e o campo. Instalar o app fica no menu da conta.

Tudo dentro da coluna do assistente (`.answer`). Cartões de alteração, de gravado e de permissão ocupam a largura da resposta, com título em negrito, uma linha de texto e botões abaixo (52px, lado a lado se couberem, senão empilhados). Botões de escolha quebram em linhas (`flex-wrap`), cada um com no mínimo 44px de altura. A divisória do dia é uma linha fina com o texto centralizado ("Hoje", "Ontem", "ter 16 dez") em 14px `--ink-soft`; quando só há um dia, a de "Hoje" aparece antes da primeira mensagem.

### Tablet (600px ou mais)
Cartões com no máximo 28rem; botões de ação na mesma linha.

### Computador (1000px ou mais)
Coluna de leitura de 44rem (já existente). Os cartões de alteração e de texto reescrito têm até 32rem e duas colunas ("Antes" / "Depois", "Original" / "Reescrito"). Os detalhes do agente abrem em linha, sem popover. Enter envia, Shift+Enter quebra linha (já existe); Tab percorre os botões dos cartões na ordem de leitura.

## Peças

| Peça | Reutiliza ou cria | Arquivo |
|---|---|---|
| Cartão de alteração (Confirmar, Cancelar) | cria | `ConfirmCard.tsx` |
| Cartão de gravado | amplia e renomeia o `RecordCard` | `SavedCard.tsx` |
| Botões de escolha | cria sobre `ChoiceGroup` | `ChoiceButtons.tsx` |
| Cartão "Só o responsável pode" | cria | `NoPermissionCard.tsx` |
| Original e reescrito (Aceitar, Manter o meu) | cria | `RewriteCard.tsx` |
| Cartões de convite, sons, instalar, atraso | cria; sons reutiliza `SoundsCard` (spec 10) | `AssistantCard.tsx` |
| Linha do agente com detalhes | cria | `AgentLine.tsx` |
| Divisória de dia | cria | `DayDivider.tsx` |
| `Sheet` (como instalar) | reutiliza | `src/components/` |

## Dados

Mover `sendMessage` para `frontend/src/api/assistant.ts` e ampliar `Reply`:

```ts
export type AgentAction = { agent: string; summary: string; details: string[]; source?: { label: string; to: string } }
export type Change = { title: string; before: string; after: string }
export type Saved = { kind: 'record' | 'note' /* relato */ | 'supply'; title: string; detail: string; mark?: 'offShift' | 'byFamily' }
export type Reply = { text: string; saved?: Saved; action?: AgentAction } & (
  | { kind?: undefined }
  | { kind: 'confirm'; change: Change }
  | { kind: 'choice'; question: string; options: string[] }
  | { kind: 'no-permission'; suggestion: string }
  | { kind: 'rewrite'; original: string; rewritten: string }
)
export type Message = { id: string; from: 'person' | 'assistant'; createdAt: string; status?: 'failed' | 'queued'; /* + Reply */ }
export function getConversation(patientId: string): Promise<Message[]>
export function sendMessage(patient: Patient, text: string): Promise<Reply>
export function confirmChange(patientId: string, messageId: string): Promise<void>
export function undoSaved(patientId: string, messageId: string): Promise<void>
export type AssistantCardKind = 'invite' | 'sounds' | 'install' | 'late'
export function getAssistantCards(patientId: string): Promise<AssistantCardKind[]>

// sugestão ao responsável: createQuestion (spec 03)
// convite no chat: listRequests e answerRequest (spec 09)
// link /convite/:code, api/people.ts
export type InvitationPreview = { patientName: string; invitedBy: string; roles: Role[]; expiresAt: string; status: 'pending' | 'used' | 'expired' | 'canceled' }
export function getInvitation(code: string): Promise<InvitationPreview> // sem login; sem dado de saúde
export function acceptByCode(code: string): Promise<void> // com login; uso único
```

A conversa fica em memória por paciente e sobrevive à troca de paciente. Respostas simuladas por palavra: "mude a losartana" gera `confirm` (Losartana: "1 vez ao dia (08:00)" para "2 vezes ao dia (08:00 e 20:00)", só para responsável; para os outros, `no-permission`); "dei o remédio" sem nome, ou com dose diferente do plano, gera `choice`; "dei a losartana" grava (fora de turno, com a marca "fora do turno"; familiar, "registrado por familiar"); "quero deixar anotado que..." grava um relato, com "Só você e o responsável veem"; "falta fralda" grava item de Reposição (depois do back-end); "como foi ontem" traz `action` com fonte "Registros de ontem" apontando para `/tarefas`.

## Interações

1. **`ConfirmCard`:** título "Confirmar alteração", antes e depois, **Confirmar** e **Cancelar**. Confirmar chama `confirmChange` e vira "Alteração salva" com a linha do agente; Cancelar vira "Alteração cancelada". Nada é salvo nem avisado antes do toque.
2. **`SavedCard`:** mostra o que o assistente entendeu, "via assistente", a marca quando houver e **Desfazer** (prazo conferido no servidor). Registro tem também **Editar**.
3. **`ChoiceButtons`:** cada opção é um botão; ao tocar, vira mensagem da pessoa ("Losartana 50 mg") e o assistente continua. Depois de usado, os botões ficam desabilitados com a escolhida marcada por ícone `Check` e texto.
4. **`NoPermissionCard`:** "Só o familiar responsável pode fazer essa alteração." com **Sugerir ao responsável**; antes de enviar, pede permissão ("Posso enviar sua pergunta ao responsável? [Enviar] [Agora não]"); depois: "Enviei ao responsável. Você recebe a resposta na Caixa de entrada." Vai o texto da pessoa; se reescrito, passa antes pelo `RewriteCard`.
5. **`RewriteCard`:** original e reescrito lado a lado (no celular, empilhados), **Usar o reescrito** e **Manter o meu**.
6. **Erro:** "Não enviada · Tentar de novo" já existe; tentar de novo reenvia no mesmo lugar e o texto continua visível.
7. **Microfone negado:** "Libere o microfone nas configurações do navegador para ditar." fica sob o campo com `role="alert"`, o campo continua habilitado.
8. **`AgentLine`:** linha de 14px "Agente de registro ✓" (ícone `Check`; consultas: "Agente de consulta ✓") que é um `<details>`; abre com o que fez ("Salvou Losartana 50 mg, dada às 08:00", "Fonte: sua mensagem") e a fonte como link. Sempre visível, nunca some.
9. **`AssistantCard`** abaixo da saudação, um por vez: convite (**Aceitar**, **Recusar**), sons (`SoundsCard`), atraso ("Metformina das 12:00 está atrasada. **Registrar agora**" → `/registrar`, para quem recebe o atraso, spec 05).
10. **Emergência:** termos graves disparam por regra fixa (spec 10); a IA pode sugerir, nunca impedir.

## Estados

- Primeira vez: boas-vindas e 3 sugestões por papel.
- Pensando: três pontos e "Pensando…"; gravando: "Ouvindo…" no campo, a seta envia e o X cancela; transcrevendo: "Transcrevendo…"; campo e botão de enviar bloqueados enquanto responde.
- Sem internet: "O assistente precisa de internet. Você ainda pode registrar em Tarefas." A mensagem escrita fica guardada com "aguardando envio" e **não** é executada sozinha: ao reconectar, "Ainda quer enviar? [Enviar] [Descartar]". Termos graves disparam a emergência mesmo assim (specs 10 e 15).
- IA fora do ar: "O assistente está fora do ar. Registros, avisos e emergência seguem funcionando."
- Sem consentimento de IA: chat e microfone desligados, "O assistente está desligado. O responsável pode ligar em Ficha, Privacidade e dados."; as sugestões viram links para as telas.
- Cartão resolvido: "Aceito", "Recusado", "Ativado", "Desfeito": o botão some, a frase fica.
- Divisória vazia: não existe; só aparece onde há mensagem.

## Fora desta entrega

- IA real, voz com transcrição de servidor, histórico de dias anteriores vindo do back-end (aqui só o da sessão).
- O que o `ConfirmCard` realmente muda no Plano e o aviso ao responsável: só simulados.
- Foto da receita (spec 03).
- Desfazer a partir da auditoria (a lista fica em Privacidade e dados, spec 09).
- Atalho "Registrar agora" abrindo o formulário já preenchido.
- Botão flutuante do assistente nas outras telas.

## Pronto quando

- Cada nível de autonomia é alcançável digitando um pedido de exemplo; o nível 4 recusa e encaminha.
- Nada de nível 3 é gravado sem **Confirmar**; tudo de nível 2 tem **Desfazer**.
- Dose diferente do plano faz o assistente perguntar antes de gravar.
- A conversa de Dona Maria continua ao trocar para Seu José e voltar; divisórias separam os dias.
- Em 320px os botões dos cartões não cortam texto; em 1024px o `ConfirmCard` e o `RewriteCard` aparecem em duas colunas.
- Só com teclado dá para confirmar uma alteração, escolher uma opção e abrir os detalhes do agente.
- Sem internet, sem IA e sem consentimento mostram os textos acima.
- O microfone grava em azul e nenhum vermelho aparece nesta tela fora da emergência.

## Perguntas em aberto

1. A conversa fica 12 meses; quantos dias carregam na tela de cada vez?
2. O cartão de atraso fica nesta entrega ou só com as regras de atraso da Caixa de entrada?
3. Gravar em "Jeito dela" pelo assistente é nível 2 ou 3? O contrato não lista; aqui só o responsável edita, na ficha.
