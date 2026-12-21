# 02 — Hoje

- **Rota:** `/hoje` · **Arquivos:** `frontend/src/pages/app/today/`
- **Quem usa:** todos os papéis, só leitura. Primeira tela dos familiares; para o cuidador fica em "Mais".
- **Planejamento:** seção 6.5 de `docs/planejamento-telas.md` (registros na 2.4, escala na 6.1)
- **Depende de:** `00-fundacao.md` e `01-agenda-e-registros.md` (`PageHeader`, `DayNavigator`, `Segmented`, `StatusMessage`, `Sheet`, `api/records.ts`)

## Intenção

Responder em 5 segundos a "Como ela está hoje?". Ação principal: ler o resumo; a ação secundária é filtrar a linha do tempo tocando num número do dia.

## Layout

### Celular (base)
`PageHeader` "Hoje" · `DayNavigator` · (faixa de emergência, se houver) · resumo do dia · "quem cuida agora" · números do dia · estado geral · linha do tempo.
O resumo é um bloco de texto em 17px com fundo `--mist`, sem borda nem ícone decorativo; embaixo "Atualizado 11:30" e o link "Ver de onde veio" (abre `Sheet` com os registros usados).
Os números do dia são **uma lista de 4 linhas** (não 4 cartões): ícone, nome, valor, estado em texto. Cada linha é um botão que filtra a linha do tempo; a linha ativa tem barra azul à esquerda e "Mostrando só remédios. [Limpar]" aparece acima da linha do tempo.

### Tablet (600px ou mais)
Coluna de 40rem. Os números do dia passam a 2 colunas de 2 linhas; o resto igual.

### Computador (960px ou mais)
Duas colunas (`minmax(0,1fr) 22rem`). Esquerda: resumo (texto em 19px), estado geral e linha do tempo com filtros em `Segmented` [Tudo] [Remédios] [Alimentação] [Sinais] [Sono] [Outros] e seletor "Pessoa". Direita, fixa (`position: sticky`): "Quem cuida agora" e os números do dia em coluna, que atuam como filtro da esquerda. Setas do `DayNavigator` ficam no `PageHeader`.

## Peças

| Peça | Situação | Arquivo |
|---|---|---|
| `PageHeader`, `DayNavigator`, `Segmented`, `StatusMessage`, `Sheet` | reutiliza | `components/` |
| `Today` (página: dia, filtro, carregamento por bloco) | cria | `today/Today.tsx` |
| `EmergencyBanner` | cria | `today/EmergencyBanner.tsx` |
| `DaySummary` (texto da IA, hora, fontes) | cria | `today/DaySummary.tsx` |
| `OnDuty` ("Joana está cuidando desde 06:00 · até 18:00" / "Sem ninguém agora") | cria | `today/OnDuty.tsx` |
| `DayFigures` (4 linhas-filtro) | cria | `today/DayFigures.tsx` |
| `Timeline` e `TimelineEntry` | cria | `today/Timeline.tsx`, `TimelineEntry.tsx` |
| `useAppContext` (`patient`, `user`) | reutiliza | `useAppContext.ts` |

## Dados

```ts
// src/api/records.ts (acrescenta ao arquivo da spec 01)
export type FigureStatus = 'ok' | 'warning' | 'critical'
export type DayFigures = {
  medication: { done: number; total: number; late: number; status: FigureStatus }
  food: { meals: number; fluidsMl: number; fluidsGoalMl?: number; status: FigureStatus }
  vitals: { pressure?: string; glucose?: number; status: FigureStatus } // "13x8", 110
  sleep: { hours: number; wakeUps: number; status: FigureStatus }
  mood?: { mood: 'cheerful' | 'normal' | 'down' | 'confused' | 'agitated'; at: string }
}
export type TimelineEntry = {
  id: string; at: string // ISO
  category: 'medication' | 'food' | 'vitals' | 'sleep' | 'other'
  title: string // "Losartana dada"
  detail?: string // "aceitou tudo"
  by: string; late?: boolean; visit?: boolean // visita não conta como cuidado
}
export async function getDayFigures(patientId: string, date: string): Promise<DayFigures>
export async function getTimeline(patientId: string, date: string): Promise<TimelineEntry[]> // mais recente primeiro

// src/api/digest.ts
export type DaySummary = { text: string; updatedAt: string; sources: string[] } // ids de TimelineEntry
export async function getDaySummary(patientId: string, date: string): Promise<DaySummary | null>

// src/api/schedule.ts (mínimo; a spec da Escala amplia)
export type OnDuty = { caregiver: string; from: string; until: string } | null
export async function getOnDuty(patientId: string): Promise<OnDuty>

// src/api/alerts.ts (simulado)
export async function getActiveEmergency(patientId: string): Promise<{ title: string; since: string } | null>
```

