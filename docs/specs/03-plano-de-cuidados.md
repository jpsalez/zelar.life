# 03 — Plano de cuidados

> Revista em 23/12/2026 pelo `../contrato-de-regras.md`, que prevalece no que divergir.

- **Rota:** `/plano` · **Arquivos:** `frontend/src/pages/app/plan/`
- **Quem usa:** o responsável edita e vê o Histórico; cuidador e familiar só leem
- **Planejamento:** seção 6.3 de `docs/planejamento-telas.md` (campos na 2.3)
- **Depende de:** spec 01 (`Sheet`, `Segmented`, `FormError`), `DayLayout`, spec 09 (alergias), spec 13 (Reposição, depois do back-end), `15-offline-e-android`
- **Desenho aprovado:** Penpot, página "Plano de cuidados"

## Intenção

A fonte da verdade do cuidado: dela saem tarefas, lembretes, atrasos e respostas. A ação principal do responsável é adicionar medicação; a de quem só lê é achar um remédio ou contato e, se preciso, ligar ou **Sugerir ao responsável**.

## Layout

Desenho do Penpot, fundação (direção A) e paleta do `CLAUDE.md`. A tela fica dentro do `DayLayout`, com o contexto do paciente.

### Celular (base)
Casca móvel (spec 00) e abas (`Segmented` em pílula, rola na horizontal): Medicações, Rotinas, Cuidados, Contatos e, só para o responsável, Histórico. Uma linha por item (nome, até duas linhas de apoio, seta). Medicações em "Ativas", "Se necessário" e "Suspensas" (recolhida). Tocar abre o detalhe em folha de baixo. A barra fixa mostra as ações do responsável (**+ Medicação** e **Foto da receita**; nas outras abas com formulário, o botão da aba; em Histórico, Cuidados e Contatos não há barra). Para quem só lê, volta o cartão "próxima tarefa" e, no pé da lista, **Sugerir ao responsável**. Formulários em folha de 88dvh com pé fixo ("Como vai ficar" e **Salvar**).

### Tablet (600 a 999px)
Igual ao celular, em coluna de 40rem; folha de 32rem.

### Computador (1000px ou mais)
Lista no centro (até 44rem) e contexto do paciente à direita, **sem o cartão da próxima tarefa**. Cabeçalho com título e o botão da aba (só responsável). Detalhe na gaveta de 26rem. Formulários em diálogo de 40rem (corpo rola, pé fixo); suspender, excluir e foto da receita em diálogo de 32.5rem. A foto da receita fica no bloco no pé da lista de medicações.

## Peças

| Peça | Arquivo |
|---|---|
| `Sheet` (`drawer`, `form`, `dialog`), `Segmented`, `FormError` | `components/` |
| `Field`, `Chips`, `MultiChips`, `Notice`, `FormSection`, `FormFooter` | `components/` e `plan/` |
| `PlanPage`, `PlanHeader`, `usePlan` | `plan/` |
| `MedicationsTab`, `RoutinesTab`, `CareNotesTab`, `ContactsTab`, `HistoryTab` | `plan/` |
| `PlanRow`, `PlanSection`, `ItemDetail`, `PlanMessage`, `PlanSkeleton`, `PrescriptionCard` | `plan/` |
| `MedicationForm`, `ScheduleFields`, `TimesField`, `ToleranceField`, `EffectiveFrom`, `medicationDraft.ts` | `plan/` |
| `RoutineForm`, `TypePicker`, `VitalsFields`, `LimitField`, `DaysFields`, `routineDraft.ts`, `daysDraft.ts` | `plan/` |
| `SuspendForm`, `DeleteConfirm`, `PrescriptionStatus`, `PlanSheet`, `planPanels`, `planView.ts` | `plan/` |
| Frases de resumo e rótulos | `utils/planText.ts` |

## Dados

`frontend/src/api/plan.ts`:

