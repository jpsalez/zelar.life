# 07 — Relatório para o médico

- **Rota:** `/relatorio` · **Arquivos:** `frontend/src/pages/app/report/`
- **Quem usa:** Familiar responsável e Familiar. Só o responsável pode incluir fotos. O Cuidador não vê a tela.
- **Planejamento:** seção 6.7 de `docs/planejamento-telas.md` (e 2.6, 3)
- **Depende de:** spec 00; peças `PageHeader`, `Segmented`, `Sheet`, `StatusMessage`; dados de pressão, glicemia, adesão e registros da spec de registros/Diário (aqui simulados em `api/report.ts`)

## Intenção

Montar em um minuto um resumo confiável do período e levá-lo impresso ou em PDF à consulta. Ação principal: **Ver relatório**; depois, **Imprimir**. Os gráficos seguem a skill `dataviz`.

## Layout

### Celular (base)
Duas etapas na mesma rota, controladas por estado local (`step: 'setup' | 'report'`).
- **Montar:** `PageHeader` "Relatório para o médico"; "Período" com `Segmented` [7 dias] [30 dias] [Escolher] e, abaixo, o intervalo por extenso ("17 nov – 17 dez"); "Incluir" com caixas de marcar em uma coluna (linha de 44px); "Perguntas para o médico" com a lista e "Adicionar pergunta"; botão **Ver relatório** fixo acima do menu inferior (52px).
- **Relatório:** link "‹ Mudar opções" no topo; as 8 partes do planejamento em uma coluna, cada uma com título e linha fina; **Imprimir** e **Baixar PDF** fixos no rodapé no lugar de "Ver relatório". Gráficos com largura total e altura 11rem; a tabela de valores fica em `<details>` "Ver valores" abaixo de cada gráfico.
- "Escolher" abre `Sheet` com dois campos de data ("De", "Até"; no máximo 90 dias, "Até" não passa de hoje).

### Tablet (600px ou mais)
Coluna de 40rem. Caixas de "Incluir" em duas colunas. Gráficos com 14rem de altura. Botões fixos viram botões normais no fim do conteúdo.

### Computador (960px ou mais)
Duas colunas, sem a etapa "Ver relatório": à esquerda (22rem, `position: sticky`) as opções e as perguntas; à direita a **folha do relatório** já montada (fundo `--mist` em volta, folha branca com largura de 46rem e borda fina, como um A4), atualizada na hora ao mudar período ou itens. Imprimir e Baixar PDF ficam no `PageHeader`. O botão "Ver relatório" não existe nessa faixa.

### Impressão (A4)
`@media print` em `Report.module.css`: `@page { size: A4; margin: 16mm }`; esconde menu lateral, topo, menu inferior, opções e botões (classe global `.no-print` em `global.css`, aplicada pelo `AppLayout` em `sidebar`, `topbar` e `tabs`); a folha ocupa a largura toda, sem borda; fonte 11pt; cada parte com `break-inside: avoid`; `print-color-adjust: exact` nos gráficos; `<details>` impressos abertos. Cabeçalho com nome, idade, condições, alergias, período e data de geração no começo; "Página X" não é obrigatório.

## Peças

| Peça | Reutiliza ou cria | Arquivo |
|---|---|---|
| Página, controla etapa e opções | cria | `Report.tsx` |
| Opções (período, itens) | cria | `ReportOptions.tsx` |
| Perguntas para o médico | cria | `DoctorQuestions.tsx` |
| Folha do relatório (as 8 partes) | cria | `ReportSheet.tsx` |
| Gráfico de linha SVG com faixa normal | cria | `VitalsChart.tsx` |
| Tabela de adesão, tabela mín/média/máx | cria | `ReportTables.tsx` |
| `PageHeader`, `Segmented`, `Sheet`, `StatusMessage` | reutiliza | `src/components/` |

`VitalsChart` recebe `points`, `normal: { min, max }`, `unit` e `label`. SVG com `viewBox` e `width: 100%`; eixo x com datas (no máximo 6 rótulos), eixo y com 3 valores; faixa normal em `--mist` com o texto "Normal 90–139" dentro do gráfico; linha em `--ink`; pontos fora da faixa em `--warning`, **losango** em vez de círculo e valor escrito ao lado (estado nunca só por cor). Pressão desenha duas linhas (máxima cheia, mínima tracejada) com legenda em texto. `role="img"` com `aria-label` ("Pressão, 30 dias: 12 de 30 medidas fora da faixa"). Nada de biblioteca nova.

## Dados

`frontend/src/api/report.ts`:

