# 10 — Emergência e sons

- **Rota:** nenhuma; vive no `AppLayout` e vale para todas as telas · **Arquivos:** `frontend/src/pages/app/emergency/`, `frontend/src/sounds/`
- **Quem usa:** quem ouve e responde: todos os Familiares do paciente e quem está em turno. O botão "Emergência" é do Cuidador em turno.
- **Planejamento:** seção 6 (estado Emergência), 6.2 ("Sons" e "Tipos"), 6.11 (endereço) de `docs/planejamento-telas.md`
- **Depende de:** spec 00; spec 01 (estado do turno no contexto, `Sheet`); spec 09 (`getPatientProfile`, `formatAddress`)

## Intenção

Quando alguém passa mal, a pessoa certa vê e age em segundos: **Ligar 192**, dizer onde fica, avisar que está indo. Nada aqui compete com a tarefa: é a única tela cheia vermelha do app (vermelho só aqui).

## Layout

### Celular (base)
- **Tela cheia vermelha** (`<dialog>` modal, `100dvh`, fundo `--emergency`, texto branco 20px ou mais): título "Dona Maria está passando mal", linha do motivo ("Queda registrada às 14:10"), bloco **Endereço para informar ao 192** (`R. das Flores, 120, Ap 32 · São Paulo`, 24px, com "Copiar"), e embaixo, empilhados, três botões de 64px: **Ligar 192** (branco cheio, `tel:192`), **Estou indo**, **Estou vendo**. Respeitar `safe-area`.
- **Faixa de emergência** (depois de "Estou vendo", ou emergência com tela já vista): fixa no topo acima do topo do app, 56px, vermelha: texto "Dona Maria está passando mal" e dois botões **Ligar 192** e **Estou indo**; toque no texto reabre a tela cheia. Empurra o conteúdo (não cobre). Quando alguém já está indo: "Carla está indo · 14:12" no lugar de **Estou indo**.
- **Botão "Emergência"** (Cuidador em turno): no topo do app, ao lado de "Encerrar turno", contornado em vermelho, ícone `Siren` e texto "Emergência", 44px; sempre visível em qualquer tela.
- **Aviso de sons desligados:** barra fixa abaixo da faixa, `--mist`, "Os sons estão desligados. Você pode não ouvir os alertas. [Ativar]".

### Tablet (600px ou mais)
Tela cheia com conteúdo centralizado de 36rem; botões lado a lado em duas linhas: **Ligar 192** na largura toda, abaixo **Estou indo** e **Estou vendo**.

### Computador (960px ou mais)
Tela cheia em duas colunas dentro de 64rem: à esquerda o motivo, a hora e o endereço grande (40px) com "Copiar"; à direita os botões empilhados e, abaixo, "Quem está respondendo" (lista: "Carla está indo · 14:12", "Ana viu · 14:11"). A faixa tem 48px e fica sobre a área de conteúdo, ao lado do menu lateral, que continua visível. "Emergência" fica ao lado do botão de turno.

## Peças

| Peça | Reutiliza ou cria | Arquivo |
|---|---|---|
| Tela cheia | cria | `EmergencyScreen.tsx` |
| Faixa fixa | cria | `EmergencyBanner.tsx` |
| Botão "Emergência" e confirmação | cria, usa `Sheet` | `EmergencyButton.tsx` |
| Aviso de sons desligados | cria | `SoundsNotice.tsx` |
| Cartão "Ativar sons e notificações" | cria (o Assistente o exibe, spec 11) | `SoundsCard.tsx` |
| Estado e escuta da emergência | cria; entra no contexto do `AppLayout` | `useEmergency.ts` |
| Sons gerados por Web Audio, vibração | cria | `sounds/sounds.ts` |

## Dados

`frontend/src/api/emergency.ts` (em memória):

```ts
export type EmergencyResponder = { name: string; action: 'seen' | 'coming'; at: string }
export type Emergency = {
  id: string; patientId: string; reason: string; startedAt: string
  responders: EmergencyResponder[]; resolved: boolean
}
export function getActiveEmergency(patientId: string): Promise<Emergency | null>
export function triggerEmergency(patientId: string, reason: string): Promise<Emergency>
export function respondToEmergency(id: string, action: 'seen' | 'coming'): Promise<Emergency>
export function resolveEmergency(id: string): Promise<void>
export function isEmergencyText(text: string): boolean // regra fixa: queda, caí, falta de ar, dor no peito, desmaio
```

