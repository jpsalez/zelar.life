# 11 — Assistente: estados que faltam

- **Rota:** `/` (já construída) · **Arquivos:** `frontend/src/pages/app/assistant/`
- **Quem usa:** todos os papéis; o que cada um pode pedir segue a seção 3 e o turno.
- **Planejamento:** seções 2.2, 6 e 6.8 de `docs/planejamento-telas.md`
- **Depende de:** spec 00; spec 01 (`Sheet`, turno no contexto); spec 08 (`getMyInvitations`, `acceptInvitation`, `declineInvitation`); spec 10 (`SoundsCard`, `isEmergencyText`)

## Intenção

A tela já tem chat, atalhos, sugestões, microfone, cartão de registro e "Não enviada". Esta spec só fecha o que falta para cumprir 2.2, 6 e 6.8, **sem refazer o que existe**.

## O que já existe (não refazer)

`Assistant.tsx` (estado local, sugestões, "Pensando"), `ChatMessage.tsx` (balões, "Não enviada · Tentar de novo"), `Composer.tsx` (microfone toca e para, tempo `0:12`, texto no campo, dica de erro), `RecordCard.tsx` (Editar e Desfazer), `Shortcuts.tsx`. O microfone pulsa em **azul** (decisão posterior à seção 6).

## Lacunas

| # | Lacuna | Hoje | Passa a ser |
|---|---|---|---|
| 1 | Cartão de alteração para confirmar | não existe | `ConfirmCard` |
| 2 | Botões de escolha | não existe | `ChoiceButtons` |
| 3 | Fora de turno | não existe | `ShiftCard` |
| 4 | Sem permissão | não existe | `NoPermissionCard` |
| 5 | Erro de envio | existe; ao tentar de novo a mensagem vai para o fim | tentar de novo mantém a posição |
| 6 | Microfone negado | dica solta sob o campo | dica com `role="alert"`, texto abaixo |
| 7 | Divisórias por dia | não existe; conversa some ao trocar paciente | `DayDivider` + conversa contínua por paciente |
| 8 | Cartões do assistente | não existem | `AssistantCard` (convite, sons, instalar, atraso) |
| 9 | Linha de ação do agente | fixa "Agente de registro", sem detalhes | `AgentLine` com detalhes |
| 10 | Pensando e campo bloqueado | texto "Pensando" | "Pensando…" com três pontos; campo bloqueado |

## Layout

### Celular (base)
Tudo dentro da coluna do assistente (`.answer`). Cartões de alteração, de turno e de permissão ocupam a largura da resposta, com título em negrito, uma linha de texto e botões abaixo (52px, lado a lado se couberem, senão empilhados). Botões de escolha rolam em linhas que quebram (`flex-wrap`), cada um com no mínimo 44px de altura. A divisória do dia é uma linha fina com o texto centralizado ("Hoje", "Ontem", "ter 16 dez") em 14px `--ink-soft`; quando só há um dia, a de "Hoje" aparece antes da primeira mensagem.

### Tablet (600px ou mais)
Cartões com no máximo 28rem; botões de ação na mesma linha.

### Computador (960px ou mais)
Coluna de leitura de 44rem (já existente). Os cartões de alteração têm até 32rem e mostram a diferença em duas colunas ("Antes" / "Depois") em vez de uma frase. Os detalhes do agente abrem em linha, sem popover. Enter envia, Shift+Enter quebra linha (já existe); Tab percorre os botões dos cartões na ordem de leitura.

## Peças

| Peça | Reutiliza ou cria | Arquivo |
|---|---|---|
| Cartão de alteração (Confirmar, Cancelar) | cria | `ConfirmCard.tsx` |
| Botões de escolha | cria sobre `ChoiceGroup` | `ChoiceButtons.tsx` |
| Cartão "Você não está em turno" | cria | `ShiftCard.tsx` |
| Cartão "Só o responsável pode" | cria | `NoPermissionCard.tsx` |
| Cartões de convite, sons, instalar, atraso | cria; sons reutiliza `SoundsCard` (spec 10) | `AssistantCard.tsx` |
| Linha do agente com detalhes | cria (substitui o `<p>` de `RecordCard`) | `AgentLine.tsx` |
| Divisória de dia | cria | `DayDivider.tsx` |
| `Sheet` (como instalar) | reutiliza | `src/components/` |

## Dados

Mover `sendMessage` para `frontend/src/api/assistant.ts` e ampliar `Reply`:

```ts
export type AgentAction = { agent: string; summary: string; details: string[]; source?: { label: string; to: string } }
export type PlanChange = { title: string; before: string; after: string }
export type Reply = { text: string; record?: { title: string; detail: string } } & (
  | { kind?: undefined }
  | { kind: 'confirm'; change: PlanChange }
  | { kind: 'choice'; question: string; options: string[] }
  | { kind: 'needs-shift' }
  | { kind: 'no-permission'; suggestion: string }
) & { action?: AgentAction }
export type Message = { id: string; from: 'person' | 'assistant'; createdAt: string; failed?: boolean; /* + Reply */ }
export function getConversation(patientId: string): Promise<Message[]>
export function sendMessage(patient: Patient, text: string): Promise<Reply>
export function confirmChange(patientId: string, messageId: string): Promise<void>
export function suggestToResponsible(patientId: string, question: string): Promise<void>
export type AssistantCardKind = 'invite' | 'sounds' | 'install' | 'late'
export function getAssistantCards(patientId: string): Promise<AssistantCardKind[]>
```

