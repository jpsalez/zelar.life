# 01 — Tarefas do dia e formulários de registro

- **Rota:** `/tarefas` (e `/tarefas#registrar` para abrir a lista de tipos) · **Arquivos:** `frontend/src/pages/app/tasks/`
- **Quem usa:** quem está em turno registra, em qualquer papel (a seção 6.8 deixa o familiar iniciar turno); fora de turno, todos só veem
- **Planejamento:** seção 6.4 (nota de 20/12/2026) de `docs/planejamento-telas.md` (tipos de registro na 2.4, atrasos na 6.2)
- **Depende de:** `00-fundacao.md`. É a **primeira tela a ser construída**: cria `Sheet`, `PageHeader`, `Segmented` (usado nas próximas telas), `DayNavigator`, `ChoiceGroup` e `StatusMessage` e sobe o estado do turno para o contexto do `AppLayout`.

## Intenção

O cuidador vê só o que falta fazer hoje, como numa lista de tarefas, e marca com um toque no círculo; quando precisa de mais detalhe, abre a tarefa e preenche o formulário. Ação principal: o círculo da primeira tarefa da lista.

## Layout

Menos informação de uma vez: sem barra de progresso e sem filtros. Uma margem só para tudo (título, seletor de dia, círculos, divisórias, cabeçalhos de seção): 1.25rem no celular e 2rem a partir de 960px, a mesma do topo do app. Botões só de ícone (setas, círculo) compensam o próprio padding com margem negativa, para o desenho do ícone alinhar com o texto.

### Todos os tamanhos
Coluna de leitura de até 44rem, centralizada a partir de 600px. Formulário e lista de tipos abrem sempre em `Sheet` (painel que sobe do rodapé no celular; diálogo centralizado a partir de 600px). Não há painel lateral.

- **Cabeçalho:** "Tarefas" à esquerda e, a partir de 960px, "Registrar" à direita. Abaixo, o seletor de dia ("‹ Hoje, dom 20 dez ›", com "Voltar para hoje" na ponta direita fora de hoje). Ritmo vertical com poucos valores (0.5, 1 e 1.5rem).
- **Lista:** só o que falta, atrasadas primeiro e depois por hora. Grade de três colunas: círculo (44px de área de toque, 24px desenhados) | hora (largura fixa, algarismos tabulares) | texto. Círculo e primeira linha de texto têm a mesma altura e ficam centralizados entre si. Altura mínima de 3.5rem, mesmo padding vertical em todas. Segunda linha, sob o nome: "Atrasado" (âmbar, ícone + texto) ou, nas feitas, "Dada 07:05 · Joana". Sem seta e sem marca para "agora".
- **Fim da lista:** "Se necessário" e "Feitas", recolhidas (`<details>`), como linhas da própria lista: mesma altura e divisória, texto em peso 600, contador ao lado, seta na ponta direita. "Feitas" aberta mostra o círculo preenchido; tocar abre o registro (edição ou leitura).
- **Tudo feito:** a frase "Tudo feito por hoje." aparece no lugar da lista e "Feitas" continua embaixo.
- **"Registrar":** no celular e tablet, botão flutuante no canto do polegar; a partir de 960px, botão no cabeçalho. Abre o `Sheet` com a lista de tipos (Medicação, Refeição, Banho e higiene, Sinais vitais, Exercício, Sono, Ocorrência); escolher um tipo troca o conteúdo pelo formulário. O atalho "Registrar" do Assistente leva a `/tarefas#registrar`, que abre esse `Sheet`.
- **Aviso "Registrado."** (`UndoToast`): centralizado na coluna, acima do botão flutuante (no computador, no pé da coluna).

## Peças

