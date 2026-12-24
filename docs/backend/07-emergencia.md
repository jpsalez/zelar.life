# 07 — Emergência (tarefas 4.3, 4.5)

Nomes e padrões: `00-arquitetura.md`. Regras: `../contrato-de-regras.md`.

## 1. Escopo

- **Contrato:** 7 inteiro; 6 (linha Emergência); 10 (caixa de saída e offline). **Spec:** 10; apoio em 15.
- **Front:** `frontend/src/api/emergency.ts`; telas em `frontend/src/pages/app/emergency/`.
- **Depende de:** 0.3, 1.2 (endereço, alergias), 1.3, 2.1 (remédios, contatos), 3.1 (quem está em turno), 4.1 (`Notifier`, `Delivery`), 2.4. Todo o push é da 4.4: a 4.3 só grava o aviso na Caixa de entrada, por `Notifier.EmergencyAsync`.
- **Envio offline:** o app guarda o disparo e o envia por este POST direto, antes da caixa de saída; não há `kind` de emergência em `/sync/outbox`. Respostas e encerramento feitos offline vão no mesmo corpo ou pelos POSTs abaixo, com `at`.
- **Módulo:** `Emergency`.
- **Do aparelho, fora do back-end:** som, tela cheia, SMS manual sem internet, disparo local.

## 2. Entidades

**Emergency**

| Campo | Tipo | Nota |
|---|---|---|
| Id | Guid | criado no aparelho |
| PatientId, TriggeredByUserId | Guid | |
| Reason | texto (≤ 200) | |
| Source | `button\|vitals\|assistant` | |
| StartedAt | timestamptz | hora do fato, do aparelho |
| ReceivedAt | timestamptz | do servidor |
| RangAt | timestamptz | última vez que o alarme tocou |
| CheckClock | bool | divergência > 5 min (C10.3) |
| EscalatedAt | timestamptz? | |
| ClosedAt, ClosedByUserId, Outcome | timestamptz?, Guid?, `resolved\|mistake`? | |
| MergedIntoId | Guid? | disparo juntado a outra ativa |
Único parcial `(PatientId) WHERE ClosedAt IS NULL AND MergedIntoId IS NULL`: uma ativa por paciente. Índice `(PatientId, StartedAt desc)`.

**EmergencyResponse**: EmergencyId, UserId, Action (`seen|coming`), At (fato), ReceivedAt. Único `(EmergencyId, UserId)`; `coming` sobrescreve `seen`, nunca o contrário.

Quem foi avisado = os `InboxItem` de assunto `emergency` com o id (foto do momento do disparo).

## 3. Endpoints

Base `/api/v1/patients/{patientId}`.

| Método e rota | Permissão | Corpo | Resposta | Erros (`code`) |
|---|---|---|---|---|
| GET `/emergencies/active` | membro | | 200 `Emergency` ou 204 | `not_found` |
| POST `/emergencies` | membro | `{id, source, startedAt, reason?, closed?: {outcome, at?}}`, com `X-Device-Time` opcional | 201; 200 se repetida ou juntada | `validation`, `forbidden` (fato posterior à remoção), `id_in_use` |
| POST `/emergencies/{id}/responses` | quem recebeu o aviso ou está em turno | `{action, at?}` | `Emergency` | `forbidden`, `emergency_closed` |
| POST `/emergencies/{id}/close` | ver 4.2 | `{outcome, at?}` | `Emergency` | `forbidden`, `emergency_closed` |
| GET `/emergency-sheet` | membro | | `EmergencySheetData` | `not_found` |

`Emergency` na resposta: os campos do tipo do front (`triggeredBy` e `responders[].name` com o primeiro nome) mais `checkClock`, `rangAt`, `ringing` (nenhuma resposta desde o último toque: o app continua tocando), `nobodyNotified` (o último toque não avisou ninguém) e `isMine`, `canRespond`, `canClose`, `canMarkMistake`, calculados para quem pede.

## 4. Regras

