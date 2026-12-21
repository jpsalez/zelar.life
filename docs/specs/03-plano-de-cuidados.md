# 03 — Plano de cuidados

- **Rota:** `/plano` · **Arquivos:** `frontend/src/pages/app/plan/`
- **Quem usa:** Familiar responsável vê e edita medicações e rotinas (e vê o Histórico); Cuidador e Familiar só veem.
- **Planejamento:** seção 6.3 de `docs/planejamento-telas.md` (campos na 2.3)
- **Depende de:** spec 01 (`Sheet`, `PageHeader`, `Segmented`, `ChoiceGroup`, `StatusMessage`)

## Intenção

Consultar e manter a fonte da verdade do cuidado. A ação principal, só do responsável, é "Medicação" (adicionar); a de quem só lê é achar um remédio ou contato e, se preciso, ligar.

## Layout

### Celular (base)
`PageHeader` ("Plano de cuidados" + ação) e, abaixo, `Segmented` com as 5 abas, que rola na horizontal. Lista da aba em coluna, uma linha por item (nome em destaque, 2 linhas de resumo). Medicações em três grupos: ativas, "Se necessário" e "Suspensas (1)", recolhida. Tocar numa linha abre `Sheet` com o detalhe (Editar, Suspender, Excluir para o responsável). Rodapé fixo do responsável: **Medicação** (principal) e **Foto da receita**; nas abas Rotinas, Cuidados e Contatos o principal troca para "Rotina", "Cuidado" e "Contato" (ver Perguntas). Formulários abrem em `Sheet` quase de altura total, com os blocos em sequência e rodapé fixo com a prévia em texto e **Salvar**.

### Tablet (600px ou mais)
Coluna de 40rem. Os botões do rodapé viram uma ação no `PageHeader`. Detalhe e formulários em diálogo centralizado de 36rem, com rolagem no corpo e rodapé sempre visível.

### Computador (960px ou mais)
Duas colunas nas abas Medicações, Rotinas e Contatos: lista à esquerda (22rem), detalhe do item selecionado à direita, fixo, com as mesmas ações. Tocar numa linha seleciona (não abre `Sheet`); o primeiro item vem selecionado. Cuidados e Histórico: coluna de leitura de 44rem. Formulários continuam em diálogo, agora de 40rem, com o bloco "Quando" e a prévia lado a lado.

## Peças

| Peça | Reutiliza / cria | Arquivo |
|---|---|---|
| `Sheet`, `PageHeader`, `Segmented`, `ChoiceGroup`, `StatusMessage` | reutiliza | `components/` |
| `Sheet` com tamanho `tall` (quase altura total no celular) | acrescenta uma prop `size`, se a 01 não tiver | `components/Sheet.tsx` |
| `useIsDesktop` | reutiliza (spec 01) | `hooks/useIsDesktop.ts` |
| Página, abas e estado (aba, item selecionado, formulário aberto) | cria | `PlanPage.tsx` |
| Uma aba por arquivo | cria | `MedicationsTab.tsx`, `RoutinesTab.tsx`, `CareNotesTab.tsx`, `ContactsTab.tsx`, `HistoryTab.tsx` |
| Linha e detalhe de medicação e de rotina | cria | `MedicationRow.tsx`, `MedicationDetail.tsx`, `RoutineRow.tsx`, `RoutineDetail.tsx` |
| Formulário de medicação (blocos O quê, Quando, Por quanto tempo, Outros) | cria | `MedicationForm.tsx` |
| Formulário de rotina; tipo em `ChoiceGroup` de ícones grandes | cria | `RoutineForm.tsx` |
| Dias/recorrência, usado pelos dois formulários | cria | `RecurrenceFields.tsx` |
| Motivo da suspensão | cria | `SuspendSheet.tsx` |
| Frase de resumo ("1 comprimido às 08:00 e 20:00, todos os dias, após a refeição") | cria, função pura | `describe.ts` |
| Estilos | cria | `PlanPage.module.css` e um `.module.css` por componente com estilo próprio |

A rota `/plano` sai do `ComingSoon` em `App.tsx`.

## Dados

`frontend/src/api/plan.ts`:

```ts
type Days =
  | { kind: 'every_day' }
  | { kind: 'weekdays'; days: number[] } // 0 = domingo
  | { kind: 'every_n_days'; every: number; from: string }
type Schedule =
  | { kind: 'fixed'; times: string[] } // "08:00"
  | { kind: 'interval'; everyHours: number; startsAt: string }
  | { kind: 'as_needed'; reason: string; minIntervalHours: number; maxPerDay: number }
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
type Contact = { id: string; kind: 'doctor' | 'emergency' | 'health_plan' | 'pharmacy'; name: string; phone: string; note?: string }
type HistoryEntry = { id: string; at: string; by: string; what: string; before?: string; after?: string; reason?: string }
type CarePlan = { medications: Medication[]; routines: Routine[]; notes: CareNote[]; contacts: Contact[] }

getPlan(patientId: string): Promise<CarePlan>
getPlanHistory(patientId: string): Promise<HistoryEntry[]>
saveMedication(patientId: string, input: Omit<Medication, 'id' | 'status' | 'createdAt'> & { id?: string }, effectiveFrom: string): Promise<Medication>
saveRoutine(patientId: string, input: Omit<Routine, 'id' | 'status' | 'createdAt'> & { id?: string }, effectiveFrom: string): Promise<Routine>
suspendPlanItem(patientId: string, item: { kind: 'medication' | 'routine'; id: string }, reason: string): Promise<void>
deletePlanItem(patientId: string, item: { kind: 'medication' | 'routine'; id: string }): Promise<void> // só nas primeiras 24 h
readPrescription(photo: File): Promise<Omit<Medication, 'id' | 'status' | 'createdAt'>[]> // simulado: devolve 2 itens fixos
```

