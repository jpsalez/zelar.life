# 15 — Offline e app Android

> Implementada depois que o back-end estiver pronto.
>
> **Decisão de 29/12/2026:** o primeiro APK usa Capacitor, na pasta `mobile/`, e mostra o site publicado. O que esta spec pede de nativo (notificação, lembrete sem internet, envio com o app fechado, banco cifrado) ainda não está feito.

- **Rota:** `/envios` (caixa de saída); o resto atravessa todas as telas · **Arquivos:** `frontend/src/offline/`, `frontend/src/pages/app/sync/`, `mobile/` (Capacitor)
- **Quem usa:** quem usa o app Android, em qualquer papel
- **Casca móvel:** spec 00
- **Contrato:** seções 7, 8, 10 e 11
- **Depende de:** specs 01, 06, 10 e 13; API real (sincronizar não existe com o simulado)

## Intenção

Sem internet, o cuidado continua sendo registrado e nada se perde. Ao reconectar, o app envia sozinho. Offline é promessa só do app Android; no computador e no iPhone, o site não promete.

## Papéis e permissões

As mesmas do papel, conferidas no servidor **no envio**. O aparelho só mostra o que o papel pode ver. Sem acesso, os dados do paciente são apagados na reconexão.

## Regras

### O que funciona sem internet

| Funciona | Exige internet |
|---|---|
| Ver tarefas, plano, escala, ficha de emergência e registros recentes | Entrar pela primeira vez |
| Registrar: feito, parcial, não feito, não observado, "se necessário", sinais, ocorrência, observação, foto | Assistente de IA |
| Iniciar e encerrar turno; ler a passagem anterior e "Li e assumo"; confirmar mudança de medicação; recado da passagem | Mudar plano, escala ou acessos |
| Reposição | Relatório e convites |
| Disparar, atender e encerrar emergência no aparelho | Avisar outras pessoas |
| Corrigir ou desfazer o que não foi enviado | |
| Lembretes de dose; ligar 192 e contatos | |

Ação que exige internet fica desligada com o texto "Precisa de internet.".

### O que é baixado
Por paciente: registros de hoje e dos 7 dias anteriores, escala dos próximos 7, plano vigente (com a versão) e o que já vale no futuro, ficha de emergência, contatos, turnos, passagem mais recente, e a Reposição. Atualiza ao abrir, ao voltar ao app, ao reconectar e após cada envio.

### Caixa de saída
1. Tudo o que depende de internet e nasce no aparelho é gravado antes de qualquer tentativa de envio; sobrevive a fechar o app e reiniciar o aparelho.
2. Ordem: **emergência primeiro**; depois, a ordem de criação. Falha de rede pára a fila e tenta de novo; recusa do servidor marca o item e segue. Item que depende de um recusado (registro de um turno recusado) fica retido, com o motivo.
3. Envia ao reconectar. Com o app fechado, o Android tenta em segundo plano, sem garantia de horário; o resto sai ao abrir.
4. **Mensagem ao assistente** fica guardada e não é executada sozinha: ao reconectar, "Você escreveu às 14:10. Ainda é para enviar? [Enviar] [Descartar]".
5. Foto vai junto do registro dela; o registro não espera a foto para subir.

### Envio e conflitos

| Situação | O que o servidor faz | O que a pessoa vê |
|---|---|---|
| Reenvio do mesmo item | Reconhece o identificador e não duplica | "enviado" |
| Duas pessoas registram a mesma dose | Guarda os dois, marca "conferir: possível dose dupla", avisa o responsável | A marca nos dois registros |
| "Se necessário" acima do limite | Igual à dose dupla | Idem |
| Relógio do aparelho diverge mais de 5 min do servidor | Aceita e marca "conferir hora" | A marca no registro |
| Remédio mudou ou foi suspenso | Aceita e marca para o responsável conferir (compara a versão do plano) | "Para conferir: o plano mudou" |
| Item recusado | Devolve o motivo | Fica na fila com o motivo; não some |
| Acesso removido | Aceita o que foi feito antes da remoção; recusa o resto | Dados apagados na reconexão |

Guardar a hora do fato (relógio do aparelho), a hora do lançamento no aparelho e a hora em que o servidor recebeu. Os avisos saem quando o servidor recebe, mostrando a hora do fato. Os prazos de retroativo, correção e desfazer contam pela hora do lançamento no aparelho, não pela do envio.

### Emergência sem internet
1. A regra é a mesma do código, no aparelho: botão, sinal crítico ou termos graves.
2. Toca no aparelho e oferece **Ligar 192** e **Enviar SMS** (mensagem já escrita aos contatos; a pessoa confirma no app de mensagens). Quem disparou vê também o endereço e **Foi engano** (spec 10).
3. A tela diz: "Sem internet. A família só recebe o aviso do app quando a conexão voltar."
4. Ao reconectar: "Emergência às 14:10, enviada às 14:35". Se já foi resolvida no aparelho, chega como informação, sem alarme.

### Segurança
- Banco e arquivos no aparelho cifrados, com a chave no Android Keystore.
- Sair apaga tudo. Com envios pendentes: "Há 3 registros não enviados. Sair apaga esses registros. [Ficar] [Sair e apagar]".
- Lembretes na tela bloqueada não mostram nome de remédio (pergunta 3).

