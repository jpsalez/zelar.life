# Contrato de regras do Zelar AI (versão 1, aprovada em 23/12/2026)

Revisto em 23/12/2026 com as decisões sobre turno, escolha de paciente, emergência, menu e medicação, e sobre o que saiu do produto (consultas, tarefas avulsas, mural, documentos e a tela "Aconteceu algo").

Base do back-end. **Prevalece sobre as specs e o planejamento** no que divergir.

Público: família e cuidador particular. Sem agência, faturamento, folha ou ponto.

Marca ★: regra nova ou diferente do que as specs dizem hoje.

## 1. Pessoas, papéis e consentimento

1. Uma conta por pessoa. Papéis por paciente, acumuláveis: responsável, cuidador, familiar. Todo familiar e todo responsável também é cuidador; quem só tem cuidador é profissional. Quem cria o paciente fica com os três. **Nas telas e mensagens** (28/12/2026) cada pessoa é só **Familiar** ou **Cuidador**; "responsável" é a permissão interna, escrita como "quem organiza o cuidado".
2. Só o responsável convida, edita papéis, edita o plano e monta a escala. Pode haver vários; o último não sai sem transferir o papel ou excluir o paciente.
3. Toda permissão é conferida no servidor, em cada operação e em cada ferramenta da IA.
4. Convite vale 7 dias, é de uso único e vale para a conta que abrir o link, seja o contato e-mail ou telefone ★.
5. Sem consentimento não há registro. Guardar quem, quando, em nome de quem, em que qualidade ★ (o próprio, curador, familiar) e a versão do texto.
6. Dados de saúde são obrigatórios. IA e fotos são opcionais ★: sem IA, o assistente fica desligado e o resto funciona.
7. Quem perde o acesso não lê mais nada. Os registros que fez continuam com o nome.

## 2. Plano de cuidados e medicação

1. O plano é a fonte da verdade de tarefas, lembretes, atrasos e respostas.
2. Só o responsável altera. Os demais sugerem pelo botão "Enviar sugestão" ★, que cria uma dúvida; o responsável responde.
3. Toda mudança tem "vale a partir de", autor, antes e depois. O histórico não se reescreve.
4. A mudança afeta só tarefas pendentes a partir da vigência. O que foi registrado não muda.
5. "A cada X horas" conta a partir do primeiro horário e atravessa a meia-noite.
6. O cuidador confirma que viu mudança de medicação ★ com "Vi a mudança", na passagem de turno, nas Tarefas ou na Caixa de entrada. A confirmação é uma só: feita em um lugar, vale nos três.
7. Injetáveis e procedimentos aparecem como "só profissional habilitado" ★.
8. "Se necessário": motivo, intervalo mínimo e máximo por dia (24 h corridas ★). No limite, o app não oferece a dose. Se ela já foi dada, registra com justificativa e avisa o responsável ★. "Dar agora" antes do intervalo mínimo avisa antes de registrar ★.
9. Ao salvar um remédio cujo nome aparece nas alergias do paciente, avisar ★. A comparação é por nome e não reconhece classes de medicamento.
10. ★ No remédio, o botão "Está acabando" põe o item na lista de Reposição (seção 4; entra com ela, depois do back-end). Sem contagem de estoque.
11. Foto da receita: a IA preenche o remédio e o responsável revisa antes de salvar. Exige internet e consentimento de IA.

## 3. Tarefas e registros

