#!/usr/bin/env python3
"""Garante que todo código alterado passe pelo agente code-quality.

SubagentStop (code-quality): grava a impressão digital do código revisado.
Stop: se o código atual difere do último revisado, bloqueia uma vez e pede a revisão.
"""

import hashlib
import json
import subprocess
import sys
import tempfile
from pathlib import Path

CODE_SUFFIXES = {".cs", ".csproj", ".sql", ".ts", ".tsx", ".js", ".jsx", ".css"}
IGNORED_DIRS = {"docs", ".claude", "node_modules"}
REASON = (
    "Há código alterado sem revisão do agente code-quality: "
    "rode-o sobre o diff antes de concluir."
)


def git(root, *args):
    result = subprocess.run(["git", "-C", root, *args], capture_output=True, check=True)
    return result.stdout.decode()


def is_code(path):
    parts = Path(path).parts
    return Path(path).suffix in CODE_SUFFIXES and not IGNORED_DIRS & set(parts)


def fingerprint(root):
    """Hash do conteúdo de todo arquivo de código que difere do HEAD (ou é novo)."""
    tracked = git(root, "diff", "HEAD", "--name-only", "-z")
    untracked = git(root, "ls-files", "--others", "--exclude-standard", "-z")
    paths = sorted(filter(is_code, set((tracked + untracked).split("\0"))))
    if not paths:
        return None
    digest = hashlib.sha256()
    for path in paths:
        file = Path(root, path)
        digest.update(path.encode())
        digest.update(file.read_bytes() if file.exists() else b"<removido>")
    return digest.hexdigest()


def state_file(root):
    key = hashlib.sha256(root.encode()).hexdigest()[:16]
    return Path(tempfile.gettempdir(), "zelar-quality-gate", key)


def main():
    event = json.load(sys.stdin)
    root = git(event["cwd"], "rev-parse", "--show-toplevel").strip()
    current = fingerprint(root)
    state = state_file(root)

    if event["hook_event_name"] == "SubagentStop":
        if event.get("agent_type") == "code-quality" and current:
            state.parent.mkdir(exist_ok=True)
            state.write_text(current)
        return

    reviewed = state.read_text() if state.exists() else None
    if current and current != reviewed and not event.get("stop_hook_active"):
        print(json.dumps({"decision": "block", "reason": REASON}, ensure_ascii=False))


try:
    main()
except Exception:
    pass  # o hook nunca deve travar o usuário por erro próprio
