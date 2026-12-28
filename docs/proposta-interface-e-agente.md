# Proposta: interface nova e agente com base de conhecimento (26/12/2026)

Estado: **para aprovação**. Nada foi construído. A paleta e a identidade (`CLAUDE.md`) não mudam.

## 1. Interface

### O que as telas atuais mostram (capturas de 26/12, 390 px e 1440 px)

| Onde | Problema |
|---|---|
| Plano (celular) | Nove avisos de atraso empurram o conteúdo para o meio da tela |
| Tarefas e Plano (computador) | O painel da direita repete, em texto solto, os atrasos que a lista já mostra |
| Tarefas | A mesma pendência aparece na lista e no cartão fixo, que cobre a lista; os itens atrasados pedem um toque cada |
| Caixa de entrada | Duas barras de filtro empilhadas, "Marcar tudo como lido" solto, itens de naturezas diferentes na mesma lista |
| Menu (computador) | Dez itens de mesmo peso, sem grupos |
| Menu (celular) | Seis telas escondidas no botão central; a emergência divide a barra com a navegação |
| Cabeçalho (computador) | Paciente, turno e emergência mudam de lugar conforme a tela |
| Ficha, Família, Pacientes, Privacidade | "Editar", "Reenviar", "Cancelar", "Ver ficha" e "Só olhar" são texto sublinhado; "Voltar à ficha" está no azul padrão do navegador |
| Telas curtas (computador) | Coluna estreita no meio e o resto vazio |

### O que aproveitar de outros apps

| Referência | Padrão | Uso no Zelar |
|---|---|---|
| Medisafe | Dia em linha do tempo; Tomar, Pular e Adiar na própria dose | Manter a linha do tempo e agir nela |
| Estudo de design da Brainy (não é um app) | Um cartão "agora" com tudo do mesmo horário; o que foi feito vira uma linha | Cartão "Agora" agrupado; feitas recolhidas |
| Birdie | Abas embaixo; visita com começo, tarefas, observações e fim | Turno como um caminho: iniciar, cuidar, passar |
| Jointly | Página inicial com a última atividade | "Hoje" abre com o resumo do dia |
| ianacare | Registro rápido em poucos toques; assistente que lembra da situação | Campo do assistente e **+** sempre à mão |
| Caily, Caring Village | Lista limpa, um círculo para marcar cada item | Linhas de Hoje só com hora, nome e círculo |

Limite: vi descrições, ajuda, lojas e as capturas oficiais das lojas; não usei nenhum desses apps.

### Navegação

- **Celular, quatro abas:** Hoje · Escala · Avisos · Mais. "Mais" traz Plano, Reposição, Passagem, Relatório, Ficha e Família.
- **Assistente:** campo "Escreva ou fale" fixo acima das abas; o **+** dele abre o registro à mão (vale sem IA e sem internet).
- **Topo, igual em toda tela:** paciente (toque troca) e emergência em vermelho.
- **Computador, menu em três grupos:** Dia a dia (Hoje, Escala, Avisos, Passagem) · Cuidado (Plano, Reposição, Relatório) · Pessoas (Ficha, Família). O assistente vira painel à direita, recolhível, no lugar dos alertas repetidos.

### Telas

1. **Hoje** (junta Tarefas e a abertura do assistente): quem está cuidando, cartão "Agora" com "Fiz" e "Não fiz", faixa única "9 atrasadas · Resolver", próximas, feitas recolhidas.
2. **Avisos:** um seletor só, "Para resolver" e "Histórico"; filtro de paciente num botão, e só para quem tem mais de um; a ação fica no próprio item.
3. **Plano:** começa pela lista; os atrasos ficam em Hoje. No computador, lista à esquerda e detalhe à direita.
4. **Escala:** no celular, a semana em lista com os vagos em destaque; no computador, a grade atual sem o painel vazio.
5. **Ficha e Família:** blocos com botão de editar visível; "O que o Zelar aprendeu" entra na Ficha.
6. **Assistente:** o que ele consultou, gravou ou aprendeu aparece como cartão com fonte e Desfazer.

**Regra de botões:** ação é botão com fundo ou contorno, ou ícone com rótulo; sublinhado só para link dentro de frase. Alvo mínimo de 44 px.

**Desenhado no Penpot em 26/12 ("New File 3", página "Hoje e assistente"), à espera de aprovação:** Hoje, Tudo em dia, Registrar, Não fiz, Resolver atrasadas, duas conversas do assistente (celular) e Hoje (computador). Scripts em `prototipos/penpot/`.

## 2. Agente com base de conhecimento por paciente

O laço de agente já existe (ferramentas, confirmação, desfazer, auditoria). Mudam a memória, a busca e a conversa depois de cada ação.

### O que o agente sabe, e de onde vem

