#!/usr/bin/env bash
# Escreve o par de chaves das notificações (VAPID), para colar no .env. Gere uma vez só: com outro par, cada aparelho
# só volta a receber depois de abrir o app de novo.
set -euo pipefail

key=$(mktemp)
trap 'rm -f "$key"' EXIT
openssl ecparam -name prime256v1 -genkey -noout -outform DER > "$key"

base64url() {
  base64 -w0 | tr '+/' '-_' | tr -d '='
}

# No formato DER da P-256, a chave privada são os 32 bytes depois dos 7 primeiros, e a pública os 65 finais.
echo "PUSH_PUBLIC_KEY=$(tail -c 65 "$key" | base64url)"
echo "PUSH_PRIVATE_KEY=$(tail -c +8 "$key" | head -c 32 | base64url)"
