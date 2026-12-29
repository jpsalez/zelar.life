# 10 — Emergência e sons

> Revista em 23/12/2026 pelo `../contrato-de-regras.md`, que prevalece no que divergir. Layout ainda sem desenho no Penpot; segue `00-fundacao.md` e a paleta do `CLAUDE.md`.

- **Rota:** nenhuma; vive no `AppLayout` · **Arquivos:** `frontend/src/pages/app/emergency/`, `frontend/src/sounds/`
- **Quem usa:** qualquer membro dispara; ouvem e respondem os familiares, quem está em turno e os responsáveis
- **Planejamento:** seção 6 (estado Emergência), 6.2 e 6.11 de `docs/planejamento-telas.md`
- **Depende de:** specs 00 (casca móvel), 01 (`Sheet`, sinais vitais), 03 (remédios e contatos), 09 (endereço e alergias), `15-offline-e-android`

## Intenção

Quando alguém passa mal, a pessoa certa vê e age em segundos: **Ligar 192**, informar o endereço, avisar que viu. É a única tela vermelha do app. É regra fixa no código, sem IA.

## O que dispara

1. O botão "Emergência", sempre visível.
2. Sinal vital em faixa crítica (spec 01).
3. Termos graves no Assistente (queda, caí, falta de ar, dor no peito, desmaio), por regra no aparelho, também sem internet (spec 15).

A IA pode sugerir o disparo, nunca impedir.

## Layout

### Celular (base)
- **Tela cheia vermelha** (`<dialog>`, `100dvh`, texto branco de 20px ou mais): "Dona Maria está passando mal", motivo e hora, **Endereço para informar ao 192** (24px, "Copiar"), botões de 64px: **Ligar 192**, **Estou indo**, **Estou vendo**; link **Ficha de emergência**. Frase fixa: "O app não aciona socorro sozinho. Ligue 192."
- **Para quem disparou:** a tela mostra só **Ligar 192**, o endereço (com "Copiar") e **Foi engano**, mesmo que a pessoa seja responsável. Sem internet, também **Mandar SMS** (spec 15).
- **Faixa** (depois de respondida): no topo, 56px, empurra o conteúdo: texto, **Ligar 192** e **Estou indo** (ou "Carla está indo · 14:12"); para quem atendeu e para o responsável, **Resolvida** e **Foi engano**; para quem disparou, só **Foi engano** (o responsável os tem também na tela cheia, mesmo sem ninguém ter atendido). Tocar no texto reabre a tela.
- **Botão "Emergência":** contorno vermelho, ícone e texto, 44px, em todas as telas. No celular e no tablet (menos de 1000px) fica na barra de baixo (hotbar), e não no topo, a pedido do usuário (23/12/2026).
- **Aviso de sons:** barra "Os sons não estão ativados. Você pode não ouvir os alertas. [Ativar]".
- **Ficha de emergência:** endereço, alergias, remédios, contatos (com "Ligar") e **Ligar 192**.

### Tablet (600px ou mais)
Conteúdo centralizado de 36rem; **Ligar 192** na largura toda, os outros dois lado a lado.

### Computador (1000px ou mais)
Duas colunas em até 64rem: motivo, hora e endereço (40px) à esquerda; botões e "Quem está respondendo" à direita. Faixa sobre o conteúdo, com o menu visível.

## Peças

| Peça | Arquivo |
|---|---|
| `EmergencyScreen`, `EmergencyBanner`, `EmergencyButton` (usa `Sheet`), `EmergencySheet` (ficha) | `emergency/` |
| `SoundsNotice`, `SoundsCard` (o Assistente exibe, spec 11), `useEmergency.ts` | `emergency/` |
| Sons por Web Audio e vibração | `sounds/sounds.ts` |

## Dados

`frontend/src/api/emergency.ts`:

```ts
export type EmergencyResponder = { name: string; action: 'seen' | 'coming'; at: string }
export type Emergency = {
  id: string // gerado no aparelho
  patientId: string; reason: string
  source: 'button' | 'vitals' | 'assistant'
  triggeredBy: string
  startedAt: string; receivedAt?: string
  responders: EmergencyResponder[]
  escalatedAt?: string // ligação ou SMS após 2 min
  closed?: { outcome: 'resolved' | 'mistake'; by: string; at: string }
}
export type EmergencySheetData = { address: string; allergies: string[]; medications: string[]; contacts: Contact[] }
getActiveEmergency(patientId: string): Promise<Emergency | null>
triggerEmergency(patientId: string, draft: Pick<Emergency, 'id' | 'reason' | 'source' | 'startedAt'>): Promise<Emergency>
respondToEmergency(id: string, action: 'seen' | 'coming'): Promise<Emergency>
closeEmergency(id: string, outcome: 'resolved' | 'mistake'): Promise<Emergency>
getEmergencySheet(patientId: string): Promise<EmergencySheetData>
isEmergencyText(text: string): boolean
```

`sounds.ts`, sem arquivo de áudio: `playEmergency()` (tom alternado a cada 2 s e vibração), `playAttention()`, `playInfo()`, `stopEmergency()`, `getSoundsStatus(): 'on' | 'not_enabled' | 'blocked'`. No simulado, `useEmergency` consulta a cada 5 s. Exemplo: Seu José, "Queda registrada às 14:10".

## Interações

