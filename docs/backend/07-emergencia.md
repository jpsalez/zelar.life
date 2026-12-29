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

Quem foi avisado = os `InboxItem` de assunto `emergency` com o id (foto do momento do disparo). `InboxItem.SeenAt` guarda quando o app de quem recebeu mostrou a emergência.

## 3. Endpoints

Base `/api/v1/patients/{patientId}`.

| Método e rota | Permissão | Corpo | Resposta | Erros (`code`) |
|---|---|---|---|---|
| GET `/emergencies/active` | membro | | 200 `Emergency` ou 204 | `not_found` |
| POST `/emergencies` | membro | `{id, source, startedAt, reason?, closed?: {outcome, at?}}`, com `X-Device-Time` opcional | 201; 200 se repetida ou juntada | `validation`, `forbidden` (fato posterior à remoção), `id_in_use` |
| POST `/emergencies/{id}/responses` | quem recebeu o aviso ou está em turno | `{action, at?}` | `Emergency` | `forbidden`, `emergency_closed` |
| POST `/emergencies/{id}/close` | ver 4.2 | `{outcome, at?}` | `Emergency` | `forbidden`, `emergency_closed` |
| GET `/emergency-sheet` | membro | | `EmergencySheetData` | `not_found` |

`Emergency` na resposta: os campos do tipo do front (`triggeredBy` e `responders[].name` com o primeiro nome) mais `checkClock`, `rangAt`, `ringing` (nenhuma resposta desde o último toque: o app continua tocando), `nobodyNotified` (o último toque não avisou ninguém), `smsFailed` (algum SMS desta emergência não saiu; o registro é apagado após 30 dias) e `isMine`, `canRespond`, `canClose`, `canMarkMistake`, calculados para quem pede. `notified: { name, seenAt? }[]` lista quem foi avisado (primeiro nome); quem perdeu o acesso recebe a lista vazia.

## 4. Regras

### 4.1 Disparo