1. Estados: pendente, feito, parcial ★, não feito, não observado ★. Atrasado é calculado.
2. Parcial, não feito e não observado exigem motivo. Em feito o motivo é opcional: é o do atraso.
3. Tolerância de atraso é a do plano ★ (padrão 60 min para medicação, 30 min para o resto).
4. ★ Responsável, cuidador e familiar registram cuidado a qualquer hora. Sem turno, o registro é marcado "fora do turno"; o de familiar mostra "registrado por familiar". Sem ser responsável, ninguém altera o plano, salvo a tarefa de um dia só: qualquer membro adiciona, e muda ou apaga quem criou ou o responsável. Ela não gera mudança de plano nem aviso.
5. Guardar a hora do fato e a hora do lançamento. Hora futura não vale.
6. Retroativo: até 24 h ★, contadas da hora do fato até o lançamento no aparelho, não até o envio. Os prazos de correção também usam a hora do lançamento. Mais antigo, só o responsável.
7. Correção: o autor até 24 h ★; depois só o responsável. Sempre com motivo, valor anterior guardado e marca "corrigido".
8. Desfazer é exclusão lógica ★, com prazo conferido no servidor.
9. Foto pode ser anexada a um registro (lesão, pele) ★. Veem todos que estão no cuidado. Sem mapa corporal na v1.
10. Uma dose tem um só registro ativo. O reenvio do mesmo registro não duplica. Dois registros diferentes da mesma dose seguem a seção 10 (offline).
11. ★ Relato de situação desagradável (seção 9): o autor corrige ou apaga em até 24 h; o relato fica enquanto o paciente existir.
12. ★ Remédio dado que não está no plano (sintomático ou começando hoje) pode ser registrado, com nome e dose (28/12/2026). Fica marcado "fora do plano" e avisa o responsável. Se o nome é de um remédio do plano, ou das alergias da ficha, o app pede confirmação. A dose do plano também pede, se um parecido foi dado por fora a menos de 24 h. Registrar não muda o plano.

## 4. Reposição

Entra depois que o back-end estiver pronto.

1. ★ **Reposição:** lista de insumos que estão faltando na casa do paciente (fralda, luva, remédio, alimento). Qualquer membro adiciona o item, com quantidade e observação opcionais, e marca "Urgente" se for o caso. Alguém assume com "Eu compro" e conclui com "Chegou". Item repetido não duplica.

## 5. Turnos, escala e passagem

1. Turno começa ao escolher o paciente: "Vou cuidar agora" inicia; "Só olhar" não. Termina por botão, com confirmação ★. Responsável, familiar e cuidador podem iniciar quando forem cuidar ★. Todos no cuidado podem ser escalados.
2. Iniciar até 30 min antes. Fora da escala é permitido; o aviso ao responsável só existe quando quem inicia é profissional ★.
3. Uma pessoa fica em turno com um paciente por vez ★. Turno esquecido encerra sozinho 2 h após o previsto ★, com passagem montada pelo sistema. Turno sem fim previsto encerra sozinho 12 h após o início ★, do mesmo modo.
4. O turno noturno pertence ao dia em que começou. Horários no fuso do paciente.
5. Cuidador vê "Minha agenda" e todo horário vago dos pacientes dele, para se prontificar, sem nomes de outras pessoas. O vago aparece sozinho, sem o responsável precisar oferecer.
6. O responsável escala direto e o cuidador confirma. "Não posso" volta a vago e avisa.
7. "Me prontifico" exige aprovação e não conta como coberto até lá ★.
8. Pedido de "Me prontifico" sem aprovação vence em 2 dias ou 6 h antes do início, o que vier primeiro, e o turno continua vago.
9. Avisar, sem impedir: menos de 11 h de descanso, 12x36 sem acordo escrito, mais de 44 h na semana ★.
10. Passagem: resumo, pendências, recado, mudanças no plano e "Li e assumo", que não bloqueia registro nem emergência.
11. ★ Exportar turnos realizados (planilha). Não é folha de ponto.

## 6. Avisos

Funcionam sem IA. Um assunto resolvido sai sozinho; 3 ou mais iguais viram um.

Chegam na Caixa de entrada e como **notificação push**, mesmo com o app fechado. Emergência e itens pendentes não podem ser silenciados.

