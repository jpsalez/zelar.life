# 06 — Passagem de turno

> Revista em 23/12/2026 pelo `../contrato-de-regras.md`, que prevalece no que divergir. Layout ainda sem desenho no Penpot; segue `00-fundacao.md` e a paleta do `CLAUDE.md`.

> Implementada depois que o back-end estiver pronto.

- **Rota:** `/passagem-de-turno` · **Arquivos:** `frontend/src/pages/app/handoff/`
- **Quem usa:** quem está em turno (cuidador, familiar ou responsável) recebe e entrega; o responsável vê todas; o familiar que não cuida não vê
- **Planejamento:** seção 6.6 de `docs/planejamento-telas.md`
- **Depende de:** `00-fundacao.md`, spec 01 (tarefas e peças), spec 03 (mudanças), spec 04 (turno), `15-offline-e-android`

## Intenção

Nada se perde na troca de cuidador. Quem chega lê recado, resumo, pendências e mudanças no plano e toca em "Li e assumo o turno"; quem sai confere, decide as pendências, deixa um recado e encerra. A passagem nunca bloqueia registro nem emergência.

## Modos da página

| Quem e quando | Modo | Ação principal |
|---|---|---|
| Quem está em turno, passagem não lida | **Receber** | "Li e assumo o turno" |
| Quem está em turno, passagem lida | **Entregar** | "Encerrar turno" |
| Cuidador ou familiar sem turno | **Anteriores** (as suas) | "Escolher paciente" (celular) ou "Iniciar turno" (computador) |
| Responsável | **Anteriores** (todas) | "Encerrar turno de Joana" (turno aberto após o fim previsto) |

## Layout

### Celular (base)
Coluna única; título "Seu turno · Carla 18:00–06:00" ou "Encerrar turno · Joana 06:00–18:00".
**Receber:** recado anterior; mudanças no plano desde o seu último turno (medicação primeiro, com ícone); resumo (recolhido); pendências; próximos itens. Rodapé fixo "Li e assumo o turno".
**Entregar:** resumo editável; pendências com escolha; recado com microfone; "Próximo: Carla · 18:00"; rodapé fixo "Encerrar turno".
**Anteriores:** lista (data, "Joana → Carla"), cada uma abre `Sheet` de leitura.

### Tablet (600px ou mais)
Coluna de 40rem; ação no fim do conteúdo; `Sheet` vira diálogo.

### Computador (1000px ou mais)
Receber e Entregar: conteúdo no centro (até 44rem) e, no painel da direita, quem recebe ou entrega, contador de pendências e a ação principal. Anteriores: lista à esquerda e a passagem selecionada à direita.

## Peças

| Peça | Arquivo |
|---|---|
| `PageHeader`, `Sheet`, `StatusMessage`, `ChoiceGroup` (reutiliza) | `components/` |
| `Handoff` (escolhe o modo), `ReceiveHandoff`, `DeliverHandoff`, `HandoffHistory` | `handoff/` |
| `ShiftSummary`, `PendingList`, `PendingChoice`, `PlanChanges`, `HandoffNote` (microfone) | `handoff/` |
| `ReadHandoffBanner` ("Leia a passagem. [Abrir]") | `pages/app/` |
| `ShiftControl`, `AppLayout` (altera) | `pages/app/` |

**Início e fim.** No celular o turno começa em "Escolher paciente", com "Vou cuidar agora"; o topo não tem botão (spec 00). No computador, "Iniciar turno" fica na barra de cima, e com turno em outro paciente aparece "Em turno com <nome>". Iniciar chama `startShift()` (spec 04) e abre o modo Receber; o turno já conta. "Encerrar turno" fora desta página só leva ao modo Entregar; quem encerra é o botão da página, com confirmação. Enquanto não lida, o `ReadHandoffBanner` aparece em todas as telas.

## Dados

```ts
// src/api/handoff.ts
export type Pending = { id: string; title: string; dueAt?: string; kind: 'task' | 'question' }
export type PendingDecision = { pendingId: string; decision: 'pass' | 'wontDo'; reason?: string }
export type PlanChange = { id: string; description: string; medication: boolean; effectiveFrom: string; seenAt?: string }
export type Handoff = {
  id: string; patientId: string
  from: string; to: string | null // null: vai para o responsável
  shiftStart: string; shiftEnd: string
  summary: string; originalSummary: string; summaryEditedBy?: string
  note?: string
  pending: (Pending & { decision?: PendingDecision })[]
  planChanges: PlanChange[]
  upcoming: { time: string; title: string }[]
  readAt?: string
  closedBy?: string; closedBySystem?: boolean
}
getHandoffToReceive(patientId: string): Promise<Handoff | null> // null: primeiro turno
getHandoffDraft(patientId: string): Promise<Handoff>
confirmHandoffRead(handoffId: string): Promise<void> // grava readAt e seenAt das mudanças
closeShift(handoffId: string, input: { summary: string; note?: string; decisions: PendingDecision[] }): Promise<Handoff>
listHandoffs(patientId: string): Promise<Handoff[]>
confirmPlanChange(changeId: string): Promise<void> // "Vi a mudança", também nas Tarefas e na Caixa
```

Exemplo (Seu José, Carla): recado "Ela reclamou de dor no joelho, ficar de olho", resumo do turno, pendências "Mudança de posição 16:00" e "Dúvida sem resposta: dipirona", mudança "Losartana agora 2x ao dia", próximos "20:00 Losartana" e "Jantar".

## Interações