| Peça | Situação | Arquivo |
|---|---|---|
| `Sheet`, `PageHeader`, `Segmented` (usado nas próximas telas), `DayNavigator`, `ChoiceGroup`, `StatusMessage`, `UndoToast`, `Dock` | cria (fundação) | `components/` |
| `Tasks` (página: dia, seleção, Sheet) | cria | `tasks/Tasks.tsx` |
| `TaskList` (abertas, "Se necessário", "Feitas") e `TaskRow` (círculo, hora, nome) | cria | `tasks/TaskList.tsx`, `TaskRow.tsx` |
| `useTasks`, `useRecorder` (grava, edita, "Desfazer"), `useVitalsRanges` | cria | `tasks/` |
| `RecordSheet` (formulário ou lista de tipos no `Sheet`), `RecordTypeList`, `RecordDetails` (só leitura) | cria | `tasks/` |
| `RecordForm` e um formulário por tipo (`MedicationForm`, `MealForm`, `BathForm`, `VitalsForm`, `ExerciseForm`, `SleepForm`, `IncidentForm`) | cria | `tasks/forms/` |
| `ShiftBanner` ("Inicie o turno para registrar.", só o texto) | cria | `tasks/ShiftBanner.tsx` |
| `Tarefas` no menu de todos os papéis, ícone `ListChecks` | altera | `navigation.ts` |
| Estado do turno | sobe para o `AppLayout` (`useShifts`) | `AppLayout.tsx`, `useAppContext.ts` |

**Turno no contexto.** O `AppContext` expõe `shift: Shift | null`, `startShift()`, `endShift()` e `refreshSummary()`, que recalcula `summary` (`pending` e `late` vêm de `getTasks`, para os números do atalho baterem com a tela).

## Dados

```ts
// src/api/records.ts (dados de exemplo em recordsSeed.ts)
export type RecordType = 'medication' | 'meal' | 'bath' | 'vitals' | 'exercise' | 'sleep' | 'incident' | 'mood' | 'visit'
export type TaskStatus = 'pending' | 'now' | 'late' | 'done' | 'doneLate' | 'skipped'
export type Task = {
  id: string
  kind: 'medication' | 'routine' | 'asNeeded'
  recordType: RecordType
  title: string // "Losartana 50 mg"
  note?: string // "Após o almoço"
  time: string // "HH:mm", ou início da janela
  windowEnd?: string // "10:00" (banho 09:00–10:00)
  status: TaskStatus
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
  taskId?: string
  at: string // ISO: hora em que aconteceu
  recordedLate: boolean // "registrado depois"
  by: { name: string; via: 'form' | 'assistant' }
  data: RecordData
  edits: { name: string; at: string; before: RecordData }[]
}
export type RecordDraft = Pick<CareRecord, 'taskId' | 'at' | 'data'>
export type VitalsRange = { normal: [number, number]; critical: [number, number] }

export async function getTasks(patientId: string, date: string): Promise<Task[]> // date 'YYYY-MM-DD'
export async function saveRecord(patientId: string, draft: RecordDraft): Promise<CareRecord>
export async function updateRecord(recordId: string, data: RecordData, at: string): Promise<CareRecord>
export async function undoRecord(recordId: string): Promise<void>
export async function getVitalsRanges(patientId: string): Promise<Record<string, VitalsRange>>
```

Exemplo: plano de dia inteiro com horários reais (Dona Maria: 07:00 Losartana, 07:30 Café da manhã, 09:00–10:00 Banho, 10:00 Sinais vitais, 12:00 Almoço e Metformina, 14:00 Mudança de posição, 16:00 Lanche, 18:00 Caminhada, 19:30 Jantar, 20:00 Losartana, 21:00 Sinvastatina; Dipirona se necessário). A situação sai do relógio real com tolerância de 30 min: o que já passou vem registrado, menos o item mais recente, que fica atrasado. No Seu José (Carla cuida), parte dos registros é da Carla, para testar a edição. `saveRecord` demora 400 ms e o registro passa a aparecer em `getTasks`.

## Interações

