# 08 — Reposição (tarefa 8.1)

Última fase, depois do back-end pronto (contrato 4). Nomes e padrões: `00-arquitetura.md`. Regras: `../contrato-de-regras.md`.

## 1. Escopo

- **Contrato:** 4.1, 2.10, 6 (linha Reposição), 8 (níveis), 10. **Spec:** 13; apoio em 03 ("Está acabando").
- **Front:** `frontend/src/api/supplies.ts` **ainda não existe**; a assinatura é a da spec 13.
- **Depende de:** 0.3, 1.3, 1.2 (consentimento), 2.1 (remédios), 2.4 (envio offline), 4.1 e 4.2 (`Notifier`, resumo das 20 h).
- **Módulo:** `Shopping`. Sem estoque, preço, compra ou foto.

## 2. Entidades

**ShoppingItem**

| Campo | Tipo | Nota |
|---|---|---|
| Id | Guid | criado no aparelho |
| PatientId | Guid | |
| Title | texto (1 a 80) | |
| NormalizedTitle | texto | sem maiúscula, acento e espaços |
| Quantity, Notes | texto? (≤ 40, ≤ 500) | livres |
| Urgent | bool | |
| MedicationId | Guid? | `PlanItem` de origem |
| Status | `open\|claimed\|done\|removed` | |
| ClaimedByUserId, ClaimedAt | Guid?, timestamptz? | |
| DoneByUserId, DoneAt | Guid?, timestamptz? | |
| CreatedByUserId, CreatedVia | Guid, `form\|assistant` | |
| CreatedAt, ReceivedAt | timestamptz | lançamento; recebimento |
| RemovedAt | timestamptz? | exclusão lógica |
| MergedIntoId | Guid? | id offline que era repetido |
| `version` | xmin | |

Único parcial `(PatientId, NormalizedTitle) WHERE Status IN ('open','claimed')`. Índice `(PatientId, Status, Urgent desc, CreatedAt)`.

## 3. Endpoints

Base `/api/v1/patients/{patientId}/shopping-items`. Permissão: qualquer membro; editar e remover, só o autor e o responsável.

| Método e rota | Corpo | Resposta | Erros (`code`) |
|---|---|---|---|
| GET `` | | abertos, assumidos e concluídos dos últimos 7 dias | `not_found` |
| POST `` | `{id, title, quantity?, notes?, urgent, medicationId?, createdAt?}` | 201; 200 se já existe (`alreadyListed: true`) | `validation`, `consent_required` |
| PUT `/{id}` | `{title, quantity?, notes?, urgent, version}` | item | `conflict`, `item_already_listed`, `forbidden` |
| POST `/{id}/claim` | | item | `already_claimed`, `item_closed` |
| POST `/{id}/release` | | item | `item_closed`, `forbidden` |
| POST `/{id}/complete` | | item | `item_closed` |
| POST `/{id}/undo` | | item | `undo_expired`, `conflict` |
| DELETE `/{id}` | | 204 | `forbidden` |

Todas as escritas aceitam `consent_required`. Resposta: o tipo `Supply` da spec (`claimedBy` e `doneBy` como `{id, name, at}`).

## 4. Regras

1. C4.1: nome obrigatório; quantidade e observação opcionais; marca Urgente; qualquer membro adiciona. Sem exigência de turno.
2. C4.1: item repetido não duplica. Mesmo `NormalizedTitle` aberto ou assumido: devolve o existente, preenche campos vazios com o informado e, se veio urgente, torna urgente. Campo já preenchido não é sobrescrito.
3. Repetido com `id` novo: gravar também a linha `removed` com `MergedIntoId`, para que "Eu compro" ou "Chegou" feitos offline sobre esse `id` caiam no item real. Mesmo `id` reenviado: devolve o existente (C10.1).
4. Depois de `done` ou `removed`, o mesmo nome cria item novo (spec 13, regra 5).
5. C4.1: `open → claimed` por "Eu compro", com `UPDATE ... WHERE Status = 'open'`; vale o primeiro que o servidor receber; o segundo recebe 409 `already_claimed` com o nome. Repetido pelo mesmo autor: 200.
6. `open|claimed → done` por "Chegou", mesmo sem ninguém ter assumido (spec 13, regra 3). Dois "Chegou": fica o primeiro e o segundo recebe 200 com o estado.
7. `open|claimed → removed`: exclusão lógica. `claimed → open` por "soltar", só por quem assumiu. Editar e remover, só o autor e o responsável.
8. Desfazer volta a última transição de `claim` ou `complete`, só por quem a fez, dentro do prazo do servidor (C3.8; a tela mostra 8 s, ver dúvida 4). Desfazer `complete` é recusado (`conflict`) se já há outro item aberto com o nome.
9. C2.10: "Está acabando" é este POST com `medicationId` e o título do remédio; qualquer membro, sem estoque. Já listado: "Já está na Reposição." `medicationId` de outro paciente: `validation`.
10. C1.5: sem consentimento ativo, nenhuma escrita; leitura continua.
11. Quem perde o acesso solta o que assumiu (`claimed → open`), na transação da remoção (`Team` chama `ShoppingRules`); o concluído mantém o nome (C1.7). Envio offline anterior à remoção é aceito (C10.7).
12. C6: urgente (ao criar ou ao virar urgente) avisa na hora os membros, menos o autor; os demais entram no resumo das 20 h. `DedupKey` `supply_item:{itemId}`. `done` ou `removed` resolve o aviso. O item da caixa oferece "Eu compro" e, depois, "Chegou".
13. C8: assistente, nível 1 consulta; nível 2 adiciona, assume e conclui, com `AgentAction` e desfazer, `CreatedVia = assistant`; nível 3 remove (`PendingAction`); nunca compra. Chama a mesma `ShoppingRules`.
14. C10: adicionar, assumir e concluir funcionam offline e sobem uma vez, pela caixa de saída (`kind: supply`). Recusa por conflito fica na fila com o motivo.
15. Criar, editar, assumir, concluir e remover geram `AuditEntry`.

