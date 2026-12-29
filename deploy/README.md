# Publicação do Zelar

Um servidor Linux com Docker, cinco contêineres: a API (que também serve o site), o PostgreSQL 17, a transcrição de voz (Whisper), os vetores da busca (llama.cpp) e o Caddy (HTTPS). **Uma instância só da API**: as tarefas agendadas e os avisos já funcionam com várias, mas os arquivos ficam no disco e os limites de tentativa na memória de cada uma. Não suba réplicas antes de resolver isso.

Nada aqui foi publicado. O que foi ensaiado e o que não foi está no fim.

## 1. O que contratar e decidir antes

| O quê | Para quê | Sem isso |
|---|---|---|
| Servidor no Brasil (VPS com Docker, 4 GB de memória e 4 núcleos ou mais, disco com folga para as fotos) | rodar tudo | não publica |
| Domínio, com o registro A apontando para o servidor. **Sem AAAA por enquanto** (ver seção 2) | HTTPS automático | não publica |
| Destino das cópias, fora do servidor (um armazenamento de objetos ou outra máquina), guardando 30 dias | cópia diária | a cópia fica só na máquina, por 7 dias |
| Chave do Claude | assistente, leitura de receita, texto dos relatórios | respondem indisponível |
| Fornecedor de e-mail com SMTP (`EMAIL_*`) | nova senha, confirmação de e-mail, convite por e-mail e emergência sem resposta em 2 min | **a rota de nova senha responde 503** e ninguém recupera a conta; o e-mail da emergência não sai; o convite sai só pelo link, que a pessoa manda; `REQUIRE_CONFIRMED_EMAIL` fica `false`; quem tem a verificação em duas etapas e perde o celular e os códigos de recuperação **não tem como voltar à conta** |
| Chaves de notificação (`./gerar-chaves-push.sh`, de graça) | avisos com o app fechado, no navegador e no app instalado pela tela de início | só a Caixa de entrada dentro do app |
| Modelo de voz (`./baixar-modelo-de-voz.sh`, de graça) | falar em vez de digitar | falar responde "não deu para entender"; o resto funciona |
| Modelo de vetores (`./baixar-modelo-de-vetores.sh`, de graça) | busca do assistente pelo sentido | a busca fica só por palavras; o resto funciona |

## 2. Primeira publicação

No servidor, com Docker e o plugin do compose instalados, as portas 80 e 443 abertas e mais nenhuma além do SSH:

```bash
git clone <repositório> /opt/zelar && cd /opt/zelar/deploy
cp .env.example .env && chmod 600 .env     # preencher: cada linha diz o que é e como gerar
./gerar-chaves-push.sh                     # colar as duas linhas no .env
./baixar-modelo-de-voz.sh                  # 181 MB, em deploy/modelos
./baixar-modelo-de-vetores.sh              # 334 MB, em deploy/modelos
docker compose build app                   # ou traga a imagem pronta: docker save | ssh | docker load
./migrar.sh                                # cria as tabelas
docker compose up --detach
docker compose ps                          # os cinco "healthy"/"running"
curl -i https://SEU-DOMINIO/health         # 200
docker compose logs app | grep "Serviço simulado"
```

Clone com a `umask` comum (022): com 077 os arquivos entram na imagem fechados e a API não sobe (`Access to the path '/app/appsettings.json' is denied`). Conserto: `chmod -R go+rX /opt/zelar && chmod 600 /opt/zelar/deploy/.env` e compilar de novo.

Compilar a imagem pede uns 2 GB livres. Num servidor pequeno, compile em outra máquina e traga com `docker save zelar:VERSAO | ssh servidor docker load`.

A API **não sobe** fora de desenvolvimento sem: banco com senha própria, `App:WebUrl` em https, chave dos links e as pastas das chaves e dos arquivos. O erro no log diz o que falta. O `docker-compose.yml` já monta tudo isso a partir do `.env`.

**IPv6:** a rede do compose é só IPv4. Um cliente que chegue por IPv6 aparece para o Caddy com o endereço do gateway do Docker, e todos eles dividiriam o mesmo limite por endereço (20 pedidos por minuto de login, por exemplo). Não crie o registro AAAA antes de conferir, no servidor, que o `client_ip` do log do Caddy (`docker compose logs caddy | grep client_ip | tail`) é o endereço real de quem pediu.

Depois: agendar a cópia (seção 5) e fazer um ensaio de restauração (seção 6).

