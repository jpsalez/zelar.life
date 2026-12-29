#!/usr/bin/env bash
# Publica um commit da main: ./publicar.sh <commit>. O GitHub Actions chama este script por SSH, com uma chave
# que só executa isto e manda o commit em SSH_ORIGINAL_COMMAND.
set -euo pipefail
cd "$(dirname "$0")"

# Com &&: dentro de um if, o set -e não vale. O endereço público confere também o Caddy.
use_version() {
  sed -i "s/^ZELAR_VERSION=.*/ZELAR_VERSION=$1/" .env \
    && docker compose up --detach --wait --wait-timeout 180 \
    && docker compose restart caddy \
    && curl --fail --silent --show-error --output /dev/null --retry 10 --retry-delay 3 --retry-all-errors \
      "https://$(sed -n 's/^ZELAR_DOMAIN=//p' .env)/health"
}

# Numa função: o bash lê o script inteiro antes que o git o troque.
publish() {
  local commit=${1:-${SSH_ORIGINAL_COMMAND:-}} previous version
  [[ $commit =~ ^[0-9a-f]{40}$ ]] || { echo "Informe o commit completo." >&2; exit 1; }
  exec 9> /tmp/zelar-publicar.lock
  flock 9

  git fetch --quiet origin main
  git merge-base --is-ancestor "$commit" origin/main || { echo "O commit não está na main." >&2; exit 1; }
  git merge --ff-only --quiet "$commit"

  previous=$(sed -n 's/^ZELAR_VERSION=//p' .env)
  version=$(git rev-parse --short HEAD)
  if [ "$previous" = "$version" ]; then
    use_version "$version"
    echo "Já estava no ar: $version"
    exit
  fi

  docker compose run --rm --no-deps caddy caddy validate --config /etc/caddy/Caddyfile
  [ -f modelos/embeddinggemma-300M-Q8_0.gguf ] || ./baixar-modelo-de-vetores.sh
  ZELAR_VERSION=$version docker compose build app
  ZELAR_VERSION=$version ./migrar.sh

  if ! use_version "$version"; then
    docker compose logs --tail 40 app || true
    echo "A versão $version não subiu. Voltando para a $previous." >&2
    use_version "$previous"
    exit 1
  fi
  echo "No ar: $version"
  exit
}

publish "$@"