### Distribuição do APK
1. Registrar o desenvolvedor no Google antes de lançar (US$ 25, com documento).
2. APK assinado sempre com a mesma chave, guardada com cópia de segurança: sem ela não há atualização por cima.
3. Baixado da página `/app` do site, por HTTPS, com versão, data, tamanho e passos para permitir a instalação.
4. O app consulta a versão ao abrir. Nova: aviso "Há uma versão nova. [Atualizar] [Depois]". A atualização mantém os dados e a fila.
5. A API aceita a versão anterior e os envios pendentes dela. Versão mais antiga: "Atualize o app para enviar." e a fila fica guardada.

## Dados e estados

Item da caixa: `queued` ("aguardando envio") → `sending` → `sent` ("enviado") ou `rejected` (com motivo). `awaitingConfirmation` só para mensagem ao assistente.

```ts
type OutboxItem = {
  id: string // UUID criado no aparelho; chave de idempotência
  patientId: string
  kind: 'emergency' | 'record' | 'shift' | 'handoff' | 'supply' | 'assistant_message'
  operation: 'create' | 'update' | 'delete'
  payload: unknown // o mesmo DTO da API
  occurredAt: string // hora do fato
  createdAt: string // hora do lançamento no aparelho; define a ordem
  planVersion?: number
  appVersion: string
  status: 'queued' | 'sending' | 'sent' | 'rejected' | 'awaitingConfirmation'
  rejection?: { code: string; message: string }
  dependsOn?: string
}
type SyncState = { lastSyncedAt: string | null; online: boolean; pending: number; rejected: number }
```

Back-end:
- `POST /sync/outbox`: recebe itens, responde item a item (`accepted`, `duplicate`, `flagged`, `rejected` com motivo). Grava `receivedAt`.
- `GET /sync/changes?patientId&cursor`: o que mudou desde o cursor, com exclusões lógicas; acesso removido responde com ordem de apagar o paciente.
- `GET /app/version`: versão atual, mínima aceita, link e hash do APK.

Armazenamento, notificação local, segundo plano e push exigem plugins do Capacitor; escolher e combinar antes (regra de dependências).

## Layout

Direção A, paleta W1.

- **Faixa de estado** (todas as telas, celular e computador): rosada, ícone e texto, no topo do centro. "Sem internet. Atualizado às 14:10. O plano pode estar desatualizado." Com pendências: "3 aguardando envio [Ver]". Some quando tudo foi enviado.
- **Em cada item:** "aguardando envio" com ícone de relógio; "enviado" com ícone de marca; recusado em âmbar com o motivo.
- **Envios** (`/envios`, pelo "Ver" e pelo menu da conta): lista em coluna única; cada linha tem tipo, título, hora do fato e estado. Topo: "Atualizado às 14:10" e **Enviar agora**. Recusado abre folha com o motivo, o que foi registrado, **Tentar de novo** e "Descartar" (com diálogo).
- **Computador:** coluna de 44rem; folha vira gaveta.

### Estados
| Estado | Texto |
|---|---|
| Vazio | "Tudo enviado." |
| Enviando | "Enviando 2 de 5..." |
| Primeira carga | "Baixando os dados para usar sem internet..." |
| Erro ao baixar | "Não consegui atualizar. Mostrando dados de 14:10." [Tentar de novo] |
| Nunca baixou e sem internet | "Conecte à internet para entrar." |
| Sem espaço | "Sem espaço no aparelho. Libere espaço para registrar." |

## Avisos

- Lembretes de dose agendados no aparelho; reagendados a cada atualização de plano ou turno; cancelados quando o item é registrado. O push do mesmo lembrete não toca duas vezes.
- Quem recebe o lembrete local segue a seção 6 do contrato, com os turnos já baixados.
- Recusa de envio: notificação para a própria pessoa.
- Sem permissão de notificação: aviso fixo "As notificações estão desligadas. Você pode perder um remédio. [Ligar]".

## Assistente

Offline, fica desligado: o campo aceita texto, que vai para a caixa de saída (regra 4), com "Sem internet. Para registrar agora, use as Tarefas." A emergência por termos graves continua valendo. Online, o que ele grava segue os níveis do contrato.

## Fora desta entrega

iPhone; offline no computador; instalação automática do APK; sincronização direta entre aparelhos; transcrição de voz offline.

## Pronto quando

- Em modo avião: iniciar turno, registrar dose, ocorrência com foto, item de Reposição e recado; fechar o app; reconectar; tudo chega uma vez só, na ordem.
- Emergência pendente sobe antes dos registros mais antigos.
- A mesma dose em dois aparelhos gera dois registros marcados e um aviso.
- Item recusado continua visível com o motivo.
- O lembrete toca com o app fechado e sem internet.
- Sair apaga os dados e confirma se houver pendentes.
- Atualizar o APK com fila pendente não perde nada.

## Perguntas em aberto

1. Turno encerrado pelo sistema (2 h) e o encerramento real chega depois? *Sugestão:* vale a hora real; a passagem do sistema fica no histórico.
2. Dois turnos da mesma pessoa, ou início fora do permitido, criados offline? *Sugestão:* aceitar e marcar para o responsável.
3. Lembrete na tela bloqueada mostra o nome do remédio? *Sugestão:* só "Hora do remédio de Dona Maria".
4. Sessão de 30 dias vence offline? *Sugestão:* segue registrando; pede a senha para enviar, sem apagar a fila.
5. Versão mais antiga que a anterior? *Sugestão:* não descartar a fila; pedir atualização.
6. Aparelho sem bloqueio de tela? *Sugestão:* avisar e recomendar, sem impedir.
