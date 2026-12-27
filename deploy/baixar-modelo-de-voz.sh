#!/usr/bin/env bash
# Baixa o modelo que transcreve a voz (181 MB) para deploy/modelos e confere o conteúdo.
set -euo pipefail
cd "$(dirname "$0")"

model=ggml-small-q5_1.bin
checksum=ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb
mkdir -p modelos
curl --fail --location --output "modelos/$model.parcial" \
  "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/$model"
echo "$checksum  modelos/$model.parcial" | sha256sum --check --quiet
mv "modelos/$model.parcial" "modelos/$model"
echo "Modelo pronto: $PWD/modelos/$model"
