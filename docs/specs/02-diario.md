# 02 — Diário

- **Rota:** `/diario` · **Arquivos:** `frontend/src/pages/app/diary/`
- **Quem usa:** todos os papéis, só leitura. Ocupa no menu o lugar do antigo "Hoje", em todos os papéis.
- **Planejamento:** seção 6.5 (nota de 20/12/2026) de `docs/planejamento-telas.md` (registros na 2.4, escala na 6.1)
- **Depende de:** `00-fundacao.md` e `01-tarefas-e-registros.md` (`PageHeader`, `DayNavigator`, `StatusMessage`, `Sheet`, `RecordDetails`, `api/records.ts`)

## Intenção

Responder a "como ela está hoje?" sem excesso de informação: um resumo curto no topo e, abaixo, o que aconteceu, como o extrato de um app de banco. Ação principal: ler o resumo; a secundária, abrir uma entrada.

## Layout

Mesma família da Tarefas, em todos os tamanhos: uma coluna centralizada de até 44rem, a mesma margem de conteúdo (1.25rem no celular, 2rem a partir de 960px), `PageHeader` "Diário" e `DayNavigator`. Sem duas colunas no computador. Ritmo vertical com 0.5, 1 e 1.5rem.

```
Diário
‹  Hoje, dom 20 dez  ›

Manhã tranquila. Tomou os remédios no horário
e comeu bem. O banho atrasou 40 min.
Resumo do assistente · atualizado 11:30

Joana está cuidando desde 06:00

11:20  Lanche
       Aceitou tudo · Joana
10:40  Banho
       Feito, com atraso · Joana
09:15  Estado geral
       Animada · Joana
```

- **Resumo:** duas ou três frases em texto corrido (17px), sem cartão, borda nem ícone. Embaixo, a linha discreta "Resumo do assistente · atualizado 11:30" (14px, `--ink-soft`).
- **Quem cuida:** uma linha, "Joana está cuidando desde 06:00" ou "Sem ninguém cuidando agora". Este segundo caso em âmbar, com ícone e texto. Vermelho fica só para emergência (spec 10).
- **Linha do tempo:** da mais recente para a mais antiga. Grade de duas colunas, a da Tarefas sem o círculo: hora (largura fixa, algarismos tabulares) | texto. Primeira linha: o que aconteceu; segunda: detalhe e quem registrou ("Aceitou 3/4 · Joana"). Mesma altura mínima (3.5rem), padding e divisória das linhas da Tarefas. Sem ícone por tipo, sem cartões de números, sem filtros, sem seta.
- **Entram:** registros, início e fim de turno ("Joana iniciou o turno") e visitas ("Visita · Carla"). O estado geral aparece como uma entrada da linha do tempo, não como linha separada.

## Peças

| Peça | Situação | Arquivo |
|---|---|---|
| `PageHeader`, `DayNavigator`, `StatusMessage`, `Sheet` | reutiliza | `components/` |
| `RecordDetails` (registro só leitura), `describeData` | reutiliza | `tasks/RecordDetails.tsx`, `tasks/recordData.ts` |
| `Diary` (página: dia, entrada aberta, `Sheet`) | cria | `diary/Diary.tsx` |
| `DaySummary` (texto e "Resumo do assistente · atualizado") | cria | `diary/DaySummary.tsx` |
| `OnDuty` (quem cuida agora) | cria | `diary/OnDuty.tsx` |
| `Timeline` e `TimelineRow` | cria | `diary/Timeline.tsx`, `TimelineRow.tsx` |
| `useDiary` | cria | `diary/useDiary.ts` |
| `Diário` no menu de todos os papéis, ícone `BookOpen`, no lugar de "Hoje"; o atalho do Assistente passa a dizer "Diário" | altera | `navigation.ts` |

## Dados

```ts
// src/api/diary.ts
export type DiaryEntry = {
  id: string
  at: string // ISO
  kind: 'record' | 'shiftStart' | 'shiftEnd' | 'visit'
  title: string // "Lanche", "Joana iniciou o turno", "Visita · Carla"
  detail?: string // "Aceitou 3/4"
  by: string // "Joana"
  record?: CareRecord // só em kind 'record': abre no Sheet
}
export type Diary = {
  summary?: { text: string; updatedAt: string } // ausente: some da tela
  onDuty?: { caregiver: string; since: string } // ausente: "Sem ninguém cuidando agora"
  entries: DiaryEntry[] // mais recente primeiro
}
export async function getDiary(patientId: string, date: string): Promise<Diary> // date 'YYYY-MM-DD'
```

As entradas de registro saem dos mesmos registros simulados da Tarefas, para o que se marca lá aparecer aqui ao trocar o dia e voltar. Título e detalhe vêm de `describeData` e dos rótulos de `recordLabels.ts`. Turnos e visitas são simulados em `diary.ts`.

Exemplo (Dona Maria, hoje): resumo "Manhã tranquila. Tomou os remédios no horário e comeu bem. O banho atrasou 40 min." (11:30); "Joana está cuidando desde 06:00"; entradas como as do desenho acima, mais "Losartana dada · Joana" 08:05 e "Joana iniciou o turno" 06:00. Seu José: sem resumo (testa o estado), cuidada pela Carla.

## Interações

- **Tocar numa entrada de registro:** abre o registro num `Sheet`, só leitura, com `RecordDetails` (inclui o histórico de edições). Turno e visita não são tocáveis.
- **`DayNavigator`:** dias anteriores e hoje; sem futuro, o avançar fica desativado em hoje.
- **Teclado:** a linha do tempo é uma lista `<ol>`; entrada de registro é `button` (Tab, Enter, Espaço); Esc fecha o `Sheet` e o foco volta à entrada.

## Estados

- **Sem registros no dia:** "Nada registrado neste dia." (resumo e quem cuida, se houver, continuam).
- **Carregando:** "Carregando o diário..." (`StatusMessage`, altura reservada, sem salto).
- **Erro ao carregar:** "Não consegui carregar o diário." [Tentar de novo].
- **Resumo indisponível:** a linha do tempo aparece normalmente e o resumo some, sem mensagem de erro.
- **Sem ninguém cuidando:** "Sem ninguém cuidando agora" em âmbar, com ícone e texto.

## Fora desta entrega

Resumo gerado por IA de verdade; fotos; faixa de emergência (spec 10); filtros.

## Pronto quando

- Em 375px o resumo e a quem cuida aparecem sem rolar, e a linha do tempo começa logo abaixo.
- Em 1440px o layout é a mesma coluna de 44rem centralizada, com a mesma margem da Tarefas.
- Marcar uma tarefa nas Tarefas e abrir o Diário mostra a entrada nova no topo.
- Tocar numa entrada de registro abre o `Sheet` só leitura; Esc fecha e o foco volta.
- Sem resumo (Seu José), não há erro nem espaço vazio no lugar dele.
- Os quatro estados aparecem com o texto exato acima.
- Diário aparece no menu de todos os papéis, com `BookOpen`, no lugar de "Hoje".

## Decisões (20/12/2026)

1. **Feedback do usuário (20/12/2026):** o usuário escolheu o nome **Diário** e o modelo **resumo + linha do tempo**. Saíram do desenho do planejamento os quatro cartões de números, os filtros e a linha de estado geral (que virou entrada da linha do tempo).
2. Mesmo layout da Tarefas em todos os tamanhos: coluna única de 44rem, sem painel lateral no computador.
3. Sem ícone por tipo de entrada; a hora e o texto bastam.
4. Âmbar para "sem ninguém cuidando"; vermelho só para emergência.