```ts
type Days =
  | { kind: 'every_day' }
  | { kind: 'weekdays'; days: number[] } // 0 = domingo
  | { kind: 'every_n_days'; every: number; from: string }
type Schedule =
  | { kind: 'fixed'; times: string[] }
  | { kind: 'interval'; everyHours: number; startsAt: string } // conta do primeiro horário e atravessa a meia-noite
  | { kind: 'as_needed'; reason: string; minIntervalHours: number; maxPerDay: number } // 24 h corridas
type Medication = {
  id: string; name: string; strength: string; form: string; amount: number
  route: string; schedule: Schedule; days: Days
  condition: 'none' | 'fasting' | 'before_meal' | 'after_meal'
  duration: { kind: 'continuous' } | { kind: 'period'; until: string }
  lateToleranceMinutes: number; prescribedBy?: string; notes?: string
  status: 'active' | 'suspended'; suspendedReason?: string; createdAt: string
}
type RoutineType = 'meal' | 'bath' | 'hygiene' | 'vitals' | 'exercise' | 'hydration' | 'repositioning' | 'diaper' | 'walk' | 'other'
type Range = { min?: number; max?: number }
type Routine = {
  id: string; type: RoutineType; name: string
  timing: { kind: 'fixed'; time: string } | { kind: 'window'; from: string; to: string }
  recurrence: Days | { kind: 'every_hours'; hours: number }
  instructions?: string; lateToleranceMinutes: number
  vitals?: { measure: VitalKind[]; normal: Partial<Record<VitalKind, Range>>; critical: Partial<Record<VitalKind, Range>> }
  status: 'active' | 'suspended'; suspendedReason?: string; createdAt: string
}
type CareNote = { id: string; kind: 'restriction' | 'protocol'; title: string; text: string }
type HistoryEntry = { id: string; at: string; effectiveFrom: string; by: string; what: string; before?: string; after?: string; reason?: string }
type CarePlan = { version: number; medications: Medication[]; routines: Routine[]; notes: CareNote[] } // contatos vêm da Ficha (tipo Contact, spec 09)
type PlanItem = { kind: 'medication' | 'routine'; id: string }

getPlan(patientId: string): Promise<CarePlan>
getPlanHistory(patientId: string): Promise<HistoryEntry[]>
saveMedication(patientId: string, input: Omit<Medication, 'id' | 'status' | 'createdAt'> & { id?: string }, effectiveFrom: string): Promise<Medication>
saveRoutine(patientId: string, input: Omit<Routine, 'id' | 'status' | 'createdAt'> & { id?: string }, effectiveFrom: string): Promise<Routine>
suspendPlanItem(patientId: string, item: PlanItem, reason: string, effectiveFrom: string): Promise<void>
reactivatePlanItem(patientId: string, item: PlanItem, effectiveFrom: string): Promise<void>
deletePlanItem(patientId: string, item: PlanItem): Promise<void> // só nas primeiras 24 h
readPrescription(photo: File): Promise<Omit<Medication, 'id' | 'status' | 'createdAt'>[]>

// api/questions.ts: dúvidas e sugestões ao responsável
type Question = {
  id: string; patientId: string; text: string
  by: string; createdAt: string
  answer?: { text: string; by: string; at: string } // sem resposta: pendente
}
createQuestion(patientId: string, text: string): Promise<Question> // qualquer membro
answerQuestion(questionId: string, text: string): Promise<Question> // só o responsável, uma vez
listQuestions(patientId: string): Promise<Question[]> // responsável: todas; os demais: as próprias
```

Exemplo (Dona Maria): Losartana 50 mg 08:00 e 20:00, tolerância 60 min; Metformina 850 mg 08:00, 12:00 e 20:00, após a refeição; Dipirona 500 mg "se dor ou febre", mín. 6 h, máx. 4; Sinvastatina suspensa. Rotinas: Banho 09:00–10:00; Pressão e glicemia 07:30. Seu José: plano menor (só leitura).

## Interações

- Aba é estado da página, não da URL.
- **Nova medicação:** só **Nome**, **Dose** e **Horários** (com o "Quando"); o resto (forma, via, dias, condição, duração, tolerância, quem prescreveu, observação, "Vale a partir de") fica em **Mais opções**, com os valores padrão.
- **Sugerir ao responsável** (cuidador e familiar; entra junto com a Caixa de entrada, onde se responde): campo de texto e **Enviar**; cria uma `Question`. Depois: "Enviei ao responsável. Você recebe a resposta na Caixa de entrada." Precisa de internet.
- Salvar fecha o formulário, mostra o item e devolve o foco à linha. "Vale a partir de" (padrão: agora) em todo formulário e na suspensão e reativação.
- "Quando" é `Segmented` (Horários fixos / A cada X horas / Se necessário); o digitado permanece ao voltar. A prévia atualiza a cada tecla.
- Tolerância já vem preenchida: 60 min para medicação, 30 min para rotina.
- Via injetável mostra "Só profissional habilitado" no detalhe e nas Tarefas.
- **Alergia:** ao salvar remédio cujo nome está nas alergias do paciente, aviso "Dona Maria tem alergia registrada a [nome]." [Salvar assim mesmo] [Voltar]. A comparação é por nome, não reconhece classes, e a tela não promete mais que isso.
- **"Está acabando":** botão no detalhe do remédio, para qualquer membro; põe o item na Reposição, sem contagem de estoque. Entra junto com a Reposição, depois do back-end. Já está na lista: "Já está na Reposição." sem duplicar.
- Suspender exige motivo. "Excluir" só nas primeiras 24 h, com confirmação ("Excluir a Losartana? Isso é para cadastro errado.").
- **Foto da receita:** só com internet e consentimento de IA. "Lendo a receita...", formulário preenchido com "Confira antes de salvar" e "Receita: 1 de 2"; nada é salvo sem o responsável revisar.
- Faixa crítica de Sinais vitais traz os valores padrão e "Confirme com o médico".
- Contatos: só leitura aqui, telefone como link `tel:` com "Ligar". O responsável vê **Editar na Ficha** (contatos e plano de saúde só se editam na Ficha, spec 09).
- Horários de refeição só se editam aqui, nas rotinas do tipo refeição; a Ficha apenas mostra.
- Teclado: abas com setas; Esc fecha o painel e o foco volta à origem.

