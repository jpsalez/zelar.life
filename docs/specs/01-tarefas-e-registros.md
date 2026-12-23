# 01 — Tarefas do dia e formulários de registro

> Revista em 23/12/2026 pelo `../contrato-de-regras.md`, que prevalece no que divergir.

- **Rota:** `/tarefas` (e `/tarefas#registrar` para abrir os tipos de registro) · **Arquivos:** `frontend/src/pages/app/tasks/` e `records/`
- **Quem usa:** responsável, cuidador e familiar registram a qualquer hora, com ou sem turno
- **Planejamento:** seção 6.4 de `docs/planejamento-telas.md` (tipos de registro na 2.4, atrasos na 6.2)
- **Depende de:** `00-fundacao.md`; `03-plano-de-cuidados.md` (origem das tarefas), `10-emergencia-e-sons.md` (valor crítico) e `15-offline-e-android`
- **Desenho aprovado:** Penpot, arquivo "New File 2", página "Tarefas"

## Intenção

Ver só o que falta fazer hoje e registrar com um toque; dizer quando algo não foi feito, ou só em parte, e por quê. É a única tela do dia (o Diário, spec 02, foi retirado em 22/12/2026).

## Layout

Segue `00-fundacao.md`, a paleta do `CLAUDE.md` e `prototipos/a/index.html`. Sem barra de filtros; progresso só como linha fina.

- **Computador (1000px ou mais):** menu, centro e contexto do paciente. Centro: título "Tarefas", data, "6 de 12 feitas" e linha de progresso de 3px; abaixo a régua do dia em coluna de até 44rem. Contexto: paciente, quem cuida, alertas do dia e, no pé, o cartão azul-escuro da próxima tarefa com "Fiz" (pêssego) e "Não fiz".
- **Celular e tablet:** casca móvel (spec 00), aviso de atraso em âmbar abaixo do nome, régua do dia e cartão "Próxima" fixo acima da hotbar com "Fiz" e "Não fiz".
- **Mudança de medicação:** o cuidador que ainda não confirmou vê, acima da régua, o que mudou e **Vi a mudança** (mesma confirmação da passagem e da Caixa de entrada; funciona sem internet).
- **Régua do dia:** por hora. Feitas em cinza com "Feita às 12:05 · Joana" e marca verde; "Em parte", "Não feita" e "Não observada" em cinza com o motivo e marca neutra; a fazer com círculo de 2.75rem; atrasada em âmbar com "Atrasada"; linha "Agora" (argila) entre passado e futuro. No celular as feitas ficam recolhidas ("Feitas").
- **Se necessário:** bloco rosado no fim ("Dipirona 500 mg · 1 de 4 nas últimas 24 h · desde 14:30") com "Dar agora".
- **Detalhe e formulário:** gaveta de 26rem (computador) ou folha de baixo (celular). Tocar a linha abre o detalhe; o círculo registra direto.
- **Aviso de registro** (8 s): diz o que foi salvo ("Banho registrado. [Desfazer]"), sem cobrir o cartão da próxima tarefa (spec 00).

## Peças

| Peça | Arquivo |
|---|---|
| `AppShell`, `PatientContext`, `NextTaskCard`, `Sheet`, `ScreenHeader`, `UndoToast`, `StatusMessage` (fundação) | `components/`, `day/` |
| `Tasks` (página: dia, seleção, gaveta) | `tasks/Tasks.tsx` |
| `DayRuler`, `TaskRow`, `AsNeededBlock` | `tasks/` |
| `TaskDetail`, `RecordSheet`, `RecordTypeList`, `RecordDetails` | `records/` |
| `RecordForm`, um formulário por tipo, `SkipForm` e `ReasonField` | `records/forms/` |
| `useTasks`, `useRecorder`, `useVitalsRanges`, `useDictation` | `records/`, `hooks/` |

## Dados