## 5. Correspondência com o front

| Função (spec 13) | Endpoint |
|---|---|
| `getSupplies(patientId)` | GET |
| `saveSupply(patientId, draft)` | POST (novo) ou PUT `/{id}` (edição) |
| `claimSupply(id)` | POST `/{id}/claim` |
| `completeSupply(id)` | POST `/{id}/complete` |
| `undoSupply(id)` | POST `/{id}/undo` |
| `removeSupply(id)` | DELETE `/{id}` |
| (soltar, sem função hoje) | POST `/{id}/release` |

As quatro últimas passam a exigir `patientId` na integração. O banco e a API usam `ShoppingItem`; o front, `Supply`, com os mesmos campos.

## 6. Tarefas

### 8.1 Reposição

Construir: entidade e migração, `ShoppingRules`, os endpoints da seção 3, avisos (urgente e parte no resumo das 20 h), soltar itens na remoção de membro, `kind = supply` no `/sync/outbox` e a lista em `/sync/changes`, exportação e expurgo, as ferramentas do assistente (`get_supplies`, `add_supply`, `claim_supply`, `complete_supply`, `propose_supply_removal`) com os casos de avaliação, `api/supplies.ts`, a tela (spec 13, combinada antes), "Está acabando" e o offline no Android.

**Pronto quando:** adicionar "fralda" com "Fralda" aberta não cria segundo item; urgente gera aviso na hora e os demais entram no resumo; "Eu compro" e "Chegou" mudam o estado e aceitam desfazer; reenvio offline não duplica.

Testes:
- `C4_1_Repetido_nao_duplica` (maiúscula, acento, espaços) e `C4_1_Repetido_urgente_torna_urgente`.
- `C4_1_Cada_papel_adiciona`; não membro recebe 404.
- Dois POST simultâneos com o mesmo nome: um item aberto.
- `C4_1_Segundo_eu_compro_recusado`; "Chegou" sem assumir; segundo "Chegou" não troca o autor.
- Operação sobre `id` juntado atinge o item real.
- `C2_10_Esta_acabando_cria_uma_vez`.
- `C6_Urgente_avisa_na_hora`; `C6_Nao_urgente_vai_no_resumo`; "Chegou" resolve o aviso.
- `C1_7_Removido_solta_o_assumido`; `C1_5_Sem_consentimento_nao_grava`.
- Desfazer no prazo e fora dele.

## 7. Dúvidas

1. **Decidido:** é a última fase (8.1), depois do back-end pronto.
2. **Aviso ao autor:** o contrato diz "todos os membros"; a spec 13, "menos quem criou". *Recomendo:* menos o autor.
3. **Adotado:** autor e responsável editam e removem; quem assumiu pode soltar (`POST /{id}/release`, que o front ainda não tem). A spec 13 dá "as mesmas ações" a todos.
4. **Prazo do desfazer:** só há os 8 s da tela. *Recomendo:* 1 min no servidor, contado da hora do lançamento (C3.6 usa essa hora para desfazer).
5. **"Chegou" sem assumir** (pergunta 2 da spec): *recomendo* permitir (regra 6).
6. **Mesclar campos no repetido:** a spec diz "junta o que foi informado", sem dizer o que vence. *Recomendo:* preencher só os vazios (regra 2).
7. **`createdBy`:** no tipo do front não tem id, ao contrário de `claimedBy`. *Recomendo:* devolver `{id, name, via}`.
8. **Item urgente que ninguém assume:** o contrato não prevê reforço. Não criar.
