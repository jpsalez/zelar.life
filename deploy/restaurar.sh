#!/usr/bin/env bash
# Restaura uma cópia, substituindo o banco inteiro:
#   ./restaurar.sh zelar-<data>.tar           banco e arquivos, já decifrado fora do servidor (o normal)
#   ./restaurar.sh zelar-<data>.tar.gpg       idem, decifrando aqui: a chave privada precisa estar nesta máquina
#   ./restaurar.sh antes-da-migracao-<data>.dump   só o banco (volta atrás de uma migração)
# Pede para digitar RESTAURAR; com --sim na frente, não pergunta.
set -euo pipefail
confirmed=no
if [ "${1:-}" = --sim ]; then
  confirmed=yes
  shift
fi
copy=$(realpath "${1:?informe o arquivo da cópia}")
cd "$(dirname "$0")"
umask 077

if [ "$confirmed" != yes ]; then
  read -r -p "Isto apaga o banco atual e põe o de $(basename "$copy") no lugar. Digite RESTAURAR: " answer
  [ "$answer" = RESTAURAR ] || { echo "Nada foi feito." >&2; exit 1; }
fi

work=$(mktemp -d -p "$(dirname "$copy")" .trabalho.XXXXXX)
trap 'rm -rf "$work"' EXIT
case "$copy" in
  *.dump) cp "$copy" "$work/banco.dump" ;;
  *.tar) tar --extract --directory "$work" --file "$copy" ;;
  *) gpg --batch --decrypt "$copy" | tar --extract --directory "$work" ;;
esac

docker compose stop app
docker compose up --detach --wait postgres
# O esquema inteiro, não tabela por tabela: o que foi criado depois da cópia não pode sobrar.
docker compose exec -T postgres psql -U zelar -d zelar -v ON_ERROR_STOP=1 --quiet \
  -c 'DROP SCHEMA public CASCADE' -c 'CREATE SCHEMA public'
docker compose exec -T postgres pg_restore -U zelar --dbname zelar --no-owner --exit-on-error \
  < "$work/banco.dump"

if [ -f "$work/dados.tar" ]; then
  docker compose run --rm --no-deps -T --entrypoint tar app --extract --directory /data < "$work/dados.tar"
fi

echo "Restaurado. Suba a API: docker compose up --detach"