```ts
export type ReportSection = 'summary' | 'medications' | 'vitals' | 'meals' | 'sleep' | 'mood' | 'incidents' | 'photos'
export type ReportRequest = { from: string; to: string; sections: ReportSection[] } // datas ISO
export type VitalPoint = { at: string; value: number; secondary?: number }
export type Adherence = { medication: string; percent: number; missed: { at: string; reason: string }[] }
export type ReportData = {
  patient: { name: string; age: number; conditions: string[]; allergies: string[] }
  generatedAt: string
  summary: { text: string; sources: string[] }
  adherence: Adherence[]
  medicationChanges: string[]
  pressure: VitalPoint[]; glucose: VitalPoint[]
  otherVitals: { name: string; min: number; avg: number; max: number; unit: string }[]
  meals: { acceptance: string; fluidMl: number; fluidGoalMl: number }
  sleep: { avgHours: number; moodDays: Record<string, number> }
  incidents: { at: string; severity: string; description: string; action: string }[]
  incomplete: boolean
}
export type DoctorQuestion = { id: string; text: string; author: string }
export function getReport(patientId: string, request: ReportRequest): Promise<ReportData>
export function listDoctorQuestions(patientId: string): Promise<DoctorQuestion[]>
export function addDoctorQuestion(patientId: string, text: string): Promise<DoctorQuestion>
```

Exemplo (Dona Maria, 17 nov–17 dez): pressão com 30 pontos entre 11/7 e 15/9 (7 acima da faixa), glicemia entre 82 e 190, losartana 96%, metformina 88% (2 doses perdidas: "recusou", "dormindo"), resumo simulado: "Tomou 94% das doses. A pressão passou de 14 por 9 em 7 dias, quase todos à noite. Recusou o almoço em 3 dias seguidos (8 a 10 dez)." com fontes "Registros de 8 a 10 dez". Perguntas: "A dor no joelho pode ser da medicação?" (Carla), "Pode trocar o horário da metformina?" (Ana). `getReport` espera 600 ms.

## Interações

- Mudar período ou caixa refaz `getReport` (com `useDeferredValue` no computador, para não piscar). "Escolher" abre o `Sheet`; "Aplicar" fecha e atualiza.
- "Fotos": só responsável; para o Familiar a caixa fica desabilitada com o texto "Só o responsável inclui fotos." Começa desmarcada.
- "Adicionar pergunta": campo de texto em linha dentro da lista (não `Sheet`), Enter envia, a pergunta entra no fim com o nome de quem escreveu.
- Imprimir: `window.print()`. Baixar PDF: o mesmo diálogo, com `document.title` temporário "Relatório Dona Maria 17 nov–17 dez" para o nome do arquivo. Teclado: tudo por Tab; o gráfico não é focável, os valores estão no `<details>`.

## Estados

- Carregando: "Montando o relatório…" (`StatusMessage`), o espaço da folha reservado para não saltar.
- Poucos dados (`incomplete`): faixa no topo da folha, "Relatório incompleto: há poucos registros neste período. Confira antes de levar." Não aparece na impressão do gráfico vazio; partes sem dados dizem "Sem registros neste período."
- Erro: "Não deu para montar o relatório. [Tentar de novo]".
- Nenhum item marcado: o botão "Ver relatório" fica desabilitado e a dica "Marque ao menos um item." aparece abaixo.
- Sem permissão (Cuidador abrindo `/relatorio`): "Este relatório é para a família." com link para o Assistente.
- Resumo: sempre com o selo de texto "Gerado por IA a partir dos registros" e "Fontes:" com os períodos. Sem diagnóstico nem recomendação.

## Fora desta entrega

- Resumo real por IA e "anotar a consulta" (o responsável conta ao Assistente o que o médico disse): spec 11 e back-end; aqui o resumo é texto fixo.
- Fotos no relatório: não há envio de fotos ainda; a caixa existe mas inclui "Sem fotos neste período."
- PDF gerado no servidor; "Baixar PDF" usa o diálogo de impressão.
- Atalho do Assistente "Gera o relatório do último mês".

## Pronto quando

- Em 320px e 375px, "Ver relatório" não cobre o último campo e as caixas de marcar têm 44px de altura.
- Em 1024px a folha aparece ao lado das opções e muda ao trocar 7 para 30 dias.
- A pré-visualização de impressão em A4 mostra só a folha, sem menus, sem corte de gráfico no meio e com 8 partes na ordem do planejamento.
- Todo ponto fora da faixa é losango com o valor escrito, e o `aria-label` do gráfico conta quantos.
- Sem erros de lint e sem rolagem horizontal; nenhuma dependência nova no `package.json`.

## Perguntas em aberto

1. O relatório precisa de endereço próprio (por exemplo `?de=…&ate=…`) para recarregar a página? Aqui o estado é só local.
2. "Baixar PDF" e "Imprimir" abrem o mesmo diálogo no protótipo; está bom ou há PDF próprio já nesta entrega?
3. O Familiar (não responsável) pode adicionar e apagar perguntas? O planejamento só mostra o nome de quem escreveu.
4. Metas e faixas normais (pressão, glicemia, líquidos) vêm do Plano (6.3); enquanto o Plano não existir, uso as faixas fixas do exemplo. Confirma?
