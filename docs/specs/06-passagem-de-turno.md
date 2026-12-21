# 06 — Passagem de turno

- **Rota:** `/passagem-de-turno` · **Arquivos:** `frontend/src/pages/app/handoff/`
- **Quem usa:** cuidador entrega e recebe; responsável vê todas as passagens e encerra o turno de quem esqueceu; familiar não vê (tabela da seção 3)
- **Planejamento:** seção 6.6 de `docs/planejamento-telas.md`
- **Depende de:** `00-fundacao.md` e `01-tarefas-e-registros.md` (turno no contexto, `PageHeader`, `Sheet`, `StatusMessage`, `UndoToast`). Usa `getTasks` para as pendências.

## Intenção

Nada se perde na troca de cuidador. Quem chega lê o recado, o resumo e as pendências e toca em "Li e assumo o turno"; quem sai confere o resumo, decide as pendências, deixa um recado e toca em "Encerrar turno".

## Modos da página

| Quem e quando | Modo | Ação principal |
|---|---|---|
| Cuidador, turno iniciado e passagem ainda não lida | **Receber** | "Li e assumo o turno" |
| Cuidador, turno iniciado e passagem lida | **Entregar** | "Encerrar turno" |
| Cuidador sem turno | **Anteriores** (as suas) | "Iniciar turno" |
| Responsável | **Anteriores** (todas) | "Encerrar turno de Joana" (só se há turno aberto) |

## Layout

### Celular (base)
Coluna única; título "Seu turno · Carla 18:00–06:00" (receber) ou "Encerrar turno · Joana 06:00–18:00" (entregar).
**Receber**, nesta ordem: recado do cuidador anterior; "Resumo do turno anterior" (recolhido, abre ao tocar); pendências (n); "Mudou no plano desde o seu último turno"; próximos itens. Rodapé fixo com "Li e assumo o turno" (alvo `--touch`, acima do menu inferior).
**Entregar**: resumo editável; pendências com escolha; recado com microfone; "Próximo: Carla · 18:00"; rodapé fixo com "Encerrar turno".
**Anteriores**: lista de passagens (data, "Joana → Carla"), cada uma abre `Sheet` só de leitura.

### Tablet (600px ou mais)
Coluna de 40rem; rodapé deixa de ser fixo e fica no fim do conteúdo, centralizado; `Sheet` vira diálogo.

### Computador (960px ou mais)
- **Receber/Entregar**: duas colunas (`minmax(0,1fr) 22rem`). Esquerda: o conteúdo na ordem acima, em coluna de leitura. Direita, fixa: quem recebe/entrega ("Próximo: Carla · 18:00"), contador "2 pendências", e a ação principal. O rodapé fixo do celular some.
- **Anteriores**: lista à esquerda (uma passagem por linha) e a passagem selecionada inteira à direita, sem `Sheet`.

## Peças

| Peça | Situação | Arquivo |
|---|---|---|
| `PageHeader`, `Sheet`, `StatusMessage`, `UndoToast`, `ChoiceGroup` | reutiliza | `components/` |
| `Handoff` (página: escolhe o modo) | cria | `handoff/Handoff.tsx` |
| `ReceiveHandoff`, `DeliverHandoff`, `HandoffHistory` | cria | `handoff/` |
| `ShiftSummary` (resumo da IA; leitura e edição) | cria | `handoff/ShiftSummary.tsx` |
| `PendingList` e `PendingChoice` (Passar para o próximo / Não será feito + motivo) | cria | `handoff/PendingList.tsx` |
| `HandoffNote` (recado com microfone, reaproveita a Web Speech do `Composer`) | cria | `handoff/HandoffNote.tsx` |
| `ReadHandoffBanner` ("Leia a passagem. [Abrir]"), no topo do `<main>` do `AppLayout` | cria | `pages/app/ReadHandoffBanner.tsx` |
| `ShiftControl` e estado do turno | **altera** (spec 01 o sobe ao contexto) | `ShiftControl.tsx`, `AppLayout.tsx` |

**Turno.** `Shift` ganha `handoffReadAt: string | null`. Em `AppLayout`: `startShift()` e `endShift()` continuam; novo `confirmHandoff()` grava `handoffReadAt`.
**Topo.** `ShiftControl` aparece para todos os papéis (decisão da seção 6.8: o familiar também inicia turno).
- Tocar em **"Iniciar turno"**: chama `startShift()` e navega para `/passagem-de-turno` (modo Receber). O turno já conta como iniciado; registrar e emergência não ficam bloqueados.
- Tocar em **"Encerrar turno"**: **não** encerra; só navega para `/passagem-de-turno` (modo Entregar). O turno acaba no botão "Encerrar turno" da página.
- Enquanto `shift && !handoffReadAt`, `ReadHandoffBanner` aparece em todas as telas internas.

## Dados

```ts
// src/api/handoff.ts
export type Pending = { id: string; title: string; dueAt?: string; kind: 'task' | 'question' }
export type PendingDecision = { pendingId: string; decision: 'pass' | 'wontDo'; reason?: string }
export type Handoff = {
  id: string; patientId: string
  from: string; to: string | null // null: vai para o responsável
  shiftStart: string; shiftEnd: string // ISO
  summary: string; originalSummary: string; summaryEditedBy?: string
  note?: string
  pending: (Pending & { decision?: PendingDecision })[]
  planChanges: string[]
  upcoming: { time: string; title: string }[]
  readAt?: string; closedBy?: string // responsável, se encerrou por ele
}
export async function getHandoffToReceive(patientId: string): Promise<Handoff | null> // null: primeiro turno
export async function getHandoffDraft(patientId: string): Promise<Handoff> // montado com os registros do turno
export async function confirmHandoffRead(handoffId: string): Promise<void>
export async function closeShift(handoffId: string, input: { summary: string; note?: string; decisions: PendingDecision[] }): Promise<Handoff>
export async function listHandoffs(patientId: string): Promise<Handoff[]> // responsável: todas; cuidador: as suas
```