A conversa fica em memória por paciente e sobrevive à troca de paciente. Respostas simuladas por palavra: "mude a losartana" gera `confirm` (Losartana: "1 vez ao dia (08:00)" para "2 vezes ao dia (08:00 e 20:00)", só para responsável; para os outros, `no-permission`); "dei o remédio" sem nome gera `choice` ("Qual remédio?": Losartana 50 mg, Metformina 850 mg, Sinvastatina 20 mg); "dei a losartana" em quem não está em turno gera `needs-shift`; "como foi ontem" traz `action` com fonte "Registros de ontem" apontando para `/diario`.

## Interações

1. **`ConfirmCard`:** título "Confirmar alteração", antes e depois, **Confirmar** (preto) e **Cancelar**. Confirmar chama `confirmChange` e vira "Alteração salva no plano" com a linha do agente; Cancelar vira "Alteração cancelada". Nada é salvo antes do toque.
2. **`ChoiceButtons`:** cada opção é um botão; ao tocar, vira mensagem da pessoa ("Losartana 50 mg") e o assistente continua. Depois de usado, os botões ficam desabilitados com a escolhida marcada por ícone `Check` e texto.
3. **`ShiftCard`:** "Você não está em turno." com **Iniciar turno** (inicia pelo contexto e repete o pedido guardado) e **Só tirar dúvida** (o assistente responde sem registrar e o cartão some).
4. **`NoPermissionCard`:** "Só o familiar responsável pode fazer essa alteração." com **Sugerir ao responsável**; antes de enviar, pede permissão ("Posso enviar sua pergunta ao responsável? [Enviar] [Agora não]"); depois: "Enviei ao responsável. Você recebe a resposta na Caixa de entrada."
5. **Erro:** "Não enviada · Tentar de novo" já existe; tentar de novo reenvia no mesmo lugar e o texto continua visível.
6. **Microfone negado:** "Libere o microfone nas configurações do navegador para ditar." fica sob o campo com `role="alert"`, o campo continua habilitado.
7. **`AgentLine`:** linha de 14px "Agente de registro ✓" (ícone `Check`; consultas: "Agente de consulta ✓") que é um `<details>`; abre com o que fez ("Salvou Losartana 50 mg, dada às 08:00", "Fonte: sua mensagem") e a fonte como link para a tela. Sempre visível, nunca some.
8. **`AssistantCard`** no topo da conversa do dia, abaixo da saudação: convite (**Aceitar**, **Recusar**), sons (`SoundsCard`), instalar (**Como instalar** abre `Sheet` com passos curtos do navegador, usa `beforeinstallprompt` quando existir), atraso ("Metformina das 12:00 está atrasada. **Registrar agora**" → `/registrar`, só para quem está em turno).

## Estados

- Primeira vez: boas-vindas e sugestões por papel (já existe; Familiar tem 2, o planejamento diz 3).
- Pensando: três pontos e "Pensando…"; transcrevendo: "Ouvindo…" no campo durante a fala; campo e botão de enviar bloqueados enquanto responde.
- Sem conexão: a mensagem fica "Não enviada · Tentar de novo".
- Cartão resolvido: "Aceito", "Recusado", "Ativado": o botão some, a frase fica.
- Divisória vazia: não existe; só aparece onde há mensagem.

## Fora desta entrega

- IA real, voz com transcrição de servidor, histórico de dias anteriores vindo do back-end (aqui só o da sessão).
- O que o `ConfirmCard` realmente muda no Plano e o aviso ao responsável (Caixa de entrada): só simulados.
- Atalho "Registrar agora" abrindo o formulário já preenchido (spec dos formulários).
- Botão flutuante do assistente nas outras telas (seção 5), que não está nesta lista.

## Pronto quando

- Cada um dos oito estados da lista é alcançável digitando um pedido de exemplo e tem o texto exato desta spec.
- A conversa de Dona Maria continua ao trocar para Seu José e voltar; divisórias separam os dias.
- Em 320px os botões dos cartões não cortam texto; em 1024px a diferença do `ConfirmCard` aparece em duas colunas.
- Só com teclado dá para confirmar uma alteração, escolher uma opção e abrir os detalhes do agente.
- O microfone grava em azul e nenhum vermelho aparece nesta tela fora da emergência.

## Perguntas em aberto

1. Responsável e Familiar pedindo "dei a losartana" estão sempre fora de turno? Se o Familiar só visita, o planejamento prevê "Observação de visita" sem turno; qual o comportamento do `ShiftCard` nesse caso?
2. Os cartões de convite, sons e instalar podem ser dispensados (por exemplo "Agora não")? O planejamento lista só os botões principais.
3. A conversa é uma só por paciente para sempre, ou existe limite de dias carregados?
4. O cartão de atraso ("Registrar agora") deve ficar nesta entrega ou só com as regras de atraso da Caixa de entrada?
5. "Sugerir ao responsável": quem chega ao responsável é a pergunta original ou um texto escrito pelo assistente?
