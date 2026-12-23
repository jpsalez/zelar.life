# 13 — Tarefas avulsas e Reposição

- **Rota:** `/afazeres` (abas `#tarefas` e `#reposicao`) · **Arquivos:** `frontend/src/pages/app/errands/`
- **Quem usa:** todos os membros do paciente, com as mesmas ações
- **Contrato:** seções 2.10, 4.2, 4.5, 6, 8 e 10
- **Depende de:** `00-fundacao.md`; spec 01 (`Segmented`, `Sheet`, `StatusMessage`, `UndoToast`); spec 03 (botão "Está acabando"); spec 05 (avisos)

## Intenção

Ver o que alguém precisa fazer ou comprar e dizer "é comigo" com um toque. É também o pedido de ajuda à família. Não se confunde com **Tarefas** (cuidado do dia, do plano). Nome da tela: pergunta 1.

## Papéis e permissões

Responsável, cuidador e familiar: ver, adicionar, assumir, concluir. Sem turno. Editar, soltar e remover: pergunta 2.

## Regras

**Tarefa avulsa**
1. Título obrigatório; data e pessoa opcionais.
2. Sem pessoa, fica aberta para todos. **Eu faço** assume.
3. Data vencida não vira atraso do plano nem gera aviso; mostra "Era para 12/01" com ícone.

**Reposição**
1. Item: nome obrigatório; quantidade e observação opcionais; marca **Urgente**.
2. Item repetido não duplica: se já está aberto com o mesmo nome (sem diferença de maiúscula, acento e espaço), o app mostra o que existe e junta o que foi informado. Marcar Urgente nele torna urgente.
3. **Eu compro** assume; **Chegou** conclui. "Chegou" vale também sem ninguém ter assumido (pergunta 3).
4. "Está acabando", no remédio do Plano, põe o remédio na lista. Qualquer membro pode tocar, mesmo sem poder editar o plano. Sem contagem de estoque.
5. Depois de "Chegou", o mesmo nome pode ser pedido de novo (item novo).

**Ambas:** quem assume é sempre a própria pessoa ou a indicada na criação. Quem perde o acesso solta o que tinha assumido; o que concluiu continua com o nome. Sem consentimento do paciente, não se grava. Tudo conferido no servidor.

## Dados e estados

`open` → `claimed` → `done`; `open` ou `claimed` → `removed` (exclusão lógica).

```ts
// src/api/errands.ts
type Claim = { id: string; name: string; at: string }
type Errand = {
  id: string // criado no aparelho
  patientId: string
  kind: 'task' | 'supply'
  title: string
  date?: string // só task
  quantity?: string // só supply, texto livre ("2 pacotes")
  notes?: string // só supply
  urgent: boolean // só supply
  medicationId?: string // veio de "Está acabando"
  status: 'open' | 'claimed' | 'done' | 'removed'
  claimedBy?: Claim
  doneBy?: Claim
  createdBy: { name: string; via: 'form' | 'assistant' }
  createdAt: string
}
getErrands(patientId: string): Promise<Errand[]> // abertos e concluídos dos últimos 7 dias
saveErrand(patientId: string, draft: ErrandDraft): Promise<Errand> // repetido devolve o existente
claimErrand(id: string): Promise<Errand>
completeErrand(id: string): Promise<Errand>
undoErrand(id: string): Promise<Errand>
removeErrand(id: string): Promise<void>
```

Dois "Eu faço" no mesmo item: vale o primeiro que o servidor receber; o segundo vê "Carla já assumiu". Dois "Chegou": fica o primeiro.

## Layout

Direção A, paleta W1.

### Celular e tablet

```
[menu]  Dona Maria
Afazeres
( Para fazer 2 | Reposição 3 )
 Fralda G           URGENTE
 2 pacotes
 [ Eu compro ]
 Luvas
 Joana vai comprar     [ Chegou ]
Concluídos >
[ Adicionar item ]        (fixo embaixo)
```

"Urgente": ícone e texto, sem vermelho (vermelho é emergência). Urgentes primeiro, depois os mais antigos. Em "Para fazer": título, "data · quem", botão **Eu faço** ou **Feito**.

### Computador (1000px ou mais)
Coluna de 44rem, abas no cabeçalho e ação à direita. Detalhe e formulário em gaveta.

### Folhas e formulários
- **Nova tarefa:** O que precisa · Data (opcional) · Quem (opcional; "Qualquer um"). **Salvar**.
- **Novo item:** O que está faltando · Quantidade · Observação · [ ] Urgente. **Salvar**.
- **Detalhe:** os campos, quem pediu, quem assumiu, **Editar** e "Remover".
- Assumir e concluir são um toque, com **Desfazer** por 8 s.

### Estados
| Estado | Texto |
|---|---|
| Vazio (tarefas) | "Nada para fazer." [Adicionar tarefa] |
| Vazio (reposição) | "Nada faltando." [Adicionar item] |
| Repetido | "Fralda G já está na lista." |
| Carregando | "Carregando..." |
| Erro ao carregar / salvar | "Não consegui carregar a lista." [Tentar de novo] / "Não consegui salvar. Tente de novo." |
| Offline | "Sem internet. Atualizado às 14:10." Criar, assumir e concluir tarefa avulsa e atualizar a Reposição funcionam; o item mostra "aguardando envio" e depois "enviado" |

## Avisos

| Situação | Quem recebe | Quando |
|---|---|---|
| Tarefa avulsa atribuída | A pessoa indicada | Na hora |
| Tarefas abertas | Todos os membros | No resumo do dia (20 h) |
| Item de Reposição urgente | Todos os membros | Na hora (menos quem criou) |
| Demais itens de Reposição | Todos os membros | No resumo do dia (20 h) |

Saem sozinhos com "Chegou" ou remoção; 3 ou mais iguais viram um. Offline, o aviso sai quando o servidor recebe, com a hora do fato.

## Assistente

- **Nível 1:** "O que está faltando?", "Quem vai comprar a fralda?".
- **Nível 2:** adicionar tarefa ou item ("Acabou a fralda"): grava, mostra o cartão com **Desfazer** e a marca "via assistente".
- **Nível 3:** remover item ou pedir algo diretamente a uma pessoa (aviso a terceiros).
- **Nível 4:** não compra nem encomenda.
- Assumir e concluir pelo assistente: nível 2 (sugestão).

## Fora desta entrega

Estoque e consumo; preços e despesas; compra em loja; tarefa repetida; fotos no item.

## Pronto quando

- Adicionar "fralda" com "Fralda" já aberta não cria segundo item.
- Tarefa atribuída avisa a pessoa na hora; as abertas entram no resumo do dia.
- Item urgente gera aviso na hora; os demais entram no resumo.
- "Eu compro" e "Chegou" mudam o estado e aceitam Desfazer.
- "Está acabando" no Plano cria o item aqui.
- Offline, adicionar e concluir funcionam e sobem uma vez só.

## Perguntas em aberto

1. Nome da tela e uma tela ou duas? *Sugestão:* uma, "Afazeres", com as abas "Para fazer" e "Reposição".
2. Quem edita, remove e solta ("Não vou conseguir")? *Sugestão:* autor e responsável editam e removem; quem assumiu pode soltar.
3. "Chegou" exige que alguém tenha assumido? *Sugestão:* não.
