#!/usr/bin/env bash
# Aplica as migrações da versão do .env (ZELAR_VERSION), antes de trocar a que está no ar.
# Antes, guarda uma cópia do banco na máquina, para a volta atrás.
set -euo pipefail
cd "$(dirname "$0")"
umask 077

copies=copias
mkdir -p "$copies"
docker compose up --detach --wait postgres

# Numa variável: se a consulta falhar, o script para aqui em vez de migrar sem cópia.
history=$(docker compose exec -T postgres psql -U zelar -d zelar -v ON_ERROR_STOP=1 -Atc \
  "SELECT to_regclass('\"__EFMigrationsHistory\"')")
if [ -n "$history" ]; then
  copy="$copies/antes-da-migracao-$(date -u +%Y%m%dT%H%M%SZ).dump"
  docker compose exec -T postgres pg_dump -U zelar --format=custom zelar > "$copy.parcial"
  mv "$copy.parcial" "$copy"
  echo "Cópia do banco: $PWD/$copy"
  find "$copies" -name 'antes-da-migracao-*.dump' -mtime +7 -delete
fi

docker compose run --rm --no-deps --entrypoint ./migrate app