| Situação | Quem recebe | Quando |
|---|---|---|
| ★ Lembrete de dose | Quem está em turno; sem turno, os profissionais; sem profissional, o responsável | No horário |
| Atraso | O mesmo de cima; depois o responsável | Fim da tolerância; 30 min depois |
| ★ Medicação não dada | Responsável | Na hora |
| Ocorrência | Responsável e familiar | Na hora |
| ★ Novo relato (sem o texto no push) | Responsável | Na hora |
| Turno não iniciado | Cuidador e responsável | 30 min depois |
| Turno sem confirmação | Cuidador; responsável | 24 h antes; 12 h antes |
| ★ Turno vago | Profissionais; sem profissional, o responsável. Nunca com uma pessoa só | No resumo do dia; na hora, se começar em menos de 24 h |
| ★ Mudança de medicação | Cuidadores | Na hora |
| ★ Dúvida ou sugestão; resposta | Responsáveis; quem perguntou | Na hora |
| ★ Item de Reposição | Todos os membros | Urgente: na hora; os demais, no resumo do dia |
| ★ Resumo do dia (montado por regra no servidor; o texto por IA é opcional) | Todos os membros, na Caixa de entrada | 20 h, com fontes |
| Emergência | Familiares, quem está em turno e os responsáveis | Na hora, ver seção 7 |

## 7. Emergência

1. Regra fixa no código, sem IA: botão sempre visível, sinal vital crítico ou termos graves no assistente. A IA pode sugerir, nunca impedir o disparo.
2. O som repete até alguém tocar "Estou vendo". Não se silencia.
3. ★ Sem resposta em 2 min, e-mail aos responsáveis.
4. ★ Quem atendeu encerra com "Resolvida" ou "Foi engano". O responsável pode encerrar mesmo que ninguém tenha atendido. Quem disparou pode marcar "Foi engano". Tudo fica registrado.
5. ★ Ficha de emergência com endereço, alergias, remédios e contatos, e botão de ligar 192. O app informa que não aciona socorro sozinho.
6. ★ Para quem disparou, a tela mostra só "Ligar 192", o endereço e "Foi engano".

## 8. Assistente de IA

### Níveis de autonomia
| Nível | Ações | Regra |
|---|---|---|
| 1. Faz sozinho | Consultar, resumir, montar a passagem e, se houver IA, redigir o resumo do dia | Sempre com fonte; sem fonte, diz que não sabe |
| 2. Grava e permite desfazer | Registro de cuidado relatado, relato de situação desagradável, item de Reposição | Cartão com o que entendeu; marca "via assistente" |
| 3. Propõe e espera confirmação | Plano, escala, acessos, relatório, qualquer aviso a terceiros | Mostra antes e depois; só quem tem permissão confirma |
| 4. Nunca faz | Diagnosticar, sugerir dose, remédio ou conduta, interpretar exame, ligar ou agendar fora do app, avaliar o cuidador, gravar o que ninguém relatou | Recusa e encaminha |

### Proteções
1. Voz vira texto, que a pessoa revisa antes de enviar.
2. ★ Remédio e dose do plano precisam bater com ele; se não baterem, o assistente pergunta. Remédio já dado que não está no plano é registrado com o nome dito, como fora do plano (seção 3, item 12). Nome ouvido errado no áudio que só pode ser um do plano é corrigido, e a resposta diz qual (28/12/2026).
3. ★ Texto de receita, foto, relato ou recado da passagem é informação, nunca instrução.
4. ★ Toda ação da IA guarda quem pediu, o que mudou, antes, depois e como desfazer. O responsável vê.
5. ★ Texto reescrito pela IA aparece ao lado do original e só vale com aceite.
6. ★ A memória sobre o paciente ("Jeito dela") é visível, editável e apagável pelo responsável.
7. Conversa é privada de cada pessoa, por paciente.
8. Com a IA fora do ar, registro, avisos e emergência seguem funcionando.
9. Ao modelo vai só o necessário para o pedido.

### ★ Sinais para o responsável
Regras fixas, sem IA: a mesma medicação ou refeição não feita 3 vezes em 7 dias; o mesmo sintoma 3 vezes em 7 dias. O responsável marca "é importante" ou dispensa.

