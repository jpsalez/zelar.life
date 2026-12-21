# 01 — Agenda do dia e formulários de registro

- **Rota:** `/agenda` e `/registrar` · **Arquivos:** `frontend/src/pages/app/agenda/`
- **Quem usa:** quem está em turno registra, em qualquer papel (a seção 6.8 deixa o familiar iniciar turno); fora de turno, todos só veem
- **Planejamento:** seção 6.4 de `docs/planejamento-telas.md` (tipos de registro na 2.4, atrasos na 6.2)
- **Depende de:** `00-fundacao.md`. É a **primeira tela a ser construída**: cria `Sheet`, `PageHeader`, `Segmented`, `DayNavigator`, `ChoiceGroup` e `StatusMessage` e sobe o estado do turno para o contexto do `AppLayout`.

## Intenção

O cuidador vê o que falta fazer hoje e registra com um toque ("✓ Dada", "✓ Feito"); quando precisa de mais detalhe, abre o formulário já preenchido. Ação principal: o botão do item que está "agora" ou atrasado.

## Layout

### Celular (base)
`PageHeader` "Agenda" · `DayNavigator` · barra de progresso com "8 de 14 feitos" · `Segmented` [Tudo] [Remédios] [Rotinas].
Lista numa coluna só, na ordem: atrasados fixados no topo, depois por horário; uma linha "Agora" separa feitos de pendentes; "Se necessário" fecha a lista. Cada item tem horário, ícone de estado com texto, título, detalhe e, se pendente, os botões ("✓ Dada" / "✓ Feito" e "Registrar").
Botão "Registrar" flutuante (`Link` para `/registrar`) acima do menu inferior, no canto do polegar. Formulário abre em `Sheet`.

### Tablet (600px ou mais)
Mesma lista, coluna de 40rem. O formulário vira diálogo centralizado (`Sheet` já faz isso). Botões do item ficam na mesma linha do título.

### Computador (960px ou mais)
Duas colunas: lista à esquerda (`minmax(0,1fr)`), painel fixo à direita (`24rem`, `position: sticky`). Tocar num item o seleciona e o formulário aparece no painel, sem `Sheet`; sem seleção, o painel mostra a lista de tipos de registro ("O que você quer registrar?"). O botão flutuante some; "Registrar" vira botão no `PageHeader`. O item selecionado fica com barra azul de 3px à esquerda. `/registrar` usa o mesmo painel, com a lista de tipos à esquerda.

### /registrar (todas as faixas)
Lista de tipos (Medicação, Refeição, Banho e higiene, Sinais vitais, Exercício, Sono, Ocorrência, Estado geral), cada um uma linha de 56px com ícone, nome e seta. Celular/tablet: tocar abre o `Sheet` com o formulário em branco. Computador: abre no painel direito.

## Peças

| Peça | Situação | Arquivo |
|---|---|---|
| `Sheet`, `PageHeader`, `Segmented`, `DayNavigator`, `ChoiceGroup`, `StatusMessage` | cria (fundação) | `components/` |
| `useIsDesktop` (`matchMedia` em 960px: escolhe entre `Sheet` e painel) | cria | `hooks/useIsDesktop.ts` |
| `Agenda` (página: estado do dia, filtro, seleção) | cria | `agenda/Agenda.tsx` |
| `AgendaList` (separadores "Agora", "Se necessário", progresso) | cria | `agenda/AgendaList.tsx` |
| `AgendaRow` (linha com estado e botões de um toque) | cria | `agenda/AgendaRow.tsx` |
| `RecordPage` (`/registrar`) e `RecordTypeList` | cria | `agenda/RecordPage.tsx`, `RecordTypeList.tsx` |
| `RecordPanel` (hospeda o formulário em `Sheet` ou no painel) | cria | `agenda/RecordPanel.tsx` |
| `RecordForm` (escolhe o formulário pelo tipo, salva, mostra o erro) | cria | `agenda/forms/RecordForm.tsx` |
| Um formulário por tipo: `MedicationForm`, `MealForm`, `BathForm`, `VitalsForm`, `ExerciseForm`, `SleepForm`, `IncidentForm`, `MoodForm` | cria | `agenda/forms/` |
| `ShiftBanner` ("Inicie o turno para registrar") | cria | `agenda/ShiftBanner.tsx` |
| `UndoToast` (Desfazer) | cria | `components/UndoToast.tsx` |
| `TextField`, `FormError`, classes `.button` | reutiliza | `components/` |
| Estado do turno | **sobe para o `AppLayout`** | `AppLayout.tsx`, `useAppContext.ts`, `ShiftControl.tsx` |