**Ensaio numa máquina de desenvolvimento:** no `.env`, `COMPOSE_FILE=docker-compose.yml:docker-compose.ensaio.yml`, `COMPOSE_PROJECT_NAME=zelar-ensaio` e `ZELAR_DOMAIN=localhost`. O arquivo de ensaio prende as portas a `127.0.0.1` (18080 e 18443) e o Caddy usa um certificado próprio: `curl -k https://localhost:18443/health`. Ao fim, `docker compose down --volumes`.

## 3. Atualização

**Um push na `main` publica.** O GitHub Actions (`.github/workflows/publicar.yml`) confere o site e roda todos os testes; passando, chama `deploy/publicar.sh` no servidor, que guarda uma cópia do banco, compila, migra, troca a versão e, se a nova não subir, volta para a anterior. No ramo `backend` ele só testa. Andamento: `gh run watch`.

No repositório, dois segredos: `DEPLOY_KEY`, uma chave SSH só para isto, e `DEPLOY_HOST_KEY`, a linha do servidor no `known_hosts`. No servidor, a chave fica no `authorized_keys` presa ao script, sem terminal:

```
command="/opt/zelar/deploy/publicar.sh",restrict ssh-ed25519 AAAA... github-actions-publicar
```

À mão, no servidor: `/opt/zelar/deploy/publicar.sh $(git -C /opt/zelar ls-remote origin main | cut -f1)`.

O site aberto no navegador das pessoas percebe a versão nova e oferece "Atualizar".

## 4. Volta atrás

- **Só o código** (a migração nova não incomoda a versão antiga): no `.env`, `ZELAR_VERSION=<anterior>` e `docker compose up --detach`.
- **Com o banco**: `./restaurar.sh copias/antes-da-migracao-<data>.dump` (pede para digitar `RESTAURAR`; apaga o banco inteiro e põe o da cópia), `ZELAR_VERSION=<anterior>` e `docker compose up --detach`. **Perde o que foi gravado depois da migração.**

As imagens antigas ficam no servidor (`docker image ls zelar`); apague as velhas de vez em quando.

## 5. Cópia diária

`backup.sh` junta o `pg_dump` e a pasta `/data` (fotos e chaves de sessão), cifra com a chave **pública** do gpg e manda para fora com `BACKUP_UPLOAD_COMMAND`. Funciona também com a API parada. A chave privada fica fora do servidor: quem invadir a máquina não abre as cópias. **Guarde a privada em dois lugares**; sem ela não há restauração.

Dois prazos, no `.env`: `BACKUP_KEEP_DAYS` (7) é o da pasta local, que o script limpa; `BACKUP_REMOTE_KEEP_DAYS` (30) é o do destino, e é o do termo de uso (dado excluído some das cópias em 30 dias). O script entrega esse número ao comando de envio, que pode apagar o que venceu (exemplo no `.env.example`); se o comando não apagar, configure a expiração no próprio destino.

```bash
sudo cp zelar-backup.service zelar-backup.timer /etc/systemd/system/   # ajuste o caminho no .service
sudo systemctl enable --now zelar-backup.timer
sudo systemctl start zelar-backup.service && journalctl -u zelar-backup.service -n 20   # uma rodada agora
```

Ou no cron: `30 3 * * * /opt/zelar/deploy/backup.sh 2>&1 | logger -t zelar-backup`.

## 6. Ensaio de restauração numa máquina limpa

Faça antes de abrir para as pessoas e repita de tempos em tempos. **A chave privada nunca vai ao servidor**: decifre a cópia na máquina onde a chave mora e leve só o `.tar`.

```bash
# onde está a chave privada
gpg --decrypt zelar-<data>.tar.gpg > zelar-<data>.tar
scp zelar-<data>.tar maquina-nova:/opt/

# na máquina nova (ou VPS temporária), com Docker
git clone <repositório> /opt/zelar && cd /opt/zelar/deploy
cp .env.example .env          # mesmos segredos do servidor (REPORTS_LINK_KEY igual, senão os links morrem)
docker compose build app
./restaurar.sh /opt/zelar-<data>.tar     # pede para digitar RESTAURAR (--sim na frente dispensa)
docker compose up --detach
rm /opt/zelar-<data>.tar                 # está em claro
```

Num desastre de verdade o caminho é o mesmo. O `restaurar.sh` também aceita o `.tar.gpg`, mas isso exige a chave privada na máquina: só em ensaio.

Confira: entrar com uma conta existente, ver um paciente, abrir uma foto, baixar um relatório. Apague a máquina depois: ela tem dado de saúde.

## 7. Antes de publicar