Exemplo (Dona Maria, hoje): "Manhã tranquila. Tomou os remédios no horário e comeu bem. O banho atrasou 40 min."; remédios 5 de 6, 1 atrasado (âmbar); alimentação 2 refeições, 650 de 1500 ml; PA 13x8, glicemia 110 (verde); sono 7 h, acordou 2 vezes; estado "Animada (09:15)"; timeline com lanche 11:20, banho 10:40 "com atraso", "Visita · Carla" 09:15, Losartana 08:05, "Joana iniciou o turno" 06:00. Seu José: 2 remédios, nenhum atrasado, sem estado geral. Os números e a timeline vêm dos mesmos registros da Agenda, e `getDaySummary` devolve o texto do exemplo; o resumo é regerado (900 ms) se houve registro depois de `updatedAt`.

## Interações

- Tocar numa linha de `DayFigures` filtra a `Timeline` por categoria; tocar de novo ou em "Limpar" tira o filtro. No computador, o `Segmented` e as linhas mostram o mesmo filtro.
- Setas do `DayNavigator`: dias anteriores (e hoje); sem futuro, o botão de avançar fica desativado em hoje.
- "Ver de onde veio" abre `Sheet` com as entradas de `sources`; no computador também `Sheet` (diálogo).
- "Sem ninguém agora" mostra, só para o responsável, o link "Abrir a Escala" (`/escala`).
- Teclado: linhas de números são `button` com `aria-pressed`; a timeline é uma lista `<ol>` na ordem do tempo; `Esc` fecha o `Sheet`.
- Resumo e números carregam em paralelo e **cada bloco tem o próprio estado**: o erro do resumo não derruba o resto.

## Estados

- **Carregando**: cada bloco mostra "Carregando..." na altura final (sem salto).
- **Sem registros no dia**: "Ainda não há registros hoje." (no passado: "Não houve registros neste dia."); os números mostram "—".
- **Sem turno agora**: "Sem ninguém agora" em vermelho com ícone; para o responsável com o link da Escala. (Vermelho aqui é decisão do planejamento.)
- **Resumo indisponível**: "Não consegui montar o resumo agora." [Tentar de novo]; o resto da tela segue.
- **Resumo em geração**: "Atualizando o resumo..." sobre o texto anterior.
- **Erro geral**: "Não consegui carregar o dia." [Tentar de novo].
- **Filtro sem resultado**: "Nada de remédios neste dia."
- **Emergência ativa**: faixa vermelha no topo: "Passando mal: Queda às 14:10" com ícone.
- **Estado dos números**: ícone e texto ("Tudo certo", "Atenção", "Faixa crítica"), nunca só cor.
- **Entrada de visita**: "Visita · Carla" com o rótulo "não é registro de cuidado".

## Fora desta entrega

Resumo gerado pela IA de verdade e suas fontes reais; disparo e tela cheia de "passando mal" (a faixa só lê `getActiveEmergency`); meta de líquidos editável no Plano (vem simulada); fotos; filtro por pessoa com pessoas reais (vem da equipe simulada).

## Pronto quando

- Uma consulta em 375px mostra o resumo e o estado de cada número sem rolar.
- Registrar na Agenda e voltar ao Hoje atualiza números e timeline.
- Filtrar por remédios deixa só remédios na timeline e a linha ativa fica marcada com texto, não só cor.
- Se `getDaySummary` falha, os números e a timeline continuam.
- Em 1024px a coluna direita fica fixa ao rolar a timeline; em 1920px o conteúdo não passa de 72rem.
- Para Seu José (cuidador) e Dona Maria (responsável) a tela abre sem botões de registro.

## Perguntas em aberto

1. Quais limiares deixam um número verde, amarelo ou vermelho (ex.: 1 remédio atrasado = amarelo; quantas refeições são "poucas")? Vêm do Plano?
2. Tocar numa entrada da linha do tempo abre algo (detalhe, histórico de edição) ou é só leitura?
3. Para onde vai a faixa de emergência ao tocar? A tela de "passando mal" (seção 6.2) não tem spec ainda.
4. O estado geral aparece como linha própria sobre a timeline (como no desenho) e também como entrada na timeline? Assumi só a linha.
5. O filtro "Pessoa" lista quem? Cuidadores e familiares que registraram no dia, assumi.
6. A foto de pele (só responsável e cuidadores) aparece aqui na timeline ou só no registro?
7. O cartão de Sono mostra o que se a noite é de ontem para hoje? Assumi o último registro de sono do dia.
