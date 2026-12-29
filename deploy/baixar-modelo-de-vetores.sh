#!/usr/bin/env bash
# Baixa o modelo da busca pelo sentido (334 MB) para deploy/modelos e confere o conteúdo.
set -euo pipefail
cd "$(dirname "$0")"

model=embeddinggemma-300M-Q8_0.gguf
checksum=b5ce9d77a3fc4b3b39ccb5643c36777911cc4eb46a66962eadfa3f5f60490d63
mkdir -p modelos
curl --fail --location --output "modelos/$model.parcial" \
  "https://huggingface.co/ggml-org/embeddinggemma-300M-GGUF/resolve/main/$model"
echo "$checksum  modelos/$model.parcial" | sha256sum --check --quiet
mv "modelos/$model.parcial" "modelos/$model"
echo "Modelo pronto: $PWD/modelos/$model"
