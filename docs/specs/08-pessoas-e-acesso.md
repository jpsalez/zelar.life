# 08 — Pessoas e acesso

- **Rota:** `/pessoas` · **Arquivos:** `frontend/src/pages/app/people/`
- **Quem usa:** todos veem a equipe (nomes, papéis, ligar, próximo turno); só o Familiar responsável convida, edita papéis e remove. O Cuidador não tem a tela no menu (seção 5), mas a rota abre em modo leitura.
- **Planejamento:** seção 6.10 de `docs/planejamento-telas.md` (e 2.1, 3)
- **Depende de:** spec 00; `Sheet`, `PageHeader`, `ChoiceGroup`, `StatusMessage`

## Intenção

Saber quem ajuda no cuidado, como ligar para a pessoa e, se for responsável, chamar mais gente ou mudar o que cada um pode fazer. Ação principal: **Convidar pessoa**.

## Layout

### Celular (base)
`PageHeader` "Pessoas e acesso". Lista de linhas (sem cartões, separadas por linha fina): iniciais em círculo `--mist`, nome ("Carla Souza (você)"), "Filha · Cuidadora" (relação, depois os papéis em texto), "Próximo turno: sáb 08:00" em `--ink-soft`; à direita o botão **Ligar** (ícone `Phone`, 44px, `aria-label="Ligar para Carla"`, `tel:`). Toque na linha abre o detalhe em `Sheet`. Depois, "Convites pendentes" (título de seção) com as linhas de convite e os botões "Reenviar" e "Cancelar" na própria linha. Botão **Convidar pessoa** fixo acima do menu inferior, só para o responsável.

### Tablet (600px ou mais)
Coluna de 40rem; o botão vira o botão do `PageHeader` à direita ("Convidar pessoa", com ícone `UserPlus`); o detalhe e o convite abrem como diálogo centralizado.

### Computador (960px ou mais)
Lista à esquerda (28rem) e detalhe fixo à direita (a primeira pessoa vem selecionada; sem `Sheet`). O detalhe mostra: nome grande, relação, telefone com Ligar, papéis (caixas de marcar com a frase de cada um), próximos turnos em lista, e no fim "Remover acesso" como link de texto. O convite continua abrindo `Sheet` (diálogo). Convites pendentes ficam abaixo da lista, na mesma coluna. Para quem não é responsável o detalhe é só leitura.

## Peças

| Peça | Reutiliza ou cria | Arquivo |
|---|---|---|
| Página (lista + detalhe) | cria | `People.tsx` |
| Linha de pessoa | cria | `MemberRow.tsx` |
| Detalhe e edição de papéis | cria | `MemberDetail.tsx` |
| Caixas de papéis com frase | cria | `RoleCheckboxes.tsx` |
| Formulário de convite e prévia | cria | `InviteSheet.tsx` |
| Confirmação de remoção | cria | `RemoveMemberSheet.tsx` |
| Convites pendentes | cria | `PendingInvites.tsx` |
| `Sheet`, `PageHeader`, `StatusMessage`, `TextField`, `FormError` | reutiliza | `src/components/` |

Frases dos papéis em `RoleCheckboxes`: Cuidador, "Registra remédios e rotinas durante o turno"; Familiar responsável, "Monta a escala, edita o plano e convida pessoas"; Familiar, "Acompanha o dia, a escala e o relatório".

## Dados

`frontend/src/api/people.ts`:

```ts
import type { Role } from './care.ts'
export type Member = { id: string; name: string; relation: string; phone: string; roles: Role[]; nextShift?: string; isYou: boolean }
export type Invitation = { id: string; name: string; relation: string; roles: Role[]; sentAt: string; expiresAt: string; code: string }
export type InviteInput = { name: string; relation: string; roles: Role[] }
export type VacatedShift = { id: string; label: string } // "sáb 20 dez, 08:00–14:00"
export function listMembers(patientId: string): Promise<Member[]>
export function listInvitations(patientId: string): Promise<Invitation[]>
export function createInvitation(patientId: string, input: InviteInput): Promise<Invitation>
export function resendInvitation(patientId: string, id: string): Promise<Invitation>
export function cancelInvitation(patientId: string, id: string): Promise<void>
export function updateMemberRoles(patientId: string, memberId: string, roles: Role[]): Promise<VacatedShift[]>
export function removeMember(patientId: string, memberId: string): Promise<VacatedShift[]>
```