- **Círculo:** registra com a hora de agora e os valores padrão; a tarefa vai para "Feitas" e aparece o `UndoToast` "Registrado. [Desfazer]" por 8 s (`role="status"`); Desfazer chama `undoRecord` e a tarefa volta. Para sinais vitais, sono e ocorrência, e para "Se necessário", o círculo abre o formulário.
- **Tocar na linha:** abre o formulário do tipo, com a tarefa e a hora de agora preenchidas (aqui ficam "não dada", "recusou", motivo, dose, hora). Numa tarefa feita abre o mesmo formulário em edição (só se o cuidador for o autor); senão, só leitura com o histórico de edições. Registro do Assistente mostra "Registrado pelo Assistente às 08:02". Na edição só a hora muda; o dia continua o do registro.
- **Hora:** campo de texto "HH:MM" em 24h. Em registro novo aceita qualquer horário do turno até agora; se for anterior ao momento de salvar, grava `recordedLate` e mostra "registrado depois".
- **Sinais vitais:** ao digitar, o campo fora da faixa normal ganha "Acima do normal" (âmbar + ícone); na faixa crítica, "Faixa crítica" (vermelho + ícone, o único vermelho da tela). Salvar com valor crítico pede antes: "Pressão 240 por 120. Está certo? [Está certo] [Corrigir]".
- **Medicação:** `ChoiceGroup` [Dada] [Não dada] [Recusou]; nas duas últimas aparecem os motivos (Vomitou, Dormindo, Acabou, Outro) e "Outro" abre texto.
- **Teclado:** Tab chega ao círculo e depois à linha; Enter e Espaço funcionam; Esc fecha o `Sheet` e o foco volta à linha; o foco vai ao primeiro campo ao abrir.
- **Dias:** ontem abre com "Feitas" aberta (somente leitura fora da regra de edição); amanhã lista tudo como consulta, sem círculo ativo.

## Estados

- **Fora de turno** (qualquer papel): faixa de uma linha "Inicie o turno para registrar."; círculos desativados. O botão "Iniciar turno" é o do topo.
- **Dia sem tarefas:** "Nada marcado para este dia."
- **Carregando:** "Carregando as tarefas..." (`StatusMessage`, com altura reservada).
- **Erro ao carregar:** "Não consegui carregar as tarefas." [Tentar de novo].
- **Erro ao salvar:** "Não consegui salvar. Tente de novo." (o formulário continua aberto).

## Fora desta entrega

Foto da pele; envio do registro guardado sem conexão (fila real); aviso por push e som de atraso; botão "Emergência" e "passando mal" (tela cheia); registro feito pelo Assistente (a tela só mostra registros dele nos dados simulados); "Observação de visita".

## Pronto quando

- Um toque no círculo grava, move a tarefa para "Feitas", atualiza os números do atalho do Assistente, e o Desfazer reverte.
- Fora de turno, os círculos ficam desativados e a faixa aparece; iniciar o turno no topo os ativa sem recarregar.
- O que libera o registro é estar em turno, não o papel (vale para Dona Maria e para Seu José).
- Em qualquer largura o formulário abre no `Sheet` (painel no celular, diálogo a partir de 600px); Esc fecha e o foco volta à linha.
- Sinal vital crítico pede confirmação; hora anterior grava "registrado depois".
- O que se registra aparece em `getTasks` ao trocar o dia e voltar.
- Tarefas aparece no menu de todos os papéis.

## Decisões (20/12/2026)

1. A tarefa fica "Atrasada" (âmbar, com ícone e texto) depois da tolerância de 30 min; "agora" não tem marca na lista.
2. "Registrar" abre a lista de tipos num `Sheet`; escolher um tipo abre o formulário.
3. Quem está em turno registra, em qualquer papel.
4. O "Desfazer" fica disponível por 8 s.
5. Sem conexão: só a mensagem; a fila real fica para o back-end.
6. "Estado geral" e "Observação de visita" ficam fora desta tela (entram pelo Assistente, spec 11); `MoodForm` não é construído agora.
7. Faixas dos sinais vitais: simuladas, com os padrões da seção 6.3, até o Plano existir.
8. Banho e exercício: situação feito ou recusou.
9. O botão flutuante do Assistente não existe ainda, então o "Registrar" flutuante fica sozinho.
10. **Feedback do usuário (20/12/2026):** "Agenda" lembrava "agendar algo", a tela tinha informação demais e não aparecia no menu do responsável. Passou a se chamar **Tarefas** (`/tarefas`, ícone `ListChecks`, no menu de todos os papéis) e segue o modelo de lista de tarefas: só o que falta, círculo para marcar, "Se necessário" e "Feitas" recolhidas; saíram a barra de progresso, o filtro e os botões dentro das linhas. A spec visual separada (`01-agenda-visual.md`) deixou de valer.

11. **Feedback do usuário (20/12/2026, 2):** o espaço estava mal dividido. Uma margem de conteúdo só; coluna de 44rem centralizada; formulário e tipos sempre em `Sheet` (sai o painel lateral, a rota `/registrar` e a página `RecordPage`); linha em três colunas (círculo, hora, texto); "Se necessário" e "Feitas" como linhas da lista.