### 4.1 Disparo

1. C7.1: regra fixa, sem IA. Três origens: botão, sinal crítico, termos graves. A IA pode sugerir, nunca impedir.
2. Qualquer membro dispara (spec 10). **Não exige consentimento** (arquitetura 4) nem turno.
3. O servidor não recusa disparo por `startedAt` antigo nem por outra ativa. Só rejeita corpo inválido ou quem nunca foi membro. Removido: aceitar o fato anterior à remoção (C10.7) só até 24 h depois dela; depois, 403, porque a hora do fato vem do aparelho e não serve de limite.
4. Mesmo `id`: devolve o existente (200), sem novo aviso.
5. Disparo novo (`id` novo) com outra ativa: grava com `MergedIntoId`, **toca a ativa de novo** (destinatários da regra 4.2, menos só quem disparou agora; o aviso de cada um substitui o anterior), atualiza `RangAt` e devolve a ativa (200). Respostas e `resolved` endereçados ao `id` juntado valem para a ativa; `mistake` vale só para o disparo juntado e não a encerra. Não há prazo mínimo entre toques nem encerramento automático.
6. Com `closed` no corpo (encerrada offline): grava encerrada e avisa como informação, sem alarme nem SMS. `resolved` com `at` a partir do último toque da ativa (`RangAt`) também a encerra, se quem envia pode; sem `at` ou anterior, não. Exemplo: "Emergência às 14:10, enviada às 14:35" (C10).
7. Nada secundário impede o disparo: `reason` falta ou passa de 200 (é cortado), `X-Device-Time` ausente, malformado ou errado (`checkClock`: como nos registros, sem o cabeçalho só marca a hora à frente do servidor além da tolerância; cabeçalho malformado ou divergente marca), sem consentimento, sem turno, paciente em exclusão. Só `id`, `source` e `startedAt` são exigidos. O aviso é gravado na mesma transação da emergência: sem ele um 201 faria o app crer que a família foi avisada. Só o envio para fora do app fica para depois do commit.
8. Encerramento feito sem internet (`closed`) só vale se quem envia pode encerrar (4.2); senão a emergência entra aberta e toca. No reenvio do mesmo id, o `closed` é aplicado. No reenvio e em `/close`, um encerramento com `at` anterior ao último toque não encerra: devolve a emergência aberta. Respostas feitas sem internet vão pelo POST de respostas, com `at`.
9. Quem foi removido recebe só o próprio disparo, sem respostas nem encerramento, mesmo quando juntado, e não encerra o dos outros.
10. Sinal crítico: o app dispara após a confirmação da pessoa; salvar um registro crítico no servidor não dispara sozinho (dúvida 4).
11. Termos graves (tarefa 5.5): `EmergencyTerms.Matches(text)` no código (queda, caí, caiu, falta de ar, não respira, dor no peito, desmaio, desmaiou), por palavra, sem distinção de maiúscula e acento. O `Assistant` (5.5) o chama antes do modelo; o aparelho repete a regra offline.

### 4.2 Destinatários, resposta e encerramento

| Ação | Quem (conferido no servidor) |
|---|---|
| Receber o alarme | familiares, quem está em turno e responsáveis; **menos quem disparou** |
| "Estou vendo" / "Estou indo" | quem recebeu o aviso, ou está em turno agora e não disparou |
| "Resolvida" | quem respondeu; o responsável, mesmo sem resposta de ninguém |
| "Foi engano" | os de "Resolvida" e quem disparou |

