# 13 — Reposição

> Reduzida em 23/12/2026: tarefas avulsas saíram do produto; fica só a lista de Reposição de insumos. **Implementada depois que o back-end estiver pronto.**

- **Rota:** `/reposicao` · **Arquivos:** `frontend/src/pages/app/supplies/`
- **Quem usa:** todos os membros do paciente, com as mesmas ações
- **Contrato:** seções 2.10, 4, 6, 8 e 10
- **Depende de:** `00-fundacao.md` (casca móvel); spec 01 (`Sheet`, `StatusMessage`, `UndoToast`); spec 03 (botão "Está acabando"); spec 05 (avisos)

## Intenção

Ver o que está faltando na casa do paciente e dizer "eu compro" com um toque.

## Regras

1. Item: nome obrigatório; quantidade e observação opcionais; marca **Urgente**. Sem turno.
2. Item repetido não duplica: se já está aberto com o mesmo nome (sem diferença de maiúscula, acento e espaço), o app mostra o que existe e junta o que foi informado. Marcar Urgente nele torna urgente.
3. **Eu compro** assume; **Chegou** conclui. "Chegou" vale também sem ninguém ter assumido (pergunta 2).
4. "Está acabando", no remédio do Plano, põe o remédio na lista. Qualquer membro pode tocar. Sem contagem de estoque.
5. Depois de "Chegou", o mesmo nome pode ser pedido de novo (item novo).
6. Quem perde o acesso solta o que tinha assumido; o que concluiu continua com o nome. Sem consentimento do paciente, não se grava. Tudo conferido no servidor.

## Dados

`open` → `claimed` → `done`; `open` ou `claimed` → `removed` (exclusão lógica).

```ts
// src/api/supplies.ts
type Claim = { id: string; name: string; at: string }
type Supply = {
  id: string // criado no aparelho
  patientId: string
  title: string
  quantity?: string // texto livre ("2 pacotes")
  notes?: string
  urgent: boolean
  medicationId?: string // veio de "Está acabando"
  status: 'open' | 'claimed' | 'done' | 'removed'
  claimedBy?: Claim
  doneBy?: Claim
  createdBy: { name: string; via: 'form' | 'assistant' }
  createdAt: string
}
getSupplies(patientId: string): Promise<Supply[]> // abertos e concluídos dos últimos 7 dias
saveSupply(patientId: string, draft: SupplyDraft): Promise<Supply> // repetido devolve o existente
claimSupply(id: string): Promise<Supply>
completeSupply(id: string): Promise<Supply>
undoSupply(id: string): Promise<Supply>
removeSupply(id: string): Promise<void>
```

Dois "Eu compro" no mesmo item: vale o primeiro que o servidor receber; o segundo vê "Carla já assumiu". Dois "Chegou": fica o primeiro.

## Layout

Casca móvel (spec 00). No computador, coluna de 44rem, ação à direita; detalhe e formulário em gaveta.

```
Dona Maria
Reposição
 Fralda G           URGENTE
 2 pacotes
 [ Eu compro ]
 Luvas
 Joana vai comprar     [ Chegou ]
Concluídos >
[ Adicionar item ]        (fixo acima da hotbar)
```

"Urgente": ícone e texto, sem vermelho. Urgentes primeiro, depois os mais antigos.

- **Novo item:** O que está faltando · Quantidade · Observação · [ ] Urgente. **Salvar**.
- **Detalhe:** os campos, quem pediu, quem assumiu, **Editar** e "Remover".
- Assumir e concluir são um toque, com **Desfazer** por 8 s.

| Estado | Texto |
|---|---|
| Vazio | "Nada faltando." [Adicionar item] |
| Repetido | "Fralda G já está na lista." |
| Carregando | "Carregando..." |
| Erro ao carregar / salvar | "Não consegui carregar a lista." [Tentar de novo] / "Não consegui salvar. Tente de novo." |
| Offline | "Sem internet. Atualizado às 14:10." Adicionar, assumir e concluir funcionam, com "aguardando envio" |

## Avisos

Item urgente: na hora, a todos os membros menos quem criou. Demais: no resumo do dia (20 h). Saem sozinhos com "Chegou" ou remoção.

## Assistente

Nível 1: "O que está faltando?". Nível 2: adicionar item ("Acabou a fralda"), assumir e concluir, com **Desfazer** e "via assistente". Nível 3: remover item. Nível 4: não compra nem encomenda.

## Fora desta entrega

Estoque e consumo; preços e despesas; compra em loja; fotos no item.

## Pronto quando

- Adicionar "fralda" com "Fralda" já aberta não cria segundo item.
- Item urgente gera aviso na hora; os demais entram no resumo.
- "Eu compro" e "Chegou" mudam o estado e aceitam Desfazer.
- "Está acabando" no Plano cria o item aqui.
- Offline, adicionar e concluir funcionam e sobem uma vez só.

## Perguntas em aberto

1. Quem edita, remove e solta ("Não vou conseguir")? *Sugestão:* autor e responsável editam e removem; quem assumiu pode soltar.
2. "Chegou" exige que alguém tenha assumido? *Sugestão:* não.