- [ ] `docker compose logs app | grep "Serviço simulado"` sem nenhuma linha. Qualquer uma é configuração faltando no `.env`.
- [ ] Avaliação do assistente com a chave real atingindo as metas: o comando e o custo estão em `docs/backend/09-assistente.md` ("Avaliação").
- [ ] Advogado: termo de uso e consentimento, com os fornecedores citados, os 30 dias das cópias e o servidor no Brasil.
- [ ] Ensaio de restauração feito (seção 6).
- [ ] Chave privada das cópias guardada em dois lugares, fora do servidor.
- [ ] Site aberto no navegador com o console limpo (a política de conteúdo, CSP, bloqueia o que não for do próprio site ou a fonte do Google).
- [ ] O APK do Android compilado com `VITE_API_URL=https://SEU-DOMINIO`.
- [ ] Licença do QuestPDF (gera o PDF dos relatórios): a Community só vale abaixo do limite de faturamento anual da licença; confira o limite atual e, acima dele, compre a licença.
- [ ] Confirmação de e-mail: sem fornecedor ela não chega, e `REQUIRE_CONFIRMED_EMAIL` tem de ficar `false` (com `true` e o e-mail simulado a API não sobe, de propósito: trancaria todas as contas). **Ligado o fornecedor, mude para `true`**: a conta sem e-mail confirmado, nova ou antiga, entra e cai na tela "Confirme seu e-mail" até abrir o link. **Contas antigas ao ligar:** quem já cuida de alguém perde o acesso ao resto do app no pedido seguinte, até confirmar, mas continua podendo chamar, responder e encerrar a emergência (o botão fica na própria tela de confirmação); o que estava na fila do aparelho espera a confirmação e sai depois. Avise as pessoas antes de ligar, e confira que o e-mail de confirmação está chegando.
- [ ] Verificação em duas etapas: quem perde o celular e os dez códigos de recuperação fica sem a conta. Não há recuperação por e-mail nem por atendimento. Decida o procedimento (ver `docs/backend/11-integracao.md`, "Segundo fator e e-mail confirmado") antes de divulgar o recurso.
- [ ] Registro AAAA só depois de conferir o `client_ip` no log do Caddy (seção 2).

## 8. O que vigiar

- **`https://SEU-DOMINIO/health`** de fora, por um serviço de monitoramento, a cada minuto: 200 é a API e o banco de pé; 503 ou sem resposta, alarme.
- **Tarefas agendadas** (avisos, atrasos, e-mail de emergência): `docker compose logs --since 15m app | grep -E "Falha nas tarefas agendadas|Falha no envio dos avisos|Falha ao ouvir as mudanças"`. Linha repetida é problema. Não há alarme automático para elas: o `/health` não as enxerga.
- **Disco**: `df -h` e `docker system df`. Fotos e banco só crescem; a pasta local das cópias guarda 7 dias.
- **Cópias**: `systemctl list-timers zelar-backup.timer`, o resultado da última rodada (`journalctl -u zelar-backup.service`) e se o arquivo de hoje está no destino.
- **Certificado**: o Caddy renova sozinho; `docker compose logs caddy | grep -i error`.

## 9. O que há de segurança, em uma lista

- Só o Caddy publica porta. O banco e a API ficam na rede interna.
- A sessão do site vai num cookie `Secure`: fora de desenvolvimento a API não pode ser exposta por HTTP puro (o navegador descarta o cookie e a sessão some ao recarregar), e o proxy tem de repassar o `Host` do pedido sem trocar (o Caddy repassa), senão o navegador sem `Sec-Fetch-Site` tem a renovação recusada.
- HSTS e `nosniff` em toda resposta, pelo Caddy; CSP, `X-Frame-Options` e `Referrer-Policy` nas páginas, pela API.
- O endereço de quem pede (`X-Forwarded-For`) só é aceito vindo da rede interna do compose. Cadastro, login e nova senha: 20 pedidos por minuto por endereço (`Auth__RequestsPerMinute`).
- Os caminhos com chave (`/r/...`, `/convite/...`) não vão para o log do Caddy, e o log não guarda cabeçalhos. O log da API não registra pedidos.
- Cada contêiner tem teto de memória (`APP_MEMORY`, `POSTGRES_MEMORY`, `VOICE_MEMORY`, `EMBEDDINGS_MEMORY`) e as imagens base têm a versão fixada (`Dockerfile` e `docker-compose.yml`): atualizar é trocar o número e ensaiar.
- A fonte (Manrope) vem do Google: o navegador de cada pessoa entrega o IP ao Google e a fonte não carrega sem internet. Hospedar a fonte no próprio site é mudança do front, para depois; aí a CSP perde as duas exceções.
- O áudio de voz é transcrito no próprio servidor (contêiner `voz`, sem porta publicada) e não vai a fornecedor nenhum.
- As notificações passam pelo provedor do navegador (Google, Apple, Mozilla, Microsoft) **cifradas** e só levam o tipo do aviso e o apelido do paciente, nunca remédio ou texto livre.
- Segredos só no `.env` (fora do git, `chmod 600`). Um teste do projeto varre o repositório atrás de chaves.
- Verificação em duas etapas opcional por conta (código de aplicativo autenticador). O segredo de cada conta fica no banco cifrado com as chaves de `/data/keys`: **perder essa pasta deixa todos os segredos ilegíveis**, e cada pessoa só entra com um código de recuperação. A pasta vai nas cópias; restaure-a junto com o banco.
- As chaves de sessão ficam em `/data/keys`, **sem cifra em disco** (o aviso `No XML encryptor configured` no log é isso). Vão cifradas nas cópias.