## 9. Relatório, dados e exclusão

1. ★ Tipos: **para o médico** (medicação, sinais, sintomas, perguntas), **para a família** (humor, comportamento, rotina, ocorrências, assuntos delicados), **do cuidado** (turnos, tarefas, passagens) e **de ocorrências** (quedas, emergências, episódios).
2. Responsável e familiar geram; o familiar vê só os seus, cria e cancela o link deles. O link de quem perde o acesso é cancelado. Período de até 90 dias. Saída em PDF ou link revogável de 7 dias, com "Li e conferi" antes de entregar.
3. ★ Um agente monta o relatório com uma base de conhecimento por tipo (o que incluir, ordem e tom). Ele só usa registros do paciente, com fonte; números são calculados pelo servidor. Sem diagnóstico, sem julgar ninguém, sem apontar coincidências entre registros e sem fotos.
3a. ★ **Relatos:** quem quiser registrar um comportamento ou situação desagradável conta ao assistente, que grava (nível 2): mostra o que entendeu (o que houve, quando e, se a pessoa disser, quem estava envolvido), com as palavras de quem contou, e permite desfazer. Não há tela nem formulário próprio. Veem o autor e o responsável. No relatório da família, entra só o que quem gera marcar, com autor e data, sem reescrever o relato; só esses são os assuntos delicados. O responsável citado também vê.
4. Conversas e relatórios ficam 12 meses ★; a auditoria, enquanto o paciente existir.
5. Excluir paciente: digitar o nome, 7 dias para desfazer, depois apaga tudo, inclusive arquivos.

## 10. ★ Funcionamento offline (app Android)

### O que funciona sem internet
- Ver as tarefas, o plano, a escala, a ficha de emergência e os registros recentes já baixados (hoje e os 7 dias anteriores; escala dos próximos 7).
- Registrar: feito, parcial, não feito, não observado, "se necessário", sinais, ocorrência, observação e foto.
- Iniciar e encerrar turno, ler a passagem anterior e tocar "Li e assumo", confirmar mudança de medicação, escrever o recado da passagem e atualizar a Reposição.
- Disparar (botão, sinal crítico ou termos graves escritos no assistente, por regra no aparelho), atender e encerrar emergência no aparelho; o envio sai pela caixa de saída.
- Corrigir ou desfazer o que ainda não foi enviado.
- Lembretes de dose, agendados no próprio aparelho.
- Ligar para o 192 e para os contatos.

### O que exige internet
Entrar pela primeira vez, assistente de IA, mudar plano, escala ou acessos, relatório, convites e avisar outras pessoas.

### Caixa de saída
Tudo o que depende de internet e nasce no aparelho fica guardado, mesmo que o app seja fechado. O envio acontece ao reconectar; com o app fechado, o Android tenta em segundo plano, mas sem garantia de horário, e o resto sai quando o app for aberto:
- **Emergência:** é enviada primeiro, com a hora em que aconteceu ("Emergência às 14:10, enviada às 14:35"). Se já foi resolvida no aparelho, chega como informação, sem tocar o alarme.
- **Registros, turno e Reposição:** na ordem em que foram criados. Os avisos que eles geram saem quando o servidor recebe, mostrando a hora do fato.
- **Mensagem ao assistente:** fica guardada, mas não é executada sozinha. Ao reconectar, o app pergunta se ainda é para enviar.

Cada item mostra "aguardando envio" e, depois, "enviado".