Exemplo (receber, Seu José, Carla): recado de Joana "Ela reclamou de dor no joelho, ficar de olho", resumo "Tomou todos os remédios. Comeu bem no almoço, recusou o lanche. PA 13x8. Banho com 40 min de atraso.", pendências "Mudança de posição 16:00" e "Dúvida sem resposta: dipirona", plano "Losartana agora 2x ao dia", próximos "20:00 Losartana", "Jantar". Entregar (Joana): mesmas pendências, próximo "Carla · 18:00". `closeShift` demora 500 ms, grava a passagem e termina o turno.

## Interações

- **Receber**: "Li e assumo o turno" chama `confirmHandoffRead` e `confirmHandoff()`, some o banner e a página passa ao modo Entregar. Ao tocar na faixa "Leia a passagem" o foco vai ao título.
- **Entregar**: o resumo abre em modo leitura com [Editar]; editar troca por `textarea` com [Salvar] e [Cancelar] e, salvo, mostra "editado por Joana". Cada pendência de tarefa é um `ChoiceGroup` de rádio: (Passar para o próximo) já marcado, ou (Não será feito) que abre o campo obrigatório "Motivo". Dúvida sem resposta aparece fixa: "Dúvida sem resposta: dipirona. Segue para o próximo." Recado: campo de texto com microfone; "Encerrar turno" fica desativado se faltar um motivo, com a explicação ao lado.
- **Encerrar**: toca, chama `closeShift`, chama `endShift()`, e a página mostra a passagem enviada em modo leitura, com "Turno encerrado. A passagem foi para Carla." Sem desfazer (ação difícil de reverter).
- **Anteriores (responsável)**: ver a passagem; "Ver o resumo original da IA" aparece só quando `summaryEditedBy` existe. "Encerrar turno de Joana" abre confirmação: "Encerrar o turno de Joana? A passagem será montada com os registros. [Encerrar] [Voltar]" e grava `closedBy`.
- Teclado: ordem natural; `Esc` fecha o `Sheet`; os botões de rádio navegam por setas.

## Estados

- **Primeiro turno**: "Este é o primeiro turno de Dona Maria. Ainda não há passagem para ler." com o botão "Assumir o turno".
- **Mesma pessoa em turnos seguidos**: título "Desde o seu último turno" e só o que mudou.
- **Sem próximo cuidador**: "Próximo: sem ninguém escalado. A passagem vai para Carla (responsável)."
- **Resumo da IA indisponível**: "Não consegui montar o resumo. Escreva o que for importante no recado."; pendências e recado funcionam.
- **Sem pendências**: "Nada ficou pendente."
- **Cuidador sem turno e sem passagens**: "Você ainda não tem passagens." com [Iniciar turno].
- **Sem permissão** (familiar): "Esta tela é para quem cuida e para o responsável."
- **Carregando**: "Carregando a passagem..." na altura final.
- **Erro**: "Não consegui carregar a passagem." [Tentar de novo]; ao encerrar: "Não consegui encerrar o turno. Nada foi perdido. [Tentar de novo]".

## Fora desta entrega

Resumo gerado pela IA (texto simulado); push e alerta de "turno não encerrado" 30 min depois; encerrar pelo Assistente ("Encerra meu turno, avisa que..."); a escala real para saber o próximo cuidador (vem simulado); aviso por inbox ao próximo.

## Pronto quando

- "Iniciar turno" no topo leva à passagem; a faixa "Leia a passagem" aparece em outras telas e some ao confirmar; dá para registrar nas Tarefas antes de confirmar.
- "Encerrar turno" no topo não encerra; só encerra o botão da página, e uma pendência "Não será feito" sem motivo o desativa.
- Editar o resumo mostra "editado por [nome]" e o original fica acessível ao responsável.
- Em 1024px, "Receber/Entregar" tem a coluna direita fixa; "Anteriores" mostra lista e detalhe lado a lado.
- Familiar vê "sem permissão"; responsável não vê "Iniciar turno" no topo.
- Dona Maria (responsável) mostra todas as passagens; Seu José (cuidador) mostra o fluxo de receber/entregar.

## Perguntas em aberto

1. Onde fica o "histórico de passagens"? Assumi o modo Anteriores nesta rota; confirme.
2. Que tempo vale "o cuidador esqueceu de encerrar" para o responsável poder encerrar? Assumi: após o fim do turno escalado, sem tempo extra.
3. A "pendência" pode ser só tarefa das Tarefas e dúvida do Assistente? Há outras fontes (ocorrência aberta)?
4. Quando a mesma pessoa faz turnos seguidos, ainda há "Li e assumo"? Assumi que sim, com só as mudanças.
5. A ciência é exigida a quem assume o primeiro turno sem passagem? Assumi o botão "Assumir o turno".
6. Depois de encerrar, o cuidador vai para onde? Assumi: fica na passagem enviada.
7. O responsável que também é cuidador (Carla em Seu José) vê Anteriores só das suas? Assumi: papel de cuidador manda no paciente.