## 10. O que foi e o que não foi testado

Ensaiado numa máquina de desenvolvimento, em 27/12/2026, com o compose de ensaio (domínio `localhost`, portas presas a `127.0.0.1`), a partir de uma cópia limpa do projeto:

- a imagem compilou; `migrar.sh` criou o banco e, repetido, só fez a cópia;
- os quatro contêineres subiram; o site e o `/health` responderam por HTTPS; um navegador sem tela entrou com uma conta com paciente e andou pelas telas sem violação da CSP;
- a voz foi transcrita no contêiner `voz` em cerca de 2 s (frase de 5 s, 4 núcleos), e a chave de `gerar-chaves-push.sh` foi aceita pela API;
- em uso leve, os quatro contêineres somaram menos de 600 MB de memória;
- `backup.sh` gerou a cópia cifrada com a API parada e com ela no ar, e entregou ao comando de envio (que copiou para outra pasta);
- com as contas, os arquivos e as chaves apagados de propósito, `restaurar.sh` recusou sem a palavra `RESTAURAR` e, com ela, trouxe tudo de volta do `.tar.gpg`: o login, a foto e o áudio da passagem, idênticos.

Repetido na noite de 27/12/2026 com a imagem do banco trocada para `pgvector/pgvector:1.0.0-pg17-trixie` (PostgreSQL 17.12): migração duas vezes, cópia, destruição e restauração, com as 44 tabelas nas mesmas contagens e os arquivos idênticos; login, foto, voz e 13 telas do site conferidos depois. A migração `KnowledgeVectors` (28/12/2026) cria a extensão `vector`.

Em 25/12/2026, com a versão anterior: restauração do `.tar` já decifrado, volta atrás pelo `.dump` e restauração num segundo projeto vazio com outra senha de banco.

**Não testado:**

- Certificado de verdade (Let's Encrypt) num domínio real, e HTTP/3.
- Um servidor de verdade: firewall, pouca memória, reinício da máquina.
- O envio da cópia para fora de verdade (`BACKUP_UPLOAD_COMMAND` só copiou para outra pasta), o exemplo com `rclone` e a expiração no destino.
- O timer do systemd e a linha do cron.
- Restauração numa máquina fisicamente separada, e com volume de dados real (fotos, banco grande).
- O teto de memória sob carga (1 GB para a API: gerar PDF grande ou muitas fotos de uma vez não foi medido).
- O service worker sob o Caddy: o certificado do ensaio é próprio e o navegador recusa o script.
- Fornecedor real de e-mail e push num aparelho. O envio de e-mail foi conferido só com um servidor SMTP local; o assistente, com a chave real, fora do contêiner.

## App Android

O app (`mobile/`, feito com Capacitor) mostra o zelar.life numa janela própria: as telas mudam junto com o site. Gerar outro só quando mudar algo em `mobile/` (nome, ícone, permissões), subindo antes o `versionCode` em `mobile/android/app/build.gradle`.

```bash
cd mobile
npm install
npx cap sync android
cd android
export ANDROID_HOME=~/.local/share/android-sdk JAVA_HOME=$(mise where java@temurin-21)
./gradlew assembleRelease
cp app/build/outputs/apk/release/app-release.apk ../../frontend/public/zelar.apk
```

- **Chave de assinatura:** `~/.local/share/zelar-assinatura/`, fora do repositório. Guardar uma cópia em outro lugar: sem ela o celular recusa a atualização e é preciso desinstalar o app.
- **Convites abrindo no app:** `frontend/public/assetlinks.json` tem a impressão digital da chave e sai em `/.well-known/assetlinks.json`. Se não bater, o convite abre no navegador.
- **Salvar PDF:** depende da versão do site com `utils/nativeApp.ts`; antes de publicá-la, o botão de baixar não faz nada no app.
- **Conferir depois de publicar:** `curl https://zelar.life/.well-known/assetlinks.json`, abrir um convite e baixar um PDF pelo celular.
