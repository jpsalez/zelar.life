#!/usr/bin/env bash
# Cópia diária: o banco e os arquivos (fotos e chaves), cifrados com a chave pública e mandados para fora da
# máquina. Aqui ficam BACKUP_KEEP_DAYS dias; no destino, BACKUP_REMOTE_KEEP_DAYS. Configuração no .env.
set -euo pipefail
cd "$(dirname "$0")"
umask 077
set -a
. ./.env
set +a
: "${BACKUP_PUBLIC_KEY:?defina no .env}" "${BACKUP_DIR:?defina no .env}"
export BACKUP_REMOTE_KEEP_DAYS="${BACKUP_REMOTE_KEEP_DAYS:-30}"

mkdir -p "$BACKUP_DIR"
# Na pasta das cópias, não em /tmp: o dado em claro não vai para a memória nem para outro disco.
work=$(mktemp -d -p "$BACKUP_DIR" .trabalho.XXXXXX)
trap 'rm -rf "$work"' EXIT
export BACKUP_FILE="$BACKUP_DIR/zelar-$(date -u +%Y%m%dT%H%M%SZ).tar.gpg"

# O banco antes dos arquivos: arquivo a mais não faz falta; registro sem o arquivo dele, faz.
docker compose exec -T postgres pg_dump -U zelar --format=custom zelar > "$work/banco.dump"
# Por um contêiner à parte: a cópia sai mesmo com a API parada.
docker compose run --rm --no-deps -T --entrypoint tar app --create --directory /data files keys \
  > "$work/dados.tar"
tar --create --directory "$work" banco.dump dados.tar \
  | gpg --batch --yes --trust-model always --recipient-file "$BACKUP_PUBLIC_KEY" \
      --output "$BACKUP_FILE.parcial" --encrypt
mv "$BACKUP_FILE.parcial" "$BACKUP_FILE"

if [ -n "${BACKUP_UPLOAD_COMMAND:-}" ]; then
  sh -c "$BACKUP_UPLOAD_COMMAND"
else
  echo "BACKUP_UPLOAD_COMMAND vazio: a cópia ficou só nesta máquina." >&2
fi

find "$BACKUP_DIR" -name 'zelar-*.tar.gpg*' -mtime "+${BACKUP_KEEP_DAYS:-7}" -delete
echo "Cópia feita: $BACKUP_FILE"