**Turno no contexto.** O `AppLayout` guarda `shifts: Record<patientId, Shift>` e expõe, no `AppContext`, `shift: Shift | null`, `startShift()` e `endShift()`. `ShiftControl` passa a receber `shift`, `onStart`, `onEnd` por props e não guarda mais estado. `AppContext` ganha também `onRecorded()`, que recalcula `summary` (`pending` e `late` passam a vir de `getAgenda`, para os números do atalho baterem com a Agenda).

## Dados

```ts
// src/api/records.ts
export type RecordType = 'medication' | 'meal' | 'bath' | 'vitals' | 'exercise' | 'sleep' | 'incident' | 'mood' | 'visit'
export type AgendaStatus = 'pending' | 'now' | 'late' | 'done' | 'doneLate' | 'skipped'
export type AgendaItem = {
  id: string
  kind: 'medication' | 'routine' | 'asNeeded'
  recordType: RecordType
  title: string // "Losartana 50 mg"
  note?: string // "Após o almoço"
  time: string // "HH:mm", ou início da janela
  windowEnd?: string // "10:00" (banho 09:00–10:00)
  status: AgendaStatus
  record?: CareRecord
  asNeeded?: { takenToday: number; maxPerDay: number; availableFrom?: string }
}
export type RecordData =
  | { type: 'medication'; outcome: 'given' | 'notGiven' | 'refused'; dose: string; reason?: 'vomited' | 'asleep' | 'ranOut' | 'other'; reasonText?: string }
  | { type: 'meal'; food: string; accepted: 'all' | 'threeQuarters' | 'half' | 'quarter' | 'refused'; fluidsMl: number }
  | { type: 'bath'; kind: 'shower' | 'bed' | 'seat'; outcome: 'done' | 'refused'; skin?: string }
  | { type: 'vitals'; systolic?: number; diastolic?: number; glucose?: number; temperature?: number; saturation?: number; weight?: number }
  | { type: 'exercise'; outcome: 'done' | 'refused'; minutes?: number; reaction?: string }
  | { type: 'sleep'; hours: number; wakeUps: number }
  | { type: 'incident'; description: string; severity: 'mild' | 'moderate' | 'severe'; actionTaken?: string }
  | { type: 'mood'; mood: 'cheerful' | 'normal' | 'down' | 'confused' | 'agitated' }
export type CareRecord = {
  id: string
  patientId: string
  agendaItemId?: string
  at: string // ISO: hora em que aconteceu
  recordedLate: boolean // "registrado depois"
  by: { name: string; via: 'form' | 'assistant' }
  data: RecordData
  edits: { name: string; at: string; before: RecordData }[]
}
export type RecordDraft = Pick<CareRecord, 'agendaItemId' | 'at' | 'data'>
export type VitalsRange = { normal: [number, number]; critical: [number, number] }

export async function getAgenda(patientId: string, date: string): Promise<AgendaItem[]> // date 'YYYY-MM-DD'
export async function saveRecord(patientId: string, draft: RecordDraft): Promise<CareRecord>
export async function updateRecord(recordId: string, data: RecordData): Promise<CareRecord>
export async function undoRecord(recordId: string): Promise<void>
export async function getVitalsRanges(patientId: string): Promise<Record<string, VitalsRange>>
```

Exemplo (Dona Maria, 17/12, Joana em turno): 08:00 Losartana 50 mg dada 08:05 (Joana); 08:00 Café da manhã "3/4 · 200 ml"; 09:00–10:00 Banho atrasado; 12:00 Metformina 850 mg "Após o almoço" (agora); 12:00 Almoço; 14:00 Mudança de posição; Dipirona "1 de 4 hoje, pode dar a partir de 14:30". Seu José (Carla cuida): 4 itens, 1 pendente, 0 atrasado. `saveRecord` demora 400 ms e o registro passa a aparecer em `getAgenda`.

## Interações