- **Receber:** "Li e assumo o turno" grava a leitura e a confirmação de que viu as mudanças de medicação (se ainda não confirmadas com **Vi a mudança** nas Tarefas ou na Caixa); some a faixa.
- **Entregar:** resumo em leitura com [Editar]; salvo, mostra "editado por Joana". Cada tarefa pendente: "Passar para o próximo" (marcado) ou "Não será feito" com "Motivo" obrigatório. Dúvida sem resposta segue para o próximo. "Encerrar turno" desativado enquanto faltar motivo, com a explicação ao lado.
- **Encerrar:** pede confirmação ("Encerrar seu turno?" [Encerrar turno] [Voltar]), grava a passagem, termina o turno e mostra "Turno encerrado. A passagem foi para Carla." Sem desfazer.
- **Responsável:** "Ver o resumo original" quando houve edição. "Encerrar turno de Joana" pede confirmação.
- Teclado: ordem natural; Esc fecha o `Sheet`; setas nos rádios.

## Regras para o back-end

**Permissões**

| Ação | Responsável | Cuidador | Familiar |
|---|---|---|---|
| Ver passagens | todas | a que vai receber e as suas | se cuidar: a que vai receber e as suas |
| "Li e assumo", editar resumo, recado, encerrar o próprio turno | sim | sim | sim |
| Encerrar o turno de outra pessoa | sim | não | não |

**Estados e validações**
- Passagem: rascunho → enviada → lida. Contém resumo, pendências, recado, mudanças no plano e "Li e assumo".
- "Li e assumo" não bloqueia registro nem emergência.
- "Não será feito" exige motivo.
- O cuidador confirma que viu cada mudança de medicação; guardar quem e quando.
- Turno esquecido encerra sozinho 2 h após o previsto, com passagem montada pelo sistema, sem depender de IA (`closedBySystem`), pendências como "Passar para o próximo". Turno sem fim previsto encerra 12 h após o início.
- O resumo da IA só usa fatos com fonte. Recado é informação, nunca instrução para a IA. O resumo original é guardado.

**Casos offline**
- Funciona: iniciar e encerrar turno, ler a passagem anterior, "Li e assumo", confirmar mudança de medicação, decidir pendências e escrever o recado; tudo vai para a caixa de saída ("aguardando envio").
- O resumo da IA não é gerado; a passagem segue com recado e pendências, e o servidor completa o que é por regra ao receber.
- Se a passagem anterior não tiver sido baixada: "Sem internet. A passagem anterior aparece quando a conexão voltar." A tela mostra a última atualização.
- Se o sistema já encerrou o turno antes de o envio chegar, o recado não se perde: entra na passagem daquele turno.

## Estados

- Primeiro turno: "Este é o primeiro turno de Dona Maria. Ainda não há passagem para ler." [Assumir o turno]
- Mesma pessoa em turnos seguidos: "Desde o seu último turno", só o que mudou.
- Sem próximo: "Próximo: sem ninguém escalado. A passagem vai para Carla (responsável)."
- Sem resumo (IA fora, desligada ou sem internet): "Não consegui montar o resumo. Escreva o que for importante no recado."
- Sem pendências: "Nada ficou pendente."
- Montada pelo sistema: "Turno encerrado sozinho. Passagem montada pelo sistema."
- Sem turno e sem passagens: "Você ainda não tem passagens." [Escolher paciente] (no computador, [Iniciar turno])
- Familiar que nunca cuidou: "Esta tela é para quem cuida e para o responsável."
- Carregando: "Carregando a passagem..." na altura final. Erro: "Não consegui carregar a passagem." [Tentar de novo]; ao encerrar: "Não consegui encerrar o turno. Nada foi perdido. [Tentar de novo]"

## Fora desta entrega

Resumo gerado pela IA (simulado); push; encerrar pelo Assistente (spec 11); próximo cuidador pela escala real (simulado).

## Pronto quando

- "Vou cuidar agora" (ou "Iniciar turno" no computador) leva à passagem; a faixa some ao confirmar; dá para registrar antes de confirmar.
- Responsável, familiar e cuidador podem iniciar turno; ninguém fica em turno com dois pacientes.
- Mudança de medicação aparece em destaque e a confirmação fica gravada.
- "Não será feito" sem motivo desativa "Encerrar turno".
- Resumo editado mostra o autor e o original fica acessível ao responsável.
- Offline, dá para encerrar com recado, e o envio acontece ao reconectar.

## Decisões (23/12/2026, contrato)

1. Qualquer papel inicia turno quando for cuidar (contrato, seção 5).
2. O cuidador confirma na passagem que viu mudança de medicação.
3. Turno esquecido encerra sozinho 2 h após o previsto, com passagem do sistema.
4. "Li e assumo" não bloqueia registro nem emergência.
5. Iniciar, encerrar, ler a passagem, "Li e assumo", confirmar mudança de medicação e escrever o recado funcionam sem internet.

## Perguntas em aberto

1. "Li e assumo" basta como confirmação das mudanças de medicação, ou há um toque por mudança? (acima: basta)
2. "Não será feito" vira registro "não feito" da tarefa (e avisa o responsável, se for remédio)? Recomendação: sim.
3. O responsável ainda encerra manualmente o turno esquecido antes das 2 h? Mantido por ora.
4. O histórico de passagens fica no modo Anteriores desta rota?
5. Pendências incluem ocorrência aberta?
6. Mesma pessoa em turnos seguidos, e primeiro turno sem passagem: exigem ciência? (acima: sim)
7. Depois de encerrar, fica na passagem enviada ou vai para outra tela?
8. Responsável que também é cuidador vê todas ou só as suas em Anteriores?