1. C7.1: regra fixa, sem IA. Três origens: botão, sinal crítico, termos graves. A IA pode sugerir, nunca impedir.
2. Qualquer membro dispara (spec 10). **Não exige consentimento** (arquitetura 4) nem turno.
3. O servidor não recusa disparo por `startedAt` antigo nem por outra ativa. Só rejeita corpo inválido ou quem nunca foi membro. Removido: aceitar o fato anterior à remoção (C10.7) só até 24 h depois dela; depois, 403, porque a hora do fato vem do aparelho e não serve de limite.
4. Mesmo `id`: devolve o existente (200), sem novo aviso.
5. Disparo novo (`id` novo) com outra ativa: grava com `MergedIntoId`, **toca a ativa de novo** (destinatários da regra 4.2, menos só quem disparou agora; o aviso de cada um substitui o anterior), atualiza `RangAt` e devolve a ativa (200). Respostas e `resolved` endereçados ao `id` juntado valem para a ativa; `mistake` vale só para o disparo juntado e não a encerra. Não há prazo mínimo entre toques nem encerramento automático.
6. Com `closed` no corpo (encerrada offline): grava encerrada e avisa como informação, sem alarme nem SMS. `resolved` com `at` a partir do último toque da ativa (`RangAt`) também a encerra, se quem envia pode; sem `at` ou anterior, não. Exemplo: "Emergência às 14:10, enviada às 14:35" (C10).
7. Nada secundário impede o disparo: `reason` falta ou passa de 200 (é cortado), `X-Device-Time` ausente, malformado ou errado (`checkClock`: como nos registros, sem o cabeçalho só marca a hora à frente do servidor além da tolerância; cabeçalho malformado ou divergente marca), sem consentimento, sem turno, paciente em exclusão. Só `id`, `source` e `startedAt` são exigidos. O aviso é gravado na mesma transação da emergência: sem ele um 201 faria o app crer que a família foi avisada. Só o envio para fora do app fica para depois do commit.
8. Encerramento feito sem internet (`closed`) só vale se quem envia pode encerrar (4.2); senão a emergência entra aberta e toca. No reenvio do mesmo id, o `closed` é aplicado. No reenvio e em `/close`, um encerramento com `at` anterior ao último toque não encerra: devolve a emergência aberta. Exceção, só no reenvio: o "Foi engano" de quem disparou encerra mesmo com `at` anterior, se o alarme não tocou de novo desde que o disparo chegou (`RangAt` igual a `ReceivedAt`); é o engano marcado no aparelho antes de o primeiro envio completar. O encerramento vale a partir da chegada do reenvio (`closed.at` é a hora do servidor) e os avisados recebem o "encerrada" de sempre. Se outra pessoa pediu ajuda depois, a emergência segue aberta. Respostas feitas sem internet vão pelo POST de respostas, com `at`.
9. Quem foi removido recebe só o próprio disparo, sem respostas nem encerramento, mesmo quando juntado, e não encerra o dos outros.
10. Sinal crítico: o app dispara após a confirmação da pessoa; salvar um registro crítico no servidor não dispara sozinho (dúvida 4).
11. Termos graves (tarefa 5.5): `EmergencyTerms.Matches(text)` no código, por palavra inteira, sem distinção de maiúscula, acento e pontuação; "ñ" e "n" valem "não". São as frases da pergunta 12, com flexões e variantes, mais as aprovadas em 28/12/2026. Da pergunta 12: queda, quedas, caí, caiu, caíram, caímos; falta de ar, falta do ar, falta ar, faltando ar, sem ar; não respira, não respirava, não está respirando, não tá respirando, não consegue respirar, não está conseguindo respirar, não tá conseguindo respirar, sem respirar, parou de respirar; dor ou dores no peito, com até duas palavras entre "dor" e "peito", ou até quatro antes de "no peito" ou "do peito"; desmaio, desmaia, desmaiei, desmaiou, desmaiamos, desmaiaram, desmaiando, desmaiada, desmaiado. Aprovadas depois: engasgo, sufocamento, convulsão acontecendo ("teve uma convulsão", "está convulsionando"; "remédio para convulsão" não dispara), sangramento, inconsciência ("não acorda", "não consigo acordá-la", "não reage"), sinais de AVC ("boca torta", "fala enrolada") e "tendo um AVC" ou "tendo um infarto"; "AVC" sozinho não dispara, porque costuma ser histórico. A lista completa é a do código. O `Assistant` (5.5) o chama antes do modelo; o aparelho repete a regra offline. Limites aceitos: negação, passado, pergunta e outro sentido ("queda de cabelo", "o preço cai", "sem ar-condicionado") disparam; o que não está na lista não dispara.
12. Pelo assistente, quem disparou na emergência aberta há menos de 10 minutos, contados do recebimento no servidor (ela ou um disparo juntado ainda de pé), não a toca de novo nem cria linha: recebe a aberta. Passado o prazo, junta e toca, e o prazo recomeça desse disparo: a aberta esquecida não cala ninguém. O botão continua pela regra 5.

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
9. **Visto:** GET `/emergencies/active` grava `SeenAt` nos avisos ainda não vistos de quem consulta (só a primeira vez; a falha é registrada no log e não derruba a leitura). Em `notified` vale o aviso do último toque de cada pessoa: `seenAt` é o `SeenAt` dele ou, sem ele, o `at` de uma resposta dada a partir dele.

### 4.3 Envio

1. Na transação: `Emergency`, itens da caixa e `Delivery` de push. O envio é do serviço em segundo plano, **acordado logo após o commit**, sem esperar o laço de 30 s (dúvida 2).
2. Push de alta prioridade, canal próprio de emergência, com som: "Emergência: {nome do paciente}". Sem motivo nem dado de saúde.
3. C7.3 (4.5): o job escala **cada linha de disparo**, inclusive as juntadas, em `ReceivedAt + 2 min`: a emergência-alvo aberta, a linha não encerrada, `EscalatedAt` nulo nela e nenhuma resposta com `At >=` esse `ReceivedAt` → cria `Delivery` `sms` para os responsáveis ativos (menos quem disparou a linha) e grava `EscalatedAt`, na mesma transação, respeitando a cobertura e o teto da 4.5. Com SMS desta emergência ainda na fila, a linha espera a próxima rodada. Contar de `RangAt` deixaria cada toque novo adiar o SMS. Com o laço de 30 s sai entre 2:00 e 2:30.
4. SMS por `ISmsSender` (falso até haver fornecedor): "{Paciente}: emergencia as HH:mm sem resposta. Abra o Zelar ou ligue." Sem acentos e só com GSM-7 (o apelido perde os diacríticos e o que não couber no alfabeto), até 160 caracteres, para cobrar um SMS só. Falha: até 3 tentativas, a cada 10 s; o erro fica no `Delivery`, sem dado pessoal no log.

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