```ts
// src/api/records.ts
export type RecordType = 'medication' | 'meal' | 'bath' | 'vitals' | 'exercise' | 'sleep' | 'incident' | 'mood' | 'visit' | 'hygiene' | 'hydration' | 'repositioning' | 'diaper' | 'walk' | 'other' // cobre todo RoutineType da spec 03
export type RecordStatus = 'done' | 'partial' | 'notDone' | 'notObserved'
export type TaskStatus = 'pending' | RecordStatus // "atrasada" e "agora" são calculados, não são gravados
export type Task = {
  id: string // identifica a dose ou ocorrência
  kind: 'medication' | 'routine' | 'asNeeded'
  recordType: RecordType
  title: string; note?: string
  time: string; windowEnd?: string // "HH:mm", fuso do paciente
  lateToleranceMinutes: number // vem do plano
  professionalOnly: boolean
  planVersion: number
  status: TaskStatus
  record?: CareRecord
  asNeeded?: { takenLast24h: number; maxPerDay: number; availableFrom?: string }
}
export type VitalsRange = { normal: [number, number]; critical: [number, number] }
export type CareRecord = {
  id: string // gerado no aparelho; reenviar não duplica
  patientId: string; taskId?: string
  status: RecordStatus
  reason?: string // obrigatório fora de 'done'
  at: string // hora do fato (relógio do aparelho)
  createdAt: string // hora do lançamento
  receivedAt?: string // hora em que o servidor recebeu
  planVersion?: number
  note?: string
  photos: string[]
  by: { name: string; via: 'form' | 'assistant' }
  offShift: boolean; byFamily: boolean
  flags: ('possibleDoubleDose' | 'planChanged' | 'overLimit' | 'checkTime')[] // para o responsável conferir
  corrections: { name: string; at: string; reason: string; before: unknown }[]
  deletedAt?: string // desfeito (exclusão lógica)
  sync: 'waiting' | 'sent' | 'rejected'; rejection?: string
  data: RecordData // um formato por tipo, como já está em api/recordData.ts, sem os campos de "recusou"
}
export type RecordDraft = Pick<CareRecord, 'id' | 'taskId' | 'status' | 'reason' | 'at' | 'note' | 'photos' | 'planVersion' | 'data'>

getTasks(patientId: string, date: string): Promise<Task[]>
saveRecord(patientId: string, draft: RecordDraft): Promise<CareRecord>
correctRecord(recordId: string, draft: RecordDraft, correctionReason: string): Promise<CareRecord>
undoRecord(recordId: string): Promise<void>
getVitalsRanges(patientId: string): Promise<Record<string, VitalsRange>>
```

Dados de exemplo: plano de um dia inteiro de Dona Maria (remédios, refeições, banho, sinais, mudança de posição, caminhada e Dipirona "se necessário"); no Seu José parte dos registros é de outra cuidadora, para testar a correção.

## Interações

- **Círculo e "Fiz":** grava `done` com a hora de agora e os valores padrão; aparece "[o que foi salvo] registrado. [Desfazer]". Sinais vitais, sono, ocorrência e "Se necessário" abrem o formulário.
- **Tocar na linha:** abre o detalhe e o formulário, com tarefa e hora preenchidas. Tarefa registrada: quem pode corrigir vê o formulário com o campo obrigatório "Por que corrigir?"; os demais, só leitura com o histórico. Mostra "corrigido" quando houver correção e "Registrado pelo Assistente às 08:02" quando for o caso.
- **"Não fiz":** ao lado de "Fiz", no detalhe e no cartão da próxima. Abre "Não foi feito": tarefa e hora prevista, escolha entre **Não fiz** (marcada), **Em parte** e **Não observado**, "Por quê?" com frases prontas, texto obrigatório e hora. Frases por tipo: refeição ("Recusou comer", "Sem apetite", "Dormindo", "Passando mal"); medicação ("Recusou o remédio", "Vomitou", "Acabou o remédio", "Dormindo"); banho e exercício ("Recusou", "Muito cansada", "Passando mal"); sinais ("Sem o aparelho", "Recusou", "Dormindo"); outras ("Recusou", "Dormindo", "Passando mal").
- **Hora:** "HH:MM" em 24h, no fuso do paciente. Não aceita hora futura. Registro até 24 h atrás é livre, contadas da hora do fato até o lançamento no aparelho (não até o envio); mais antigo, só o responsável. Anterior ao momento de salvar mostra "registrado depois"; fora do horário previsto, "Previsto 12:00 · registrado 14:10".
- **Se necessário:** o detalhe mostra o motivo do plano, o intervalo mínimo e o máximo em 24 h corridas. "Dar agora" antes do intervalo mínimo avisa ("A última foi às 14:30. O intervalo é de 6 h.") [Dar assim mesmo] [Voltar]. No limite não há "Dar agora"; fica o link "Já foi dada", que exige justificativa, grava com `overLimit` e avisa o responsável.
- **Só profissional habilitado:** injetáveis e procedimentos mostram esse texto, com ícone, na linha e no detalhe. É só um aviso: não impede registrar.
- **Foto:** "Anexar foto" no formulário (lesão, pele).
- **Observação:** campo opcional em todo formulário; "Observação" solta grava na régua, no horário dela.
- **Sinais vitais:** fora do normal, "Acima do normal" (âmbar + ícone); crítico, "Faixa crítica" (vermelho + ícone). Salvar valor crítico pede "Está certo? [Está certo] [Corrigir]"; confirmado, dispara a emergência (spec 10).
- **Ditar:** microfone no motivo e na observação; o texto volta editável, o áudio não é guardado. Se falhar ou não houver permissão, a caixa segue por escrito.
- **Teclado:** Tab chega ao círculo e à linha; Enter e Espaço acionam; Esc fecha e devolve o foco.
- **Dias:** ontem abre com "Feitas" aberta e permite registrar o que estiver dentro do prazo; amanhã é só consulta.

## Regras para o back-end

**Permissões** (conferidas no servidor, em cada operação)

| Ação | Responsável | Cuidador | Familiar |
|---|---|---|---|
| Ver e registrar, "se necessário" | sim | sim | sim |
| Corrigir o próprio registro até 24 h | sim | sim | sim |
| Corrigir depois de 24 h ou o de outra pessoa | sim | não | não |
| Registrar fato com mais de 24 h | sim | não | não |
| Ver foto anexada | sim | sim | só as que ele enviou |