- **Estou vendo:** para o som de todos e deixa a faixa. **Estou indo:** também conta como visto e mostra o nome e a hora para os demais.
- **Resolvida** e **Foi engano:** para quem atendeu e para o responsável, que pode usá-los mesmo sem ninguém ter atendido; quem disparou tem **Foi engano**. Encerra para todos.
- **Ligar 192:** `tel:192`. **Copiar:** "Endereço copiado" por 3 s.
- **Botão:** `Sheet` "Chamar emergência?" ("Os familiares, quem está em turno e os responsáveis serão avisados com som alto.") com **Sim, é emergência** e **Voltar**.
- **Cartão "Ativar sons e notificações":** Passando mal, Atenção e Informativo, cada um com **Ouvir**; **Ativar e testar** pede a permissão e libera o áudio. Não há opção de desligar o som de emergência.
- Teclado: foco inicial em **Ligar 192**; Esc não fecha a tela cheia; a faixa é `role="alert"`.

## Regras para o back-end

**Permissões** (conferidas no servidor)

| Ação | Quem |
|---|---|
| Disparar e ver a ficha | qualquer membro do paciente |
| Receber o alarme | familiares, quem está em turno e os responsáveis |
| "Estou vendo" / "Estou indo" | quem recebe |
| "Resolvida" | quem atendeu; o responsável, mesmo sem ninguém ter atendido |
| "Foi engano" | os mesmos e quem disparou |

**Estados e validações**
- Ativa (tocando) → atendida → encerrada (`resolved` ou `mistake`). O responsável pode encerrar direto da ativa.
- O som repete até alguém tocar "Estou vendo"; não se silencia, e o item não sai por "Marcar tudo como lido".
- Sem resposta em 2 min: ligação automática ou SMS para os responsáveis.
- Tudo fica registrado: disparo, origem, respostas, escalonamento e encerramento.
- Push com o app fechado.

**Casos offline**
- Os três disparos valem por regra local: botão, sinal crítico e termos graves escritos no campo do Assistente (a IA fica desligada, a regra não). A emergência toca no aparelho e oferece **Ligar** ou **Mandar SMS já escrito** aos contatos, que a pessoa confirma.
- Atender e encerrar valem no aparelho e sobem pela fila de envio.
- A tela diz: "Sem internet. A família só recebe o aviso do app quando a conexão voltar."
- É a primeira da fila de envio, com a hora do fato: "Emergência às 14:10, enviada às 14:35". Se já foi encerrada no aparelho, chega como informação, sem alarme.
- Ficha de emergência e ligações funcionam com os dados baixados.
- A contagem de 2 min é do servidor e começa quando ele recebe.
- Site no iPhone: sem promessa de offline nem de alarme.

## Estados

- Sem emergência: só o botão.
- Ativa e não vista: tela cheia com som. Atendida: faixa. Encerrada: "Emergência encerrada" ou "Foi engano" por 5 s.
- Notificações bloqueadas: "As notificações estão bloqueadas. Libere nas configurações; os sons com o app aberto funcionam." Áudio não liberado: tela cheia em silêncio e barra de sons visível.
- Endereço ausente: "Endereço não cadastrado. Peça ao responsável."
- Erro ao avisar (com internet): "Não deu para avisar a família. Ligue 192 agora." [Ligar 192] [Tentar de novo]

## Fora desta entrega

Push e alarme com o app fechado no Android (`15-offline-e-android`); ligação e SMS automáticos e escuta em tempo real (back-end; aqui simulados); iPhone (versão Apple depois).

## Pronto quando

- "Ela caiu" no Assistente e um sinal crítico confirmado abrem a tela cheia com som e endereço; quem recebe vê três botões, quem disparou vê "Ligar 192" e "Foi engano".
- O botão aparece em todas as telas para os três papéis.
- "Estou vendo" para o som e deixa a faixa; só quem atendeu e o responsável veem "Resolvida"; "Foi engano" também aparece para quem disparou; o responsável encerra mesmo sem ninguém ter atendido.
- Sem internet, a tela oferece ligar ou o SMS pronto e diz que a família ainda não foi avisada.
- Em 320px cabe sem rolagem; em 1024px há duas colunas; a faixa não cobre conteúdo nem menu.
- Nenhum vermelho fora da emergência.

## Decisões (23/12/2026, contrato)

1. Botão sempre visível, para todos (antes, só cuidador em turno).
2. Disparo por regra fixa: botão, sinal crítico ou termos graves.
3. "Estou vendo" encerra o som de todos.
4. Sem resposta em 2 min, ligação ou SMS aos responsáveis.
5. Quem atendeu encerra com "Resolvida" ou "Foi engano"; o responsável encerra mesmo sem ninguém ter atendido; quem disparou pode marcar "Foi engano" e vê a tela reduzida.
6. Ficha de emergência; o app não aciona socorro sozinho.
7. "Avisar família" não existe: o disparo já avisa.

## Perguntas em aberto

1. O botão dispara com um toque ou com confirmação? Mantida a confirmação.
2. Após 2 min: ligação ou SMS? E se ninguém responder à ligação?
3. Disparo com outra emergência do mesmo paciente já ativa: junta na mesma?
4. "Estou indo" (do planejamento) não está no contrato; mantido como resposta que também conta como visto.
5. **Decidido (28/12/2026):** os termos graves são os de `EmergencyTerms.cs`, ampliados além dos cinco listados.
