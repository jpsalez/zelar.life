# 04 — Escala

> Revista em 23/12/2026 pelo `../contrato-de-regras.md`, que prevalece no que divergir. Visual: página "04 Escala" do Penpot, `00-fundacao.md` e `CLAUDE.md`.

- **Rota:** `/escala` · **Arquivos:** `frontend/src/pages/app/schedule/`
- **Quem usa:** o responsável monta a escala; o familiar só a vê; o cuidador vê a **Minha agenda** (seus plantões em todos os pacientes) e os horários abertos para se prontificar, sem nomes de outras pessoas
- **Planejamento:** seção 6.1 de `docs/planejamento-telas.md` (campos na 2.5)
- **Depende de:** specs 00 (casca móvel), 01 (`Sheet`, `PageHeader`, `Segmented`, `DayNavigator`, `ChoiceGroup`, `StatusMessage`), 05 (avisos), 06 (passagem), 09 (solicitações e cobertura), `15-offline-e-android`; `hooks/useIsDesktop.ts`

## Intenção

Responsável e familiar: ver quem cuida em cada período e o que está sem ninguém; ação principal do responsável, "Turno". Cuidador: ver os próprios plantões num lugar só; ação principal, **Confirmar** um plantão novo.

## Layout

### Celular (base)
`PageHeader` ("Escala" e `Segmented` Semana/Mês). Semana: `DayNavigator`, faixa de 7 dias (inicial, número e marcador coberto ou com vago, com ícone e `aria-label`) e a linha do tempo do dia: um bloco por turno ou vago, com a hora de início. Turno coberto em rosado médio; vago em cartão branco com contorno azul-escuro e "Sem ninguém"; em andamento em azul-escuro. Mês: grade de 7 colunas com marcadores; tocar escolhe o dia. Botão "Turno" (só responsável).

### Minha agenda (cuidador)
Casca móvel (spec 00); na tela, "Minha agenda" e `Segmented` Semana/Mês. **Precisa de você** com plantões a confirmar (**Confirmar** azul-escuro, **Não posso** em contorno). Depois os próximos dias: horário, paciente e situação. O detalhe (folha no celular, cartão flutuante no computador) traz horário, repetição, **Iniciar turno**, **Não posso** e **Ver o paciente**. No fim, **Plantões abertos** (todo horário vago dos pacientes dele, sem o responsável precisar oferecer), com **Me prontifico**. No computador, coluna de 44rem; no Mês, pontos nos dias com plantão e a lista do dia ao lado.

### Tablet (600px ou mais)
Coluna de 40rem; faixa com o dia abreviado ("qua") e Mês com o primeiro nome de quem cobre. Formulário e detalhe em diálogo.

### Computador (1000px ou mais)
Semana em grade: horas à esquerda e 7 dias, 00h a 24h, cabeçalho de dias fixo, hoje destacado e linha "Agora". Turno e vago são blocos; o que cruza a meia-noite aparece em dois, ligados ao mesmo detalhe. Clicar no vago (responsável) abre o formulário com dia e hora. Mês com até 2 turnos por célula e "+N". "Turno" no `PageHeader`.

## Peças

| Peça | Arquivo |
|---|---|
| `Sheet`, `PageHeader`, `Segmented`, `DayNavigator`, `ChoiceGroup`, `StatusMessage`, `TextField` | `components/` |
| `SchedulePage` (responsável e familiar), `MyAgendaPage` (cuidador) | `schedule/` |
| `WeekStrip`, `DayTimeline`, `WeekGrid`, `MonthView`, `ShiftBlock` | `schedule/` |
| `ShiftDetail`, `ShiftForm`, `ScopeSheet`, `dates.ts` | `schedule/` |

## Dados

`frontend/src/api/schedule.ts`:

```ts
type ShiftStatus = 'awaiting_confirmation' | 'scheduled' | 'in_progress' | 'done' | 'not_started' | 'canceled'
type Caregiver = { id: string; name: string }
type Shift = {
  id: string; seriesId?: string; caregiver: Caregiver
  start: string; end: string // fuso do paciente; o noturno pertence ao dia em que começou
  startedAt?: string; endedAt?: string; autoClosed?: boolean
  unscheduled?: boolean // iniciado fora da escala
  status: ShiftStatus; note?: string
}
type Gap = { start: string; end: string }
type MyShift = Shift & { patientId: string; patientName: string }
type OpenShift = Gap & { id: string; patientId: string; patientName: string }
type MyAgenda = { shifts: MyShift[]; open: OpenShift[] }
type Repeat =
  | { kind: 'none' } | { kind: 'daily' } | { kind: 'weekdays'; days: number[] }
  | { kind: 'rotation'; hoursOn: number; hoursOff: number } // 12x36
  | { kind: 'every_n_days'; every: number }
type ShiftInput = { caregiverId: string | null; start: string; end: string; repeat: Repeat; until: string | null; note?: string; agreementOnFile?: boolean } // caregiverId null = horário vago
type ShiftWarning = 'short_rest' | 'rotation_without_agreement' | 'over_44h' | 'overlap'
type Scope = 'this' | 'following'
type Schedule = { shifts: Shift[]; gaps: Gap[]; coverage: CoverageWindow[] } // CoverageWindow na spec 09

getSchedule(patientId: string, from: string, to: string): Promise<Schedule> // responsável e familiar
getMyAgenda(from: string, to: string): Promise<MyAgenda> // cuidador
getCaregivers(patientId: string): Promise<Caregiver[]>
checkShift(patientId: string, input: ShiftInput): Promise<ShiftWarning[]>
saveShift(patientId: string, input: ShiftInput, shiftId?: string, scope?: Scope): Promise<Shift[]>
cancelShift(patientId: string, shiftId: string, scope: Scope): Promise<void>
confirmShift(shiftId: string): Promise<Shift>
declineShift(shiftId: string, scope: Scope): Promise<void> // "Não posso"
volunteerForShift(openShiftId: string): Promise<ShiftRequest> // ver spec 09
startShift(patientId: string): Promise<Shift>
endShift(shiftId: string): Promise<Shift>
exportShifts(patientId: string, from: string, to: string): Promise<Blob>
```

Exemplo: Dona Maria (usuário responsável): Joana 06:00–18:00 em andamento; 18:00–22:00 vago; Carla 22:00–06:00 todo dia. Seu José (usuário cuidador): Carla em andamento, um plantão aberto e um aguardando confirmação.

## Interações

- Trocar de visão mantém a data; "Hoje" volta.
- Tocar no bloco abre o detalhe; o responsável edita e cancela (com confirmação). Série pergunta "Só este" ou "Este e os próximos".
- Formulário: pessoa (só quem tem papel de cuidador, ou "Qualquer cuidador"), data, início, fim ("termina no dia seguinte"), repetição, "Termina em", observação. No 12x36, a caixa "Há acordo escrito", que tira o aviso.
- **Avisos, sem impedir o Salvar:** menos de 11 h de descanso; 12x36 sem acordo escrito; mais de 44 h na semana; "A Joana já está nesse horário. Dois cuidadores juntos é permitido."
- Escalar uma pessoa cria o turno "Aguardando confirmação".
- **Não posso:** confirmação curta; o turno volta a vago e o responsável é avisado.
- **Me prontifico:** fica "Esperando aprovação do responsável", com Desfazer por 6 s. Na Escala o horário continua vago até aprovar.
- **Iniciar turno:** com "Vou cuidar agora" em "Escolher paciente" (spec 09), no detalhe do plantão ou, no computador, na barra de cima; a partir de 30 min antes. Fora da escala é permitido. Só quando quem inicia tem papel de cuidador aparece "Fora da escala. O responsável será avisado." e o aviso é enviado.
- **Encerrar turno:** pede confirmação.
- **Exportar turnos** (no menu da tela): período e planilha dos turnos realizados, com o texto "Não é folha de ponto."
- Teclado: setas na faixa e na grade; Enter abre; Esc fecha; bloco com nome, horário e situação no `aria-label`.

## Regras para o back-end

**Permissões**

| Ação | Responsável | Cuidador | Familiar |
|---|---|---|---|
| Ver a escala do paciente | sim | não | sim |
| Ver a própria agenda | | sim | |
| Criar, editar, cancelar, aprovar "me prontifico" | sim | não | não |
| Confirmar, "Não posso", "Me prontifico" | | sim | |
| Iniciar e encerrar turno | sim | sim | sim |

Iniciar turno não exige papel de cuidador (contrato, seção 5); a escala continua só para cuidadores. Para o cuidador, a resposta da API traz os horários abertos para se prontificar, sem nomes de outras pessoas, e não traz a escala do paciente.

