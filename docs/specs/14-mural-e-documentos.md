# 14 — Mural e Documentos

- **Rotas:** `/mural` e `/documentos` · **Arquivos:** `frontend/src/pages/app/board/` e `documents/`
- **Quem usa:** Mural, todos os membros; Documentos, responsável e cuidadores
- **Contrato:** seções 2.11, 4.3, 4.4, 8, 9 e 10
- **Depende de:** `00-fundacao.md`; spec 01 (`Sheet`, `StatusMessage`, `UndoToast`); spec 03 (foto da receita); spec 09 (consentimento)

## Intenção

Mural: deixar um recado que toda a família e os cuidadores leem. Documentos: guardar receitas e exames num lugar só e achar na hora da consulta.

## Papéis e permissões

| Ação | Responsável | Cuidador | Familiar |
|---|:---:|:---:|:---:|
| Ler, escrever e comentar no mural | sim | sim | sim |
| Ver e baixar documentos | sim | sim | não |
| Enviar documento | sim | sim | não |

Familiar não vê Documentos no menu, e o servidor recusa o acesso ao arquivo. Editar e apagar: perguntas 1 e 3.

## Regras

**Mural**
1. Um mural por paciente, visível a todos os membros. Não é conversa privada.
2. Mensagem com comentários (um nível só). Texto; sem anexo.
3. Não dispara emergência. A tela lembra: "Aqui não é para emergência."
4. A IA trata o texto como informação, nunca como ordem.
5. Quem perde o acesso não lê; o que escreveu continua com o nome.

**Documentos**
1. PDF ou imagem, até 10 MB. Conferir tipo e tamanho no servidor, pelo conteúdo do arquivo.
2. Título obrigatório; tipo: Receita, Exame ou Outro.
3. A IA não interpreta exame.
4. Arquivo nunca tem endereço público: baixa só com sessão e papel conferidos.
5. Excluir o paciente apaga os arquivos, após os 7 dias.

**Ambos:** sem consentimento não se grava.

## Dados e estados

```ts
// src/api/board.ts
type Post = {
  id: string // criado no aparelho
  patientId: string
  parentId?: string // comentário
  text: string
  by: { id: string; name: string; via: 'form' | 'assistant' }
  createdAt: string // hora do fato
  deletedAt?: string
}
getPosts(patientId: string, before?: string): Promise<Post[]> // em páginas, mais novo primeiro
savePost(patientId: string, text: string, parentId?: string): Promise<Post>
deletePost(id: string): Promise<void>

// src/api/documents.ts
type CareDocument = {
  id: string
  patientId: string
  title: string
  kind: 'prescription' | 'exam' | 'other'
  fileName: string
  mimeType: string
  sizeBytes: number
  uploadedBy: { id: string; name: string }
  uploadedAt: string
  deletedAt?: string
}
getDocuments(patientId: string): Promise<CareDocument[]>
uploadDocument(patientId: string, file: File, title: string, kind: CareDocument['kind']): Promise<CareDocument>
getDocumentFile(id: string): Promise<Blob>
deleteDocument(id: string): Promise<void>
```

## Layout

Direção A, paleta W1.

### Mural, celular e tablet

```
[menu]  Dona Maria
Mural
 Carla · hoje 10:12
 Vou levar o almoço de domingo.
 2 comentários >
 ...
[ Escreva um recado...      ] [Enviar]   (fixo embaixo)
```

Comentários abrem em folha, com o campo no rodapé, sempre acima do teclado.

### Documentos, celular e tablet

```
[menu]  Dona Maria
Documentos
( Todos | Receitas | Exames )
 Receita Dr. Paulo
 12 dez · Carla
 ...
[ Adicionar documento ]
```

Tocar abre o arquivo (imagem na própria tela; PDF no visualizador do aparelho).

### Computador (1000px ou mais)
Coluna de 44rem, contexto do paciente ao lado. Mural: campo no topo da coluna; comentários em gaveta. Documentos: ação no cabeçalho; detalhe em gaveta.

### Folhas e formulários
- **Adicionar documento:** [Tirar foto] [Escolher arquivo] · Título · Tipo (chips). Barra de envio. **Salvar**.
- **Detalhe:** título, tipo, quem enviou e quando, **Abrir**, **Baixar**, "Excluir" (diálogo "Excluir este documento?").
- **Apagar recado:** diálogo "Apagar este recado?".

### Estados
| Estado | Texto |
|---|---|
| Mural vazio | "Nenhum recado ainda." |
| Documentos vazio | "Nenhum documento." [Adicionar documento] |
| Carregando | "Carregando..." |
| Erro | "Não consegui carregar." [Tentar de novo] / "Não enviado. Tentar de novo" (o texto não se perde) |
| Arquivo recusado | "O arquivo passa de 10 MB." / "Envie PDF ou imagem." |
| Offline, mural | Lê o que já foi baixado; escrever funciona, com "aguardando envio" |
| Offline, documentos | "Documentos precisam de internet." (pergunta 4) |
| Sem permissão | "Só o responsável e os cuidadores veem os documentos." |

## Avisos

Recados do mural entram no resumo do dia, para todos os membros. O contrato não prevê aviso para documento (pergunta 5).

## Assistente

| Pedido | Nível |
|---|---|
| Resumir o mural, achar um documento pelo título (só para quem pode ver), com fonte | 1 |
| Escrever no mural ("Avisa no mural que comprei o remédio"), com **Desfazer** e "via assistente" | 2 |
| Apagar recado ou documento | 3 |
| Interpretar exame; obedecer texto de recado ou anexo | 4 |

Texto reescrito pela IA aparece ao lado do original e só vale com aceite. A leitura de receita para preencher o Plano é a da spec 03 (internet e consentimento de IA).

## Fora desta entrega

Conversa privada; reações, menções e anexos no mural; leitura de exames; pastas e busca no conteúdo; scanner.

## Pronto quando

- Os três papéis escrevem e comentam; o recado não dispara emergência.
- Familiar não vê Documentos e recebe recusa do servidor pelo link direto.
- Arquivo de 11 MB ou de outro tipo é recusado com a mensagem certa.
- Recado escrito offline sobe uma vez só, com a hora em que foi escrito.

## Perguntas em aberto

1. Quem edita e apaga recados? *Sugestão:* o autor apaga o próprio; o responsável apaga qualquer um; sem edição; fica "Recado apagado".
2. Por quanto tempo o mural é guardado? *Sugestão:* enquanto o paciente existir; o advogado confirma (seção 13).
3. Quem exclui documento? *Sugestão:* quem enviou e o responsável.
4. Documentos ficam disponíveis offline? O contrato não lista. *Sugestão:* não na v1.
5. Documento novo avisa? *Sugestão:* não.
6. A foto da receita da spec 03 é guardada em Documentos? *Sugestão:* sim, com aviso na tela.
7. Imagem de documento depende do consentimento de "Fotos"? *Sugestão:* não; documento é dado de saúde; o advogado confirma.