1. C7.2: o som repete até alguém tocar "Estou vendo". A primeira resposta envia a todos os aparelhos avisados um push silencioso de "parar o som". Conta a resposta com `at` a partir de `RangAt`; responder de novo depois de um toque atualiza a resposta, mesmo sem mudar a ação. "Estou indo" também conta como visto.
2. C7.4: tudo fica registrado (disparo, origem, respostas, escalonamento, encerramento) nas entidades e em `AuditEntry`.
3. Encerrar é único: `UPDATE ... WHERE ClosedAt IS NULL`. Repetir o mesmo `outcome` devolve 200; outro `outcome` dá 409 `emergency_closed` com o estado.
4. Encerrar resolve os itens da caixa, cancela entregas em fila, envia push de encerramento e desarma o escalonamento.
5. Estados: ativa → atendida (há resposta) → encerrada. Calculados, sem coluna de estado.
6. C6 e spec 05: não se silencia e não sai por "Marcar tudo como lido".
7. Quem só disparou (não é responsável nem respondeu) não encerra por `mistake` uma emergência que tem disparo de outra pessoa juntado e ainda de pé: recebe a ativa aberta, com `canMarkMistake` falso.
8. O `at` de respostas e encerramentos nunca fica à frente do servidor: vale o enviado só se for anterior a agora.

### 4.3 Envio

1. Na transação: `Emergency`, itens da caixa e `Delivery` de push. O envio é do serviço em segundo plano, **acordado logo após o commit**, sem esperar o laço de 30 s (dúvida 2).
2. Push de alta prioridade, canal próprio de emergência, com som: "Emergência: {nome do paciente}". Sem motivo nem dado de saúde.
3. C7.3 (4.5): o job escala **cada linha de disparo**, inclusive as juntadas, em `ReceivedAt + 2 min`: a emergência-alvo aberta, `EscalatedAt` nulo na linha e nenhuma resposta com `At >=` esse `ReceivedAt` → cria `Delivery` `sms` para os responsáveis (menos quem disparou a linha) e grava `EscalatedAt`, na mesma transação. Contar de `RangAt` deixaria cada toque novo adiar o SMS. Com o laço de 30 s sai entre 2:00 e 2:30.
4. SMS por `ISmsSender` (falso até haver fornecedor): "{Paciente}: emergência às HH:mm sem resposta. Abra o Zelar ou ligue." Falha: até 3 tentativas rápidas; o erro fica no `Delivery`, sem dado pessoal no log.

### 4.4 Ficha

1. C7.5: endereço formatado, alergias, remédios ativos (`nome concentração`), contatos com telefone. Qualquer membro; sem consentimento também.
2. O acesso à ficha é auditado (arquitetura 4).
3. Campo ausente volta vazio; o app mostra "Endereço não cadastrado. Peça ao responsável."
4. C7.6: a tela reduzida de quem disparou é do front, guiada por `isMine`.
5. O app não aciona socorro (C7.5): o servidor nunca liga para o 192.

## 5. Correspondência com o front

| Export de `emergency.ts` | Endpoint ou destino |
|---|---|
| `getActiveEmergency(patientId)` | GET `/emergencies/active` |
| `triggerEmergency(patientId, draft)` | POST `/emergencies` |
| `respondToEmergency(id, action)` | POST `/emergencies/{id}/responses` |
| `closeEmergency(id, outcome)` | POST `/emergencies/{id}/close` |
| `getEmergencySheet(patientId)` | GET `/emergency-sheet` |
| `isMyEmergency(emergency)` | passa a ler `isMine` |
| `canMarkMistake(emergency)` | passa a ler `canMarkMistake` |
| `canCloseEmergency(emergency)` | passa a ler `canClose` |

Ajustes na integração (7.1):
- `id` é montado com `Date.now()` e `Math.random`; a API exige Guid (e `randomUUID` não existe fora de contexto seguro: gerar o UUID v7 à mão).
- `respondToEmergency` e `closeEmergency` passam a receber `patientId`.
- O front compara pessoas por primeiro nome; usar as marcas acima.
- `useEmergency` só consulta ao trocar de paciente; precisa consultar a cada 5 s e ao receber push (spec 10).
- Os botões de resposta aparecem para qualquer um que não disparou; usar `canRespond`.
- `isEmergencyText` e `sounds/` (spec 10) ainda não existem, e só o botão dispara.

## 6. Tarefas

### 4.3 Disparar, atender, encerrar, ficha