Exemplo, Dona Maria: Carla Souza (você, Filha, Familiar responsável, 11 99999-0001); Ana Souza (Filha, Familiar + Cuidador, próximo turno sáb 08:00); Joana Silva (Cuidadora contratada, Cuidador, amanhã 06:00); convite para Pedro (Neto, Familiar, enviado há 2 dias, vence em 5). Seu José: Carla (você, Cuidador, leitura) e Rui Pereira (Filho, Familiar responsável), para ver a tela sem edição. O link do convite é `${origin}/convite/${code}` (rota já existente).

## Interações

- **Convidar:** `Sheet` com nome, relação, papéis (ao menos um), e "Enviar por" `ChoiceGroup` [WhatsApp] [E-mail] [Copiar link]. A prévia da mensagem aparece abaixo, em texto: "Carla convidou você para ajudar no cuidado da Dona Maria no Zelar. Entre por aqui: link". O botão do formulário é **Enviar convite** (ou "Copiar link"). WhatsApp abre `https://wa.me/?text=…`; E-mail abre `mailto:`; "Copiar link" usa `navigator.clipboard` e mostra "Link copiado" por 3 s. Depois de enviar, o convite aparece em "Convites pendentes".
- **Reenviar:** renova a validade para 7 dias e mostra "Convite reenviado". **Cancelar:** pede confirmação em linha ("Cancelar o convite de Pedro? [Cancelar convite] [Voltar]").
- **Mudar papéis:** caixas no detalhe; "Salvar papéis" abre confirmação curta ("Ana passa a ser só Familiar. Ela será avisada."). Se perder Cuidador, a confirmação lista os turnos que ficam vagos.
- **Remover acesso:** `RemoveMemberSheet` com "Remover Joana do cuidado da Dona Maria?", lista dos turnos futuros que ficam vagos ("ficam sem ninguém") e a frase "Os registros antigos continuam com o nome dela." Botão **Remover acesso** (`--ink`, destrutivo só no texto) e "Voltar".
- **Último responsável:** os papéis e "Remover" na linha dele ficam desabilitados com "Sempre precisa haver um familiar responsável. Convide outro antes." Quando há outro, o responsável vê "Sair do cuidado" no próprio detalhe, com a mesma confirmação.
- Teclado: linhas são botões (Enter abre); foco volta à linha ao fechar. Esc fecha o `Sheet`.

## Estados

- Só o responsável na lista: abaixo dele, "Convide quem ajuda no cuidado" e o botão de convidar (sem caixa tracejada).
- Carregando: `StatusMessage` "Carregando a equipe…". Erro: "Não deu para carregar a equipe. [Tentar de novo]".
- Sem permissão para editar (Cuidador e Familiar): sem botão de convidar, sem "Remover", papéis em texto; no topo do detalhe "Só o familiar responsável muda papéis e acessos."
- Convite sem papel: erro no campo, "Escolha ao menos um papel."; nome vazio: "Escreva o nome."
- Convite vencido: a linha mostra "Venceu há 1 dia" e só o botão **Reenviar**.

## Fora desta entrega

- Envio real de convite por WhatsApp ou e-mail (aqui só abre o aplicativo ou copia o link); aviso à pessoa ao mudar papel (cai na Caixa de entrada quando a spec dela existir).
- Vagos de verdade na Escala; `nextShift` e os turnos vagos são texto simulado.
- Acesso temporário (decidido: fica para depois).
- Convite pelo Assistente ("Convida o Pedro como familiar"): spec 11.

## Pronto quando

- O responsável da Dona Maria convida Pedro pelas três formas e o convite aparece em "Convites pendentes" com "vence em 7 dias".
- Em 1024px o detalhe fica à direita sem abrir painel e muda ao tocar em outra pessoa.
- Trocar para Seu José mostra a tela sem botões de edição.
- Remover Joana lista os turnos que ficam vagos antes de confirmar; remover o último responsável é impossível.
- Cada botão Ligar tem nome acessível com o nome da pessoa; alvos de 44px.

## Perguntas em aberto

1. O convite pede telefone ou e-mail da pessoa? O planejamento lista só nome, relação e papéis; sem contato não dá para escolher entre WhatsApp e e-mail com destino certo (hoje o WhatsApp abre sem número).
2. Quais são as opções de "relação"? Lista fixa (Filho, Filha, Neto, Esposo, Cuidadora contratada...) ou texto livre?
3. O Cuidador e o Familiar abrem o detalhe de uma pessoa (telefone, turnos) em modo leitura? Assumi que sim.
4. Mudar papéis pede confirmação sempre ou só ao perder o Cuidador? Assumi sempre, pela regra de acessos da fundação.
5. Quem tem papel de Cuidador mas não vê "Pessoas" no menu (seção 5) chega à equipe por onde? Hoje só pela rota ou pelo Assistente.