**Estados e validações**
- Direto: `awaiting_confirmation` → `scheduled` (confirmou) ou vago ("Não posso"). Execução: `scheduled` → `in_progress` → `done`; `not_started` se não começou (aviso 30 min depois).
- Sem confirmação: aviso ao cuidador 24 h antes e ao responsável 12 h antes.
- "Me prontifico" não cobre o horário até ser aprovado.
- Pedido de "Me prontifico" sem aprovação vence em 2 dias ou 6 h antes do início, o que vier primeiro, e o turno continua vago.
- Turno vago avisa os cuidadores no resumo do dia; na hora, se começar em menos de 24 h.
- Uma pessoa fica em turno com um paciente por vez.
- Turno esquecido encerra sozinho 2 h após o fim previsto, com passagem montada pelo sistema (`autoClosed`). Sem fim previsto (fora da escala), encerra 12 h após o início.
- Horários no fuso do paciente; o noturno pertence ao dia em que começou.

**Casos offline**
- Disponível: agenda e escala baixadas dos próximos 7 dias, e iniciar e encerrar turno (caixa de saída, com a hora do fato).
- Exigem internet e ficam desativados: criar, editar, cancelar, confirmar, "Não posso", "Me prontifico", aprovar e exportar.
- Início recusado no envio (ex.: já em turno com outro paciente): fica na fila com o motivo.
- "Fora da escala" é avaliado no servidor (só para papel de cuidador) e o aviso sai no recebimento.

## Estados

- Vazio: responsável "Nenhum turno ainda." [Criar primeiro turno]; familiar "Nenhum turno ainda."; cuidador "Você não tem plantões marcados."
- Dia sem ninguém: um bloco "Sem ninguém" de 00:00 a 24:00.
- Carregando: "Carregando a escala..." ou "Carregando sua agenda...", com a faixa já desenhada. Erro: "Não foi possível carregar a escala." (ou "sua agenda") [Tentar de novo].
- Situação, sempre com ícone e texto: "Aguardando confirmação", "Agendado", "Em andamento", "Concluído", "Não iniciado", "Cancelado" (riscado).
- Sem permissão: familiar não vê botões; o cuidador nunca recebe a escala do paciente, a rota mostra a Minha agenda.
- Sem internet: agenda com a última atualização e ações desativadas com "Precisa de internet".
- Pedido de "Me prontifico" vencido: "Venceu", e o horário continua vago. Erro ao salvar: `FormError`, dados mantidos.

## Fora desta entrega

Avisos na Caixa de entrada (spec 05) e solicitações na aba Pessoas de Ficha e família (spec 09); troca direta entre cuidadores; turno pelo Assistente (spec 11); calendário externo (fora da versão 1); ponto e folha (fora do produto).

## Pronto quando

- Em 1024px a semana aparece em grade sem rolagem horizontal; em 375px, faixa e linha do tempo.
- O responsável cria com repetição, edita "Só este" e "Este e os próximos" e cancela.
- Turno 22:00–06:00 aparece certo nas duas visões.
- O cuidador vê só a Minha agenda e os horários abertos, sem nomes de outras pessoas; confirma, recusa com "Não posso" e se prontifica.
- "Me prontifico" só cobre o horário depois de aprovado.
- Os três avisos de jornada aparecem sem bloquear.
- Vago e coberto se distinguem sem cor; teclado cobre faixa, grade e formulário.

## Decisões

**23/12/2026 (agenda do cuidador):** o cuidador não vê a grade do paciente; vê a "Minha agenda". Responsável e familiar seguem com a escala.

**23/12/2026 (contrato):**
1. Responsável, familiar e cuidador podem iniciar turno quando forem cuidar, um paciente por vez; a escala continua só para cuidadores.
2. Escala direta com confirmação do cuidador; "Não posso" volta a vago e avisa, sem aprovação. Substitui "Passar este turno" e a situação "Esperando aceitar".
3. "Me prontifico" exige aprovação e não conta como coberto antes.
4. O pedido de "Me prontifico" sem aprovação vence em 2 dias ou 6 h antes; o turno continua vago.
5. Avisos de jornada, exportação dos turnos, um turno por vez e encerramento automático.

## Perguntas em aberto

1. Quem tem os dois papéis vê como? Recomendação: `Segmented` "Minha agenda | Do paciente".
2. Turno aguardando confirmação conta como coberto?
3. Depois de confirmar, "Não posso" continua livre até que antecedência?
4. Quem exporta os turnos, e em que formato? Recomendação: só o responsável.
5. Revezamento além de 12x36?
6. Editar ou cancelar turno passado ou em andamento? Adotado por ora: passado é só leitura.
