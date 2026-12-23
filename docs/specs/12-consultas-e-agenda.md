# 12 — Consultas e exames

- **Rota:** `/consultas` · **Arquivos:** `frontend/src/pages/app/appointments/`
- **Quem usa:** todos os membros do paciente (ver Papéis)
- **Contrato:** seções 4.1, 6, 7, 8 e 10
- **Depende de:** `00-fundacao.md`; spec 01 (`Sheet`, `StatusMessage`, `UndoToast`, `ChoiceGroup`, `TextField`); spec 05 (avisos); spec 08 (lista de membros)

## Intenção

Saber qual é a próxima consulta, quando, onde e quem leva. Ação principal: **Nova consulta**. O nome na tela é "Consultas", para não confundir com "Minha agenda" (Escala) nem com as Tarefas.

## Papéis e permissões

O contrato só define que quem acompanha marca "fui". O restante desta tabela é sugestão (pergunta 1).

| Ação | Responsável | Cuidador | Familiar |
|---|:---:|:---:|:---:|
| Ver | sim | sim | sim |
| Criar, editar, cancelar | sim | sim | sim |
| "Eu acompanho" (consulta sem acompanhante) | sim | sim | sim |
| Marcar "Fui" e anotar o resultado | se for quem acompanha | se for quem acompanha | se for quem acompanha |

## Regras

1. Campos: título, data, hora, local, quem acompanha, observação. Obrigatórios: título, data e hora.
2. Quem acompanha é um membro do paciente (pergunta 2).
3. Lembrete 24 h e 2 h antes, para quem acompanha e o responsável. Sem acompanhante, só o responsável.
4. Criada com menos de 24 h ou 2 h de antecedência: o lembrete que já passou não é enviado.
5. Mudou data ou hora: os lembretes são reagendados. Cancelada: não há lembrete.
6. Horário no fuso do paciente.
7. "Fui" só a partir do dia da consulta.
8. Quem perde o acesso deixa de ser acompanhante; a consulta fica sem ninguém e o responsável é avisado. O nome continua nas consultas passadas.
9. Sem consentimento do paciente, não se cria consulta. Toda mudança é conferida no servidor.

## Dados e estados

Estados guardados: `scheduled`, `attended`, `cancelled`. "Passada sem registro" é calculado (`scheduled` com horário vencido).

```ts
// src/api/appointments.ts
type Appointment = {
  id: string // criado no aparelho
  patientId: string
  title: string
  startsAt: string // ISO, fuso do paciente
  place?: string
  companionId?: string
  notes?: string
  status: 'scheduled' | 'attended' | 'cancelled'
  result?: string
  attendedBy?: { id: string; name: string; at: string }
  createdBy: { name: string; via: 'form' | 'assistant' }
  version: number // conflito de edição
}
getAppointments(patientId: string): Promise<Appointment[]>
saveAppointment(patientId: string, draft: AppointmentDraft): Promise<Appointment>
takeAppointment(id: string): Promise<Appointment> // "Eu acompanho"
markAttended(id: string, result?: string): Promise<Appointment>
cancelAppointment(id: string): Promise<void>
```

## Layout

Direção A (`00-fundacao.md`), paleta W1.

### Celular e tablet

```
[menu]  Dona Maria
Consultas
PRÓXIMAS
 qui 8 jan · 14:30
 Cardiologista
 Clínica São Lucas · Carla leva
 ...
Passadas (4) >
[ Nova consulta ]          (fixo embaixo)
```

Linha: data e hora, título, "local · quem acompanha". Sem acompanhante: "Ninguém vai junto ainda" com ícone e **Eu acompanho**.

### Computador (1000px ou mais)
Coluna de 44rem no centro, contexto do paciente ao lado. **Nova consulta** no cabeçalho. Detalhe e formulário em gaveta.

### Folhas e formulários
- **Detalhe:** os campos, **Ligar** para quem acompanha, **Editar**, "Cancelar consulta" (texto sublinhado) e, a partir do dia, **Fui**.
- **Formulário:** Título · Data · Hora · Local · Quem vai junto (chips; "Ainda não sei") · Observação. **Salvar**.
- **Fui:** "Como foi?" com texto e microfone, opcional. **Salvar**.
- **Cancelar:** diálogo "Cancelar a consulta? [Cancelar consulta] [Voltar]".

### Estados
| Estado | Texto |
|---|---|
| Vazio | "Nenhuma consulta marcada." [Nova consulta] |
| Carregando | "Carregando as consultas..." |
| Erro | "Não consegui carregar as consultas." [Tentar de novo] |
| Offline | "Sem internet. Atualizado às 14:10." Mostra os próximos 7 dias já baixados. Criar e editar desligados: "Precisa de internet." "Fui" e o resultado funcionam e ficam "aguardando envio" |
| Passada sem registro | "Sem anotação" e **Fui** para quem acompanha |

## Avisos

| Situação | Quem recebe | Quando |
|---|---|---|
| Consulta | Quem acompanha e responsável | 24 h e 2 h antes |

Chegam na Caixa de entrada e por push. No Android, o lembrete também é agendado no aparelho (spec 15), sem tocar duas vezes. O aviso sai sozinho quando a consulta é marcada ou cancelada.

## Assistente

- **Nível 1:** responder "Quando é a próxima consulta?", com fonte.
- **Nível 3:** criar, mudar, cancelar, marcar "fui" e anotar o resultado: mostra o cartão com antes e depois e espera **Confirmar**.
- **Nível 4:** não agenda fora do app, não liga para a clínica, não interpreta o que o médico disse.

## Fora desta entrega

Calendário externo; lembretes configuráveis; consulta repetida; anexar documento à consulta.

## Pronto quando

- Criar uma consulta a mostra em "Próximas", com os lembretes de 24 h e 2 h.
- Só quem acompanha vê **Fui**; depois a consulta vai para "Passadas" com o resultado.
- Cancelar remove os lembretes.
- Offline, as dos próximos 7 dias abrem, "Fui" sobe ao reconectar e nada é criado.

## Perguntas em aberto

1. Quem cria, edita e cancela consulta? *Sugestão:* qualquer membro, com autor registrado, como na tarefa avulsa.
2. O acompanhante pode ser alguém de fora do app (vizinho)? *Sugestão:* não na v1; anotar na observação.
3. Se ninguém marcar "Fui", avisar alguém? *Sugestão:* não; só o texto "Sem anotação".
4. Onde fica no menu? *Sugestão:* item "Consultas" em todos os papéis (no celular, no menu em gaveta).