Sons em `sounds.ts`, sem arquivo de áudio: `playEmergency()` (tom forte alternado, repete a cada 2 s, `navigator.vibrate([600, 200, 600])`), `playAttention()` (dois toques curtos), `playInfo()` (um toque suave), `stopEmergency()`. Preferência em `localStorage` (`zelar.sounds`: `on` ou `off`) e `getSoundsStatus(): 'on' | 'off' | 'blocked'` (inclui `Notification.permission`). `useEmergency` consulta `getActiveEmergency` a cada 5 s (simula a escuta) e dispara `playEmergency` até a pessoa tocar **Estou vendo** ou **Estou indo**. Quem dispara é a regra de `isEmergencyText` dentro de `sendMessage` (spec 11), o botão "Emergência" e, para teste, o simulado do exemplo (Seu José, "Queda registrada às 14:10").

## Interações

- **Estou vendo:** registra `seen`, para o som neste aparelho, fecha a tela cheia e deixa a faixa. **Estou indo:** registra `coming`, para o som, fecha a tela e mostra a faixa com "Você está indo". Quando outra pessoa responde `coming`, o som para para todos e a faixa mostra o nome e a hora.
- **Ligar 192:** `tel:192`. **Copiar** o endereço: "Endereço copiado" por 3 s.
- **Botão "Emergência":** abre `Sheet` "Chamar emergência?" com "Todos os familiares e quem está em turno serão avisados com som alto." e **Sim, é emergência** (vermelho) e **Voltar**. Ao confirmar abre a tela cheia, motivo "Emergência chamada por Carla".
- **Cartão "Ativar sons e notificações":** três linhas (Passando mal, Atenção, Informativo), cada uma com **Ouvir** (toca o som por até 2 s, e Passando mal com a frase "Este é o som de emergência"); botão **Ativar e testar** pede `Notification.requestPermission()`, grava `on` e libera o áudio. Depois mostra "Sons ativados" e some do chat.
- Teclado: ao abrir, o foco vai para **Ligar 192**; Esc não fecha a tela cheia (só "Estou vendo" ou "Estou indo"); a faixa é um grupo `role="alert"`.
- O som personalizado só toca com o app aberto; sem som ativado, a tela cheia aparece em silêncio e a barra de sons desligados fica visível.

## Estados

- Sem emergência: nada aparece, só o botão "Emergência" (Cuidador em turno).
- Ativa e não vista: tela cheia, som repetindo. Vista ou indo: faixa. Resolvida: some, e a faixa por 5 s mostra "Emergência encerrada" (só para quem a viu).
- Notificações bloqueadas no navegador: no cartão, "As notificações estão bloqueadas. Libere nas configurações do navegador; os sons com o app aberto funcionam." Sons ativados mas áudio travado: o aviso de sons desligados reaparece.
- Endereço não cadastrado: "Endereço não cadastrado. Peça ao familiar responsável." (a spec 09 o torna obrigatório).
- Erro ao chamar: "Não deu para avisar a família. Ligue 192 agora." com **Ligar 192** e **Tentar de novo**.
- Falta o Cuidador fora de turno: não vê "Emergência"; no Assistente, sintomas graves abrem a mesma tela.

## Fora desta entrega

- Push com o app fechado e som padrão da notificação; escuta em tempo real entre aparelhos (aqui só a mesma aba, mais o polling simulado); vibração em aparelhos sem suporte.
- Silenciar por tipo (Caixa de entrada) e o atalho "Resolvida" da emergência fixada lá.
- Sinal vital em faixa crítica disparando alerta (depende da spec de registros).
- "Avisar família" (ver pergunta 2).

## Pronto quando

- Escrever "Ela caiu" ao Assistente abre a tela cheia vermelha com som repetindo, endereço visível e três botões; **Estou vendo** troca por faixa fixa com **Ligar 192**.
- Em 320px os botões e o endereço cabem sem rolagem; em 1024px a tela cheia tem duas colunas.
- A faixa não cobre o conteúdo nem o menu em nenhuma largura; o botão "Emergência" aparece em todas as telas só para quem está em turno.
- O cartão toca cada um dos três sons e altera o estado do aviso de sons.
- Nenhum vermelho fora da emergência.

## Perguntas em aberto

1. "Estou vendo" e "Estou indo": quem para o som de todos? O planejamento diz que o som repete até alguém tocar "Estou vendo" e, em outro trecho, que o som para para todos quando alguém assume (indo). Assumi: "Estou vendo" cala o aparelho de quem toca; "Estou indo" cala todos.
2. O estado do Assistente fala em faixa com [Ligar 192] [Avisar família], e a seção 6.2 em tela cheia com [Ligar 192] [Estou indo]. O que faz "Avisar família"? Omiti.
3. O botão "Emergência" dispara com um toque ou com confirmação? Coloquei confirmação, para evitar disparo sem querer.
4. Quem marca a emergência como resolvida, e onde (Caixa de entrada)? Aqui só existe `resolveEmergency`.
5. Quem não é Cuidador (Familiar, Responsável) também vê "Emergência" se estiver em turno? Assumi sim, pelo "familiar também pode iniciar turno" (6.8).