## Regras para o back-end

**Permissões**

| Ação | Responsável | Cuidador | Familiar |
|---|---|---|---|
| Ver plano e contatos | sim | sim | sim |
| Criar, editar, suspender, reativar, excluir, foto da receita | sim | não | não |
| Ver o Histórico | sim | não | não |
| "Está acabando" | sim | sim | sim |
| Sugerir ao responsável | | sim | sim |
| Responder sugestão | sim | não | não |

Cuidador e familiar apenas sugerem (`Question`, que avisa o responsável, spec 05). A IA só propõe mudança no plano, com antes e depois, e o responsável confirma.

**Estados e validações**
- Item: `active` ou `suspended`; exclusão é lógica e permanece no Histórico.
- Toda mudança grava "vale a partir de", autor, antes e depois, e incrementa `version`. O histórico não se reescreve.
- A mudança afeta só tarefas pendentes a partir da vigência; o registrado não muda.
- "Se necessário" exige motivo, intervalo mínimo e máximo por dia.
- "A cada X horas" conta a partir do primeiro horário e atravessa a meia-noite.
- Mudança de medicação avisa os cuidadores na hora (spec 05).
- Mudança de medicação entra na passagem de turno para o cuidador confirmar que viu (spec 06).
- Aviso, sem bloquear: doses a menos de 1 hora uma da outra (inclusive na virada da meia-noite) e nome na lista de alergias.

**Casos offline**
- Lista, detalhe e contatos (com "Ligar") funcionam com o plano baixado; mostra a última atualização e "O plano pode estar desatualizado."
- Criar, editar, suspender, reativar, excluir e foto da receita exigem internet: botões desativados com "Precisa de internet".
- "Está acabando" funciona e entra na caixa de saída ("aguardando envio").
- O registro feito offline leva a `version` do aparelho (spec 01).

## Estados

- Sem permissão: sem botões de edição e sem Histórico; nenhum aviso.
- Vazio (responsável): "Comece pelas medicações." [Adicionar] [Foto da receita]. Outros: "O plano ainda não foi preenchido."
- Aba vazia: "Nenhuma rotina ainda.", "Nenhuma restrição ou protocolo.", "Nenhum contato ainda.", "Nenhuma alteração ainda."
- Carregando: "Carregando o plano..." com linhas cinzas, altura reservada. Erro: "Não foi possível carregar o plano." [Tentar de novo]. Erro ao salvar: `FormError`, dados mantidos.
- Doses próximas: "Duas doses muito próximas: 08:00 e 08:30. Confira com o médico."
- Sem consentimento de IA: o botão da foto não aparece.
- Receita não lida: "Não consegui ler a receita. Tente outra foto ou preencha à mão."

## Fora desta entrega

Leitura real da receita (dados fixos por ora); alteração pelo Assistente (spec 11); aviso de plano alterado (spec 05). Interação entre medicamentos está fora da versão 1.

Limitações do front atual: "Vale a partir de" só vai para o Histórico; as Tarefas ainda não leem o plano; a permissão é só da interface.

## Pronto quando

- O responsável cria, edita, suspende, reativa e exclui medicação e rotina; o Histórico ganha uma linha, com a vigência.
- A prévia bate nos três modos de "Quando" e de dias.
- Seu José (cuidador) não vê edição nem Histórico, mas vê "Está acabando".
- Salvar remédio com nome de alergia avisa antes.
- No computador não há cartão da próxima tarefa no Plano; o detalhe abre na gaveta e os formulários em diálogo.
- Em 320px com teclado virtual, o campo em foco e "Salvar" ficam visíveis.

## Decisões

**21/12/2026:** Histórico só para o responsável; Cuidados e Contatos só leitura por ora; rotinas também são suspensas e excluídas (excluir só nas primeiras 24 h); reativar no detalhe do suspenso. Forma: comprimido, cápsula, gotas, ml, sachê, adesivo, pomada. Via: oral, tópica, inalatória, sublingual, injetável. Doses próximas: menos de 1 hora, sem bloquear. Faixa crítica padrão só para pressão (180/110), glicemia (< 54 ou > 300) e saturação (< 90).

**23/12/2026 (contrato):** estoque sai; entra "Está acabando" para a Reposição. Aviso de alergia por nome. Injetáveis e procedimentos como "só profissional habilitado". "Se necessário" conta em 24 h corridas. Intervalo atravessa a meia-noite. Computador sem cartão da próxima tarefa no Plano.

## Perguntas em aberto

1. Excluir nas primeiras 24 h um item que já tem registros é permitido?
2. "Está acabando" aparece também no detalhe da tarefa (spec 01)?
3. Cuidados: quando ganham formulário?