Construir: entidades, os 5 endpoints, `EmergencyRules`, aviso via `Notifier`, ficha em `/sync/changes`.

**Pronto quando:** em teste, um disparo avisa exatamente os destinatários de C6; a primeira resposta fica visível aos aparelhos (é o que para o som); só quem pode encerra; a ficha volta completa; reenviar não duplica.

Testes: `C7_1_Cada_origem_dispara`; `C7_2_Primeira_resposta_para_o_som`; `C7_4_Quem_atendeu_encerra`; `C7_4_Responsavel_encerra_sem_resposta`; `C7_4_Quem_disparou_so_marca_engano`; negação por papel (cuidador fora de turno não responde; familiar sem resposta não encerra; não membro 404); `C7_5_Ficha_so_com_remedios_ativos`; `C10_Encerrada_offline_nao_toca`; `C10_1_Reenvio_nao_duplica`; dois disparos simultâneos geram uma ativa e o segundo toca de novo; funciona sem consentimento.

### 4.5 SMS após 2 minutos

Construir: job de escalonamento, `ISmsSender` falso, envio.

**Pronto quando:** com relógio falso, aos 2 min sem resposta sai um SMS por responsável, uma única vez.

Testes: `C7_3_Sem_resposta_em_2_min_envia_sms`; `C7_3_Com_resposta_nao_envia`; encerrada antes não envia; job duas vezes não repete; contagem parte do `ReceivedAt` de cada linha; responsável sem telefone não quebra o envio aos outros.

## 7. Dúvidas

1. **Disparo com outra ativa** (pergunta 3 da spec 10): **decidido:** juntar e tocar de novo (regra 4.1.5), para uma emergência esquecida aberta não silenciar as próximas.
2. **Decidido:** sinal em processo que antecipa a rodada de envio (`00-arquitetura.md`, seção 4).
3. **Ligação ou SMS** (C7.3, spec 10): há só `ISmsSender`. *Recomendo:* SMS na v1. Se ninguém responder ao SMS, o contrato silencia: não repetir.
4. **Sinal crítico:** o contrato o lista como gatilho; a spec 10 fala em "sinal crítico confirmado". Registro crítico vindo de outro caminho (assistente, sincronização) não dispara. *Recomendo:* manter o disparo explícito pelo app ou assistente.
5. **Telefone do responsável:** é obrigatório no cadastro (`01-acesso.md`, R2). Falha no envio fica registrada e aparece para quem disparou.
6. **Único responsável é quem disparou:** não há a quem mandar SMS. *Recomendo:* não enviar e registrar; não escalar para contatos da ficha sem decisão do usuário.
7. **Cuidador fora de turno** não é destinatário (C6); sem ninguém em turno, nenhum cuidador é avisado. Seguido como está; confirmar.
8. **"Estou indo"** não está no contrato (spec 10, pergunta 4). *Recomendo:* manter.
9. **Termos graves:** a lista da regra 8 inclui as flexões; frases negadas ("não teve queda") disparam. *Recomendo:* aceitar o falso positivo, com "Foi engano".
10. **Emergência esquecida aberta:** não há encerramento automático. **Decidido:** não criar; um disparo novo toca de novo (regra 4.1.5).

## Anotado para depois

- **4.4:** `Delivery` em `Notifier.NotifyAsync`; canal próprio, acordar o envio depois do commit de `EmergencyRules`, push silencioso de "parar o som" na primeira resposta e push de encerramento. Aviso de emergência com `Pending` falso (chegou já encerrada) é informação e não toca.
- Na Caixa de entrada o aviso de emergência só tem "Ver": `seen`, `resolve` e `false_alarm` da spec 05 não estão em `/inbox/{id}/actions`; o front usa as rotas da emergência (7.1).
- **4.5:** escala por linha de disparo (4.3, item 3); o esquema já basta.
- A ficha baixada por `/sync/changes` não gera auditoria; só o GET `/emergency-sheet`.