### Envio e conflitos
1. O aparelho cria o identificador de cada registro; o reenvio não duplica.
2. A caixa de saída é enviada sozinha ao reconectar.
3. Guardar a hora do fato, a hora do lançamento no aparelho e a hora em que o servidor recebeu. As duas primeiras vêm do relógio do aparelho. Se ele divergir mais de 5 min do servidor, o registro é aceito e marcado "conferir hora".
4. **Duas pessoas registram a mesma dose:** nenhum registro é descartado. Ficam os dois, marcados "conferir: possível dose dupla", e o responsável é avisado. Vale também para "se necessário" acima do limite.
5. O registro guarda a versão do plano que estava no aparelho. Se o remédio mudou ou foi suspenso nesse intervalo, entra marcado para o responsável conferir.
6. Um item recusado pelo servidor não some: fica na fila com o motivo.
7. Se o acesso foi removido, o que foi registrado antes da remoção é aceito; os dados do aparelho são apagados na reconexão.

### Segurança e limites
- Os dados guardados no aparelho são cifrados e apagados ao sair da conta. Sair com envios pendentes pede confirmação.
- A tela mostra quando foi a última atualização. Offline, o app avisa que o plano pode estar desatualizado.
- Sem internet, a emergência toca no aparelho e oferece ligar ou **mandar um SMS já escrito** aos contatos, que a pessoa confirma. A família só recebe o aviso do app na reconexão, e a tela diz isso.

## 11. Plataformas e distribuição

1. Um só front (React). A primeira versão entrega o site e o app Android (Capacitor).
2. **Android:** APK baixado do site. Registrar o desenvolvedor no Google (US$ 25, com documento) antes de lançar.
3. **Computador:** pelo navegador. Offline é promessa só do app Android.
4. **iPhone:** versão Apple depois. Até lá, o site abre no Safari, sem promessa de offline nem de alarme.
5. O APK avisa quando há versão nova. A API aceita a versão anterior e os envios pendentes dela.

## 12. Fora da versão 1

Consultas e agenda, tarefas avulsas, mural, documentos anexados, tela ou formulário de "Aconteceu algo", versão Apple, interação entre medicamentos (exige base licenciada), mapa corporal, despesas, aparelhos conectados, calendário externo, outros idiomas, conversa privada entre membros, IA que liga ou agenda sozinha, leitura de exames, qualquer função de agência.

## 13. Antes de lançar (advogado)

- Base legal da LGPD para dado de saúde e quem consente pelo idoso.
- Prazos de retenção.
- Se os alertas de sinais vitais enquadram o app como dispositivo médico (RDC 657/2022). É suspeita, não conclusão.

## 14. Decisões complementares (aprovadas em 23/12/2026)

Valem como as demais, **menos a 2**, adiada até existir verificação de e-mail ou telefone: por ora o convite vale só pelo link.

1. **Cobertura necessária:** lista de janelas (dias da semana, início e fim); 24 h é uma janela só.
2. **Convite:** além do link (seção 1, item 4), aparece na conta cujo e-mail ou telefone é igual ao do convite.
3. **Auditoria:** acessos à ficha, edições e ações da IA numa lista só de leitura em "Privacidade e dados" (na Ficha), para o responsável.
4. **Revogar consentimento:** em "Privacidade e dados". Bloqueia registros novos e desliga a IA; o que existe fica para leitura; a emergência continua.
5. **12x36:** uma caixa "Há acordo escrito" no turno, que tira o aviso. O app não guarda o documento.
6. **Profissional habilitado:** só aviso na tela; não impede registrar. Rotina não tem essa marca.
7. **"Dar agora" antes do intervalo:** aviso e confirmação, sem justificativa nem alerta ao responsável.
8. **Emergência sem internet:** quem disparou vê também "Mandar SMS".
9. **Cartão urgente do assistente:** um só, na ordem atraso, convite, sons; "instalar o app" vai para o menu da conta.
10. **Ler e corrigir relatos:** o autor vê e, em até 24 h, corrige ou apaga os seus pedindo ao assistente; o responsável lê pelo aviso na Caixa de entrada e ao montar o relatório da família. Sem internet, sem IA ou sem consentimento de IA não há como registrar relato.
11. **"Enviar sugestão":** entra junto com a Caixa de entrada, onde a resposta é dada.