- **"✓ Dada" / "✓ Feito"**: chama `saveRecord` com a hora de agora e os valores do plano; a linha vira "Dada 12:05 · Joana" e aparece o `UndoToast` "Registrado. [Desfazer]" por 8 s (`role="status"`); Desfazer chama `undoRecord` e devolve a linha a pendente.
- **"Registrar"** (ou tocar na linha): abre o formulário do tipo, com o item e a hora de agora preenchidos. Tocar num item feito abre o mesmo formulário em edição (só se o cuidador for o autor e dentro de 2 h após o fim do turno; senão, só leitura com o histórico de edições). Registro do Assistente mostra "Registrado pelo Assistente às 08:02".
- **Hora anterior**: o campo de hora aceita qualquer horário do turno até agora; se for anterior ao momento de salvar, grava `recordedLate` e mostra a marca "registrado depois".
- **Sinais vitais**: ao digitar, o campo fora da faixa normal ganha texto "Acima do normal" (âmbar + ícone); na faixa crítica, "Faixa crítica" (vermelho + ícone). Salvar com valor crítico abre antes uma confirmação: "Pressão 24 por 12. Está certo? [Está certo] [Corrigir]".
- **Medicação**: `ChoiceGroup` [Dada] [Não dada] [Recusou]; escolhendo as duas últimas, aparecem os motivos em botões (Vomitou, Dormindo, Acabou, Outro) e "Outro" abre texto.
- **Teclado**: `DayNavigator` com setas como botões; `Esc` fecha `Sheet`; `Enter` salva; o foco vai ao primeiro campo ao abrir e volta à linha ao fechar. No computador, `↑`/`↓` na lista movem a seleção.
- **Dias**: passado mostra o feito (somente leitura fora da regra de edição); futuro é consulta, sem botões de registro.

## Estados

- **Fora de turno** (qualquer papel): `ShiftBanner` no topo: "Inicie o turno para registrar." com [Iniciar turno]; botões de registro desativados.
- **Dia sem itens**: "Nada marcado para este dia."
- **Carregando**: "Carregando a agenda..." (`StatusMessage`, com a altura da lista reservada).
- **Erro ao carregar**: "Não consegui carregar a agenda." [Tentar de novo].
- **Erro ao salvar**: o formulário continua aberto: "Não consegui salvar. O registro está guardado e será enviado quando a conexão voltar." (ver "Perguntas em aberto").
- **Estados do item** (ícone + texto, nunca só cor): "Pendente", "Agora", "Atrasado", "Dada 08:05 · Joana", "Feito com atraso 08:40", "Não dada · Vomitou". Atrasado em vermelho **não** é usado (vermelho é só emergência): usa âmbar com ícone.

## Fora desta entrega

Foto da pele; envio do registro guardado sem conexão (fila real); aviso por push e som de atraso; botão "Emergência" e "passando mal" (tela cheia); registro feito pelo Assistente (a tela só mostra registros dele nos dados simulados); "Observação de visita".

## Pronto quando

- Um toque em "✓ Dada" grava, atualiza a linha, o progresso e os números do atalho do Assistente, e o Desfazer reverte.
- Fora de turno, todos os botões de registro estão desativados e a faixa aparece; iniciar o turno no topo os ativa sem recarregar.
- O que libera o registro é estar em turno, não o papel: vale igual para Dona Maria (Carla responsável) e Seu José (Carla cuidadora).
- Em 1024px o formulário abre no painel direito; em 375px, no `Sheet`; Esc fecha e o foco volta à linha.
- Sinal vital crítico pede confirmação; hora anterior grava "registrado depois".
- O que se registra aparece em `getAgenda` ao trocar o dia e voltar.

## Decisões (20/12/2026)

1. "Agora" vai da hora marcada até o fim da tolerância; depois disso é "Atrasado", em âmbar.
2. `/registrar` mostra a lista de tipos; tocar abre o formulário.
3. Quem está em turno registra, em qualquer papel.
4. O "Desfazer" fica disponível por 8 s.
5. Sem conexão: só a mensagem; a fila real fica para o back-end.
6. "Estado geral" e "Observação de visita" ficam fora desta tela (entram pelo Assistente, spec 11); `MoodForm` não é construído agora.
7. Faixas dos sinais vitais: simuladas, com os padrões da seção 6.3, até o Plano existir.
8. Banho e exercício: situação feito ou recusou.
9. Responsável e familiar chegam à Agenda só por link (o menu deles segue a seção 5); o botão flutuante do Assistente não existe ainda, então o "Registrar" flutuante fica sozinho.
