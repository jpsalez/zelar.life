# 04 — Escala

- **Rota:** `/escala` · **Arquivos:** `frontend/src/pages/app/schedule/`
- **Quem usa:** Familiar responsável cria, altera e cancela turnos; Cuidador assume horário vago ("Me prontifico"); Familiar só vê. Todos veem a escala inteira do paciente.
- **Planejamento:** seção 6.1 de `docs/planejamento-telas.md` (campos na 2.5)
- **Depende de:** spec 01 (`Sheet`, `PageHeader`, `Segmented`, `DayNavigator`, `ChoiceGroup`, `StatusMessage`); `hooks/useIsDesktop.ts` (spec 01)

## Intenção

Ver quem cuida da pessoa em cada período e enxergar de relance o que está sem ninguém. A ação principal do responsável é "Turno" (criar); a do cuidador é "Me prontifico" num horário vago.

## Layout

### Celular (base)
`PageHeader` ("Escala" + `Segmented` Semana/Mês). Visão Semana: `DayNavigator` da semana ("‹ 14 – 20 dez ›"), faixa de 7 dias (segunda a domingo; inicial, número e marcador coberto ou com vago, sempre ícone + `aria-label`) e, abaixo, a linha do tempo do dia escolhido: um bloco por turno ou vago, na ordem, com hora de início à esquerda. Vago em âmbar, com texto "Sem ninguém" e, para o cuidador, **Me prontifico**. Visão Mês: grade de 7 colunas, número do dia com marcador; tocar escolhe o dia e a linha do tempo dele aparece abaixo. Botão flutuante "Turno" (só responsável) acima do menu inferior, fora do caminho do botão do Assistente.

### Tablet (600px ou mais)
Coluna de 40rem. A faixa de dias ganha o nome do dia por extenso ("qua") e a visão Mês usa células mais altas, com o primeiro nome de quem cobre. Formulário e detalhe em diálogo.

### Computador (960px ou mais)
A semana inteira vira grade: coluna de horas à esquerda e 7 colunas de dias, 00h a 24h, 1,5rem por hora (36rem de altura; a página rola, o cabeçalho de dias fica fixo). Turno é um bloco ocupando seu intervalo, com nome e horário; vago é bloco âmbar com "Sem ninguém"; o dia de hoje tem o cabeçalho em azul e uma linha da hora atual. Turno que cruza a meia-noite é cortado em dois blocos na grade, ligados pelo mesmo detalhe. Clicar num bloco abre o detalhe em diálogo; clicar num espaço vago (responsável) abre o formulário já com dia e hora. Visão Mês: grade com até 2 turnos por célula ("Joana 06–18") e "+N". Faixa de dias e linha do tempo do celular somem; "Turno" vai para o `PageHeader`.

## Peças

| Peça | Reutiliza / cria | Arquivo |
|---|---|---|
| `Sheet`, `PageHeader`, `Segmented`, `DayNavigator`, `ChoiceGroup`, `StatusMessage`, `TextField` | reutiliza | `components/` |
| Página; estado: visão, data de referência, dia escolhido, turno aberto | cria | `SchedulePage.tsx` |
| Faixa de dias (celular, tablet) | cria | `WeekStrip.tsx` |
| Linha do tempo do dia (turnos e vagos) | cria | `DayTimeline.tsx` |
| Grade da semana (computador) | cria | `WeekGrid.tsx` |
| Visão Mês (pontos no celular, células no computador) | cria | `MonthView.tsx` |
| Bloco de turno/vago, usado nas três | cria | `ShiftBlock.tsx` |
| Detalhe do turno (situação, quem, repetição, ações) | cria | `ShiftDetail.tsx` |
| Formulário de turno | cria | `ShiftForm.tsx` |
| Pergunta "Só este / Este e os próximos" | cria | `ScopeSheet.tsx` |
| Datas (semana da segunda, dias do mês, faixas) | cria, funções puras | `dates.ts` |

A rota `/escala` sai do `ComingSoon` em `App.tsx`. `ShiftControl` (iniciar turno) não muda.

## Dados

`frontend/src/api/schedule.ts`:

```ts
type ShiftStatus = 'scheduled' | 'awaiting_confirmation' | 'in_progress' | 'done' | 'not_started' | 'canceled'
type Caregiver = { id: string; name: string }
type Shift = {
  id: string; seriesId?: string; caregiver: Caregiver
  start: string; end: string // ISO; end pode ser no dia seguinte
  status: ShiftStatus; note?: string
}
type Gap = { start: string; end: string }
type Repeat =
  | { kind: 'none' }
  | { kind: 'daily' }
  | { kind: 'weekdays'; days: number[] } // 0 = domingo
  | { kind: 'rotation'; hoursOn: number; hoursOff: number } // 12x36
  | { kind: 'every_n_days'; every: number }
type ShiftInput = {
  caregiverId: string; start: string; end: string
  repeat: Repeat; until: string | null // null = nunca
  note?: string
}
type Scope = 'this' | 'following'
type Schedule = { shifts: Shift[]; gaps: Gap[]; coverageHours: number } // coverageHours: 24 padrão

getSchedule(patientId: string, from: string, to: string): Promise<Schedule> // gaps = cobertura menos turnos
getCaregivers(patientId: string): Promise<Caregiver[]>
saveShift(patientId: string, input: ShiftInput, shiftId?: string, scope?: Scope): Promise<Shift[]>
cancelShift(patientId: string, shiftId: string, scope: Scope): Promise<void>
volunteerForGap(patientId: string, gap: Gap): Promise<void> // pede aprovação; ver Perguntas
```