- **Para o usuário avaliar (termos graves):** dentro dos 10 minutos, uma piora escrita pela mesma pessoa ("agora não respira") não toca de novo, mesmo que alguém já tenha respondido; o botão toca sempre.
- **Decisão pendente do usuário (termos graves):** "cair", "caindo", "tombo", "escorregou" e erro de digitação ("cail") não disparam, por serem palavras fora da lista.
- **4.4 (feito):** o push marca `alarm` no aviso que toca; a primeira resposta ao último toque manda `stopAlarm` (silencioso) e o encerramento manda `emergencyClosed` ("Emergência encerrada: {nome}"). O canal próprio e o som são do sender real e do app (7.4).
- Na Caixa de entrada o aviso de emergência só tem "Ver": `seen`, `resolve` e `false_alarm` da spec 05 não estão em `/inbox/{id}/actions`; o front usa as rotas da emergência (7.1).
- **SMS, fornecedor real:** implementar `ISmsSender` (o `DeliveryId` serve de chave de idempotência; o número é só DDD e celular, falta o `+55`).
- **Relógio atrasado:** resposta online com `at` do aparelho anterior ao recebimento do disparo não conta, e o SMS sai mesmo com "Estou vendo" (erra para o lado seguro). Na 7.1 o front só manda `at` em resposta feita offline.
- **Parada longa do servidor:** ao voltar, o job manda SMS de emergência antiga ainda aberta, com "as HH:mm" sem data.
- **Telefone:** o cadastro aceita 10 ou 11 dígitos quaisquer (fixo passa e não recebe SMS; estrangeiro de 11 dígitos passa como brasileiro; `+55 11 9...` é recusado). Rever a validação junto do fornecedor real.
- **Fornecedor real, tempo limite:** o lote de 20 é sequencial, com reserva de 2 min, e divide o laço com o push; o tempo limite precisa ficar abaixo de ~5 s.
- **7.1:** `escalatedAt` diz que o disparo passou pela escalada, não que alguém recebeu SMS (pode não haver a quem mandar): a tela não deve afirmar o envio só por ele. Usar `smsFailed` para mostrar a falha.
- **7.3:** em produção, o log de subida precisa avisar que o SMS é falso (`11-integracao.md`).
- A ficha baixada por `/sync/changes` não gera auditoria; só o GET `/emergency-sheet`.

### Decisões tomadas na 4.5

- O `Delivery` de SMS é do aviso daquele disparo na Caixa (`emergency:{id do disparo}`); a restrição única (aviso, canal) garante um por disparo e destinatário. Sem tabela nem migração novas. Por isso, quem vira responsável depois do disparo não recebe o SMS dele.
- **Um SMS cobre os toques anteriores:** quem já teve um SMS desta emergência enviado depois do recebimento do disparo não recebe outro por ele; a linha é marcada em `EscalatedAt` do mesmo jeito. O SMS na fila não cobre, porque ainda pode ser cancelado: enquanto houver um da emergência, a linha não é marcada nem auditada.
- **Teto:** no máximo 5 SMS por hora (janela móvel) por paciente e destinatário, contando os na fila e os enviados. O push continua tocando e a auditoria registra quantos SMS saíram (`sms`). Não é por emergência: calaria para sempre um pedido legítimo numa emergência esquecida aberta.
- **Custo no pior caso:** um disparo gera no máximo um SMS por responsável; toques repetidos sem resposta, no máximo 5 por hora por responsável (120 em 24 h). Falha do fornecedor repete até 3 tentativas; um fornecedor que aceite e não confirme, ou uma queda entre o envio e a gravação, pode cobrar a repetição.
- Na hora de enviar confere de novo: emergência aberta, sem resposta depois do disparo, e quem recebe ainda responsável. Senão o envio é cancelado. Resposta que chegue com o envio já no fornecedor não o desfaz.
- O aviso substituído por um toque novo cancela o push em fila, nunca o SMS.
- Sem ninguém a quem mandar (só há responsável quem disparou), `EscalatedAt` é gravado e a auditoria `escalate` (ator: sistema) registra `sms: 0`. Telefone inválido: o envio fica `failed` (`invalid_phone`) e os outros saem.
- Sem prazo de recuperação: após uma parada do servidor, o que ainda estiver aberto e sem resposta é escalado.
- Push e SMS dividem a fila (`DeliveryQueue`) e o serviço de envio (`Jobs/DeliveryDispatcher`), que o job acorda ao escalar.
- `EscalatedAt` e a auditoria já entram na exportação; o `Delivery` é registro técnico, não se exporta e é apagado com o aviso (30 dias depois do envio, ou no expurgo do paciente).