| Tipo | Fonte | Como consulta |
|---|---|---|
| Remédio, dose, alergia, horário, turno | Tabelas do sistema | Ferramentas exatas de hoje. **Nunca pela busca por semelhança** |
| Hábitos, preferências, o que acalma, o que funcionou | Fatos aprendidos | RAG |
| Observações de registros e passagens | Textos já gravados, indexados | RAG, com link para a origem |
| Perguntas de cada pessoa e relatos | Conversa e relatos | Privados; nunca viram conhecimento do paciente |

### Como aprende

1. Na conversa, o agente chama `remember_fact` quando ouve algo durável sobre o paciente.
2. O código recusa fato sem fonte e assunto de remédio, dose ou alergia: isso vira proposta de mudança no plano ou na ficha, com confirmação.
3. Antes de gravar, busca fatos parecidos: repetido reforça, contraditório substitui o anterior e guarda o histórico.
4. A tela mostra "Aprendi: prefere banho à tarde" com Desfazer. O responsável vê, corrige e apaga tudo na Ficha.
5. Registro de origem apagado leva junto o fato que só dependia dele.

### Dados e busca

- `KnowledgeItem`: paciente, texto, categoria, fonte, autor, datas, substituído por, vetor. Sai o texto único de 2.000 caracteres; o que existe vira os primeiros itens.
- PostgreSQL com pgvector, sem banco novo. Busca por significado e por palavra (português) juntas, **sempre dentro de um paciente**. Com poucos milhares de itens por paciente, a busca exata basta.
- Só os trechos que importam para a pergunta vão ao modelo.
- A imagem do banco já é `pgvector/pgvector:1.0.0-pg17-trixie` (27/12/2026), no desenvolvimento e no deploy; saiu de `postgres:17-alpine` por cópia e restauração, por causa da ordenação de texto entre as duas bases. Falta a migração que cria a extensão.

### Isolamento

- O paciente e o usuário vêm da sessão; nunca são parâmetro do modelo.
- Filtro por paciente no código **e** no banco (row-level security): um erro no código não mostra dado de outro.
- Testes que tentam atravessar de um paciente para outro, por conversa e por busca.

### Ações internas ("MCP" do sistema)

Esclarecido pelo usuário em 26/12: **não é conexão com outros sistemas**. É o agente receber a fala e executar no próprio Zelar, pelas ferramentas internas. Sem porta externa.

| A pessoa diz | O agente faz | Hoje |
|---|---|---|
| "Dia 21, das 7 às 9, quem fica é a Joana" | Acha a pessoa e o dia, confere conflito, mostra o turno e grava depois do "Confirmar" | Já existe |
| "Dei comida agora, às 14h" (almoço era 12:00) | Acha a tarefa Almoço, grava às 14:00 com Desfazer e pergunta por que atrasou | Grava; **a pergunta falta** |
| A resposta: "ela estava dormindo" | Junta o motivo ao registro; se for hábito, aprende | **Falta** |

- A pergunta só vem quando passa da tolerância do plano. O registro é gravado antes dela: sem resposta, fica "sem motivo informado".
- Motivos prontos para tocar (Estava dormindo, Não quis na hora, Esqueci), além de texto e voz.
- Se couber em mais de uma tarefa, pergunta qual. Se faltar dado, pergunta; nunca inventa.
- Mudança de escala continua só para o responsável; o cuidador que pedir vira sugestão a ele.

### Ordem de construção

1. Tabela, busca e isolamento, com testes.
2. Aprender, corrigir, desfazer e a tela na Ficha.
3. Indexar registros e passagens.
4. Perguntar o motivo do atraso e juntar a resposta ao registro.

## 3. A decidir

1. **Quem compartilha o que foi aprendido.** Recomendado: a equipe do mesmo paciente vê os fatos dele; nada passa entre pacientes; perguntas ficam só com quem perguntou.
2. **Onde gerar os vetores.** Serviço externo (Voyage: US$ 0,02 a 0,12 por milhão de tokens) manda texto de saúde a mais um fornecedor; modelo próprio no servidor evita isso e pede mais memória. Recomendado: próprio, depois de medir a qualidade em português.
3. **LGPD:** dado de saúde guardado sem conferência humana, para o advogado.

## Fontes

- Birdie: https://help.birdie.care/en/articles/2491929-how-to-complete-a-visit-on-the-birdie-app
- Medisafe: https://www.medisafe.com/faq/how-do-i-change-my-home-screen-view/ · https://www.medisafe.com/faq/will-my-reminders-look-any-different
- Jointly: https://apps.apple.com/us/app/jointly/id560178300 · ianacare: https://apps.apple.com/us/app/ianacare-caregiving-support/id1441737626
- Brainy: https://brainy.ink/paper/medication-reminder-app-design
- pgvector: https://github.com/pgvector/pgvector · Voyage: https://docs.voyageai.com/docs/pricing