Exemplo, datas relativas a hoje: Dona Maria (usuário responsável): Joana (cuidadora) 06:00–18:00 em andamento hoje; hoje 18:00–22:00 vago; Carla 22:00–06:00 repetindo todo dia; amanhã 06:00–18:00 vago; Joana repete seg e qua. Seu José (usuário cuidador): Carla 08:00–20:00 hoje (em andamento), um vago à noite para testar "Me prontifico", e um turno "aguardando confirmação".

## Interações

- Trocar de visão mantém a data. As setas movem a semana ou o mês; tocar no título "Hoje" volta (como o `DayNavigator`).
- Tocar em um bloco abre `ShiftDetail` em `Sheet`; responsável vê Editar e Cancelar turno. Cancelar pede confirmação ("Cancelar o turno da Joana, qua 18:00–..?"). Turno de série pergunta antes "Só este" ou "Este e os próximos" (`ScopeSheet`), tanto ao editar quanto ao cancelar.
- **Me prontifico** (cuidador): envia, o bloco passa a "Aguardando aprovação do responsável" com texto, e há `Desfazer` por 6 s (padrão da fundação; ver Perguntas).
- Formulário de turno: pessoa (lista de `getCaregivers`), data, início, fim (fim menor que início cruza a meia-noite, com a frase "termina no dia seguinte"), repetição em `ChoiceGroup`, "Termina em" (data ou "Nunca"), observação. Repetição "Dias da semana" mostra 7 botões de dia; "Revezamento" mostra a opção "12 horas de trabalho, 36 de folga".
- Aviso (sem bloquear) ao salvar se já há outro cuidador no horário: "A Joana já está nesse horário. Dois cuidadores juntos é permitido."
- Teclado: na faixa de dias e na grade, setas movem entre dias/blocos; Enter abre; Esc fecha painéis. Na grade, cada bloco é um botão com nome, horário e situação no `aria-label`.

## Estados

- Vazio (nenhum turno na semana): responsável "Nenhum turno ainda." com [Criar primeiro turno]; demais "Nenhum turno ainda."
- Dia coberto: lista de blocos. Dia sem ninguém: um bloco âmbar "Sem ninguém" de 00:00 a 24:00.
- Carregando: `StatusMessage` "Carregando a escala..." com a faixa de dias já desenhada (sem salto). Erro: "Não foi possível carregar a escala." + "Tentar de novo".
- Situação do turno (texto + ícone, nunca só cor): "Agendado", "Aguardando confirmação", "Em andamento", "Concluído", "Não iniciado", "Cancelado" (riscado, com texto).
- Sem permissão: Familiar não vê "Turno", Editar nem "Me prontifico"; Responsável também não vê "Me prontifico". Sem aviso.
- Erro ao salvar: `FormError` no formulário, dados mantidos.

## Fora desta entrega

- Notificações e aprovação de "Me prontifico", "Confirmar/Não posso": são da Caixa de entrada (spec 05); aqui só o pedido é registrado.
- Alterar a cobertura necessária (ver Perguntas).
- Montar turnos pelo Assistente ("Coloca a Joana...").
- Alerta de turno não iniciado: depende de back-end e da spec 05.

## Pronto quando

- Em 1024px a semana toda aparece em grade, sem rolagem horizontal, com vagos em âmbar e hoje destacado; em 375px aparece a faixa de dias e a linha do tempo.
- O responsável cria turno com repetição, edita "Só este" e "Este e os próximos", e cancela; a escala muda em todas as visões.
- Turno 22:00–06:00 aparece correto na linha do tempo e em dois blocos na grade.
- O cuidador de Seu José toca em "Me prontifico" e vê o pedido; o responsável de Dona Maria não vê o botão.
- Vago e coberto se distinguem sem cor (ícone e texto) na faixa de dias, no mês e na grade.
- Navegação por teclado cobre faixa, grade e formulário, com foco devolvido ao bloco ao fechar.

## Perguntas em aberto

1. Onde o responsável define a cobertura necessária por paciente (padrão 24h)? A decisão 1 não indica tela. Aqui `coverageHours` vem fixo em 24.
2. "Me prontifico" aguardando aprovação não está na lista de situações do turno. Mostrar como bloco próprio (solução acima) ou só como notificação?
3. Confirmar/Não posso também aparecem na tela Escala, ou só na Caixa de entrada?
4. O que significa "revezamento"? Só 12x36, ou outros (24x48 etc.)?
5. Editar ou cancelar turno que já passou ou está em andamento é permitido?
6. "Me prontifico" tem "Desfazer" (ação simples do dia) ou pede confirmação (a fundação lista escala entre as ações difíceis de reverter)?