Exemplo (Dona Maria): Losartana 50 mg, 1 comprimido, oral, 08:00 e 20:00, todo dia, contínuo, tolerância 60 min; Metformina 850 mg, 08:00, 12:00 e 20:00, após a refeição; Dipirona 500 mg, "se dor ou febre", mín. 6 h, máx. 4 por dia; Sinvastatina 20 mg suspensa ("Trocada pelo médico"). Rotinas: Banho, janela 09:00–10:00; Pressão e glicemia, 07:30, faixa crítica padrão (180/110; glicemia < 54 ou > 300; saturação < 90). Contatos: Dra. Helena (cardiologista), Farmácia Central. Seu José: plano menor, com Carla como cuidadora (tudo só leitura). O histórico recebe uma linha a cada save, suspensão e exclusão.

## Interações

- Aba é parte do estado da página (não da URL). Troca de aba mantém a rolagem de cada uma.
- Salvar fecha o formulário, mostra o item atualizado e devolve o foco à linha. Campo "Vale a partir de" (padrão: agora) no fim de todo formulário.
- Seletor "Quando" é `ChoiceGroup` (Horários fixos / A cada X horas / Se necessário) e troca só os campos do bloco; os dados digitados ficam se a pessoa voltar.
- Horários: botão "Adicionar horário" (campo `time` nativo); "Remover" por horário. A prévia atualiza a cada tecla.
- Suspender abre `SuspendSheet` (motivo obrigatório). "Excluir" só aparece nas primeiras 24 h do item e pede confirmação ("Excluir a Losartana? Isso é para cadastro errado.").
- Foto da receita: `input type="file" accept="image/*" capture` ; durante a leitura "Lendo a receita..."; abre o formulário preenchido com o texto "Confira antes de salvar" e "Receita: 1 de 2"; ao salvar vem o próximo.
- Faixa crítica na rotina Sinais vitais traz os valores padrão e o aviso "Confirme com o médico".
- Contato: o telefone é link `tel:` com o rótulo "Ligar".
- Teclado: abas com setas (padrão do `Segmented`); no computador, ↑/↓ percorre a lista e muda o detalhe; Esc fecha formulário.

## Estados

- Sem permissão: sem botões de edição, sem aba Histórico; nenhum aviso.
- Vazio (responsável): "Comece pelas medicações." com [Adicionar] e [Foto da receita]. Vazio (outros): "O plano ainda não foi preenchido."
- Aba vazia: Rotinas "Nenhuma rotina ainda."; Cuidados "Nenhuma restrição ou protocolo."; Contatos "Nenhum contato ainda."; Histórico "Nenhuma alteração ainda."
- Carregando: `StatusMessage` "Carregando o plano..." (altura reservada, sem salto). Erro: "Não foi possível carregar o plano." + "Tentar de novo". Erro ao salvar: `FormError` no topo do formulário, dados mantidos.
- Conflito (doses a menos de [limite] uma da outra): aviso âmbar "Duas doses muito próximas: 08:00 e 08:30. Confira com o médico." sem bloquear o Salvar.
- Receita não lida: "Não consegui ler a receita. Tente outra foto ou preencha à mão."

## Fora desta entrega

- Leitura real da receita (Claude com imagem): `readPrescription` devolve dados fixos.
- Alteração pelo Assistente e "Sugestão de alteração" para o responsável (spec 02 e 05).
- Estoque de remédio (decidido: depois).
- Notificar o plano alterado: a Caixa de entrada (spec 05) tem os dados de exemplo; o `save` daqui não os cria.

## Pronto quando

- O responsável cria, edita, suspende e exclui uma medicação e uma rotina; o Histórico ganha uma linha para cada ação.
- A prévia em texto bate com os campos nos três modos de "Quando" e nos três de dias.
- Trocar para Seu José (cuidador) esconde todas as ações de edição e a aba Histórico.
- Em 1024px o detalhe fica à direita e não abre `Sheet`; em 768px abre diálogo; em 375px abre painel de baixo.
- Formulário de medicação em 320px e com teclado virtual: campo em foco e "Salvar" visíveis.
- Sinais vitais mostram a faixa crítica padrão e o aviso do médico.

## Perguntas em aberto

1. Quem vê o Histórico? A tabela de permissões (seção 3) diz só o responsável; as abas da 6.3 não distinguem. Esta spec esconde a aba dos demais.
2. Cuidados (restrições, protocolos) e Contatos: o responsável edita? Não há formulário descrito nem campos definidos. Esta spec os trata como somente leitura com botão "Cuidado"/"Contato" ainda sem formulário; confirmar se entram agora.
3. Rotinas também podem ser suspensas e excluídas (a decisão 3 cita só "suspender no lugar de excluir")? Aqui valem para as duas.
4. Opções de "forma" (comprimido, gotas, ml...) e de "via" (oral, tópica...), e unidades da quantidade por dose.
5. Limite de "doses muito próximas" para o aviso de conflito.
6. Faixa crítica de temperatura, peso e demais sinais (só pressão, glicemia e saturação têm padrão).
7. Como se reativa uma medicação suspensa?