Sem consentimento do paciente não há registro. Quem perde o acesso não lê mais nada; os registros continuam com o nome.

**Estados e validações**
- `pending` → `done`, `partial`, `notDone` ou `notObserved`. Desfazer volta a `pending`, por exclusão lógica, dentro do prazo conferido no servidor.
- `reason` obrigatório nos três estados diferentes de `done`. Hora futura em relação ao lançamento no aparelho é recusada.
- Os prazos de retroativo, correção e desfazer contam pela hora do lançamento no aparelho.
- São guardadas três horas: do fato, do lançamento e do recebimento. Relógio do aparelho divergindo mais de 5 min do servidor: o registro é aceito com `checkTime` e mostra "conferir hora".
- Atraso: hora prevista (fim da janela) mais a tolerância do plano (padrão 60 min para medicação, 30 min para o resto).
- Uma dose tem um só registro ativo; o mesmo `id` reenviado não duplica. Segundo registro diferente da mesma dose: ficam os dois com `possibleDoubleDose` e o responsável é avisado.
- `offShift` e `byFamily` são calculados pelo servidor. A tela mostra "fora do turno" e "registrado por familiar".
- Correção sempre com motivo, guardando o valor anterior.
- Avisos gerados (tabela da seção 6 do contrato): medicação não dada, ocorrência, atraso, lembrete de dose.

**Casos offline**
- Disponível: tarefas e registros de hoje e dos 7 dias anteriores; todos os registros da tela, inclusive foto; lembretes de dose pelo próprio aparelho.
- Cada registro mostra "aguardando envio" e depois "enviado". Corrigir e desfazer offline, só o que ainda não foi enviado.
- O envio é automático, na ordem de criação; o servidor guarda a hora do fato, a do lançamento e a do recebimento.
- Se o remédio mudou ou foi suspenso desde a `planVersion` do aparelho, entra com `planChanged`.
- Recusado pelo servidor: fica na fila com o motivo.
- "Se necessário" acima do limite somando aparelhos: os dois ficam, marcados, com aviso.
- Acesso removido: aceita o que foi registrado antes da remoção; apaga os dados do aparelho na reconexão.
- A tela mostra a última atualização e avisa que o plano pode estar desatualizado.

## Estados

- **Dia sem tarefas:** "Nada marcado para este dia."
- **Carregando:** "Carregando as tarefas..." com altura reservada.
- **Erro ao carregar:** "Não consegui carregar as tarefas." [Tentar de novo].
- **Erro ao salvar:** "Não consegui salvar. Tente de novo." (formulário continua aberto).
- **Sem internet:** "Sem internet. Atualizado às 14:10. O plano pode estar desatualizado."
- **Envio recusado:** "Não foi enviado: [motivo]." no item.

## Fora desta entrega

Fila real e lembretes do aparelho (`15-offline-e-android`); push; registro pelo Assistente (spec 11; a tela só o exibe); Reposição (spec 13, depois do back-end); resumo do dia (chega na Caixa de entrada). Mapa corporal está fora da versão 1.

## Pronto quando

- Um toque no círculo grava, move para "Feitas", atualiza os contadores, e o Desfazer reverte.
- Responsável, cuidador e familiar registram sem turno; o registro mostra "fora do turno" e, para o familiar, "registrado por familiar".
- "Não fiz", "Em parte" e "Não observado" exigem motivo, tiram a tarefa de "atrasada" e o mostram na régua.
- Hora futura é recusada; mais de 24 h atrás só o responsável grava.
- Correção exige motivo, mostra "corrigido" e guarda o anterior.
- No limite do "se necessário" não há "Dar agora"; "Já foi dada" exige justificativa.
- Valor crítico confirmado abre a emergência.
- A gaveta ou folha fecha com Esc e o foco volta à linha.

## Decisões

**20/12/2026:** direção A; tarefa "Atrasada" em âmbar com ícone e texto; nome Tarefas no menu de todos os papéis; Desfazer por 8 s.

**22/12/2026:** Diário retirado; cada tarefa tem "Fiz" e "Não fiz", com frases prontas e texto obrigatório.

**23/12/2026 (contrato):**
1. Os três papéis registram a qualquer hora; saem a faixa "Inicie o turno para registrar." e os círculos desativados (substitui a decisão de 20/12).
2. Estados "em parte" e "não observado", além de "não feito".
3. Tolerância vem do plano.
4. Retroativo de 24 h; correção pelo autor até 24 h, sempre com motivo.
5. Foto no registro; marca "só profissional habilitado".
6. Offline com fila de envio (substitui "só a mensagem").
7. Medicação não dada avisa o responsável.

## Perguntas em aberto

1. Onde escolher "Em parte" e "Não observado": acima está a proposta (dentro de "Não foi feito"), que precisa ser desenhada. Refeição aceita pela metade vira "Em parte" sozinha?
2. Qual o prazo do Desfazer no servidor (a tela mostra 8 s), contado do lançamento no aparelho?
3. Quantas fotos por registro, e de que tamanho?
4. O ditado funciona sem internet?
5. Observação opcional e observação solta não estão no desenho aprovado: desenhar ou retirar.
