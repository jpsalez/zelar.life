#!/usr/bin/env python3
"""Lembra a skill certa na hora certa.

UserPromptSubmit: pelo texto do pedido. PreToolUse (Edit|Write): pelo arquivo e
pelo conteúdo que vai ser escrito. Cada dica aparece uma vez por agente na sessão.
"""

import json
import re
import sys
import tempfile
from pathlib import Path

USER_ONLY = "só o usuário pode chamar; sugira que ele digite"

PROMPT_HINTS = {
    "design": (
        r"\b(nova tela|tela nova|redesenh|layout|identidade visual|design)",
        "Direção visual: skill `frontend-design:frontend-design`; a especificação é do agente `ui-ux-designer`.",
    ),
    "motion": (
        r"\b(anima|transiç|movimento|motion)",
        "Movimento: skill `emil:animate` (várias peças juntas: `emil:choreograph`). "
        f"Revisão de animações: `/emil:review-animations` ({USER_ONLY}).",
    ),
    "gestures": (
        r"\b(gesto|arrast|desliz|swipe|sheet|painel inferior|sobe do rodapé)",
        "Gestos e painéis: skill `emil:gestures`.",
    ),
    "mobile": (
        r"\b(celular|mobile|toque|teclado virtual)",
        "Web no celular: skill `emil:mobile-native`.",
    ),
    "ui-review": (
        r"\b(revis\w+|audit\w+|acessibilidade)\b.*\b(tela|interface|ui|ux|acessibilidade)|\bacessibilidade",
        "Revisão de interface: skill `web-design-guidelines`, pelo agente `ui-ux-designer`.",
    ),
    "worst-case": (
        r"\b(nome longo|pior caso|estado vazio|lista vazia|quebra a tela|estress)",
        "Dados no pior caso: skill `emil:break-ui`.",
    ),
    "layout-shift": (
        r"\b(layout shift|cls|pula|pulando|salta ao carregar)",
        "Conteúdo que pula: skill `emil:fix-layout-shift`.",
    ),
    "charts": (
        r"\b(gráfico|grafico|chart|dashboard)",
        "Gráficos: skill `dataviz` antes de escrever o primeiro.",
    ),
    "library": (
        r"\b(biblioteca|library|dependência nova|qual lib)",
        f"Escolha de biblioteca de interface: `/emil:pick-ui-library` ({USER_ONLY}). Dependência nova só combinando antes.",
    ),
    "claude-sdk": (
        r"\b(sdk|anthropic|claude api|agente de ia|tool use|prompt do agente)",
        "SDK do Claude: skill `claude-api` antes de escrever ou revisar a integração.",
    ),
}

FILE_HINTS = {
    "react": (
        r"^.*frontend/src/.*\.tsx$",
        "React: skill `vercel-react-best-practices` (ignore as regras de Next.js e de servidor); "
        "ao desenhar a API de um componente, `vercel-composition-patterns`.",
    ),
    "page": (
        r"^.*frontend/src/pages/.*\.tsx$",
        "Tela: confira a seção dela em `docs/planejamento-telas.md` e trate os estados vazio, carregando e erro. "
        "Dúvida visual vai para o agente `ui-ux-designer`.",
    ),
    "css": (
        r"^.*frontend/src/.*\.css$",
        "CSS: use os tokens de `src/styles/global.css` e a paleta do CLAUDE.md. "
        "Skill `emil:mobile-native` para o celular e `emil:emil-design-eng` para o acabamento.",
    ),
    "css-motion": (
        r"\b(transition|animation)[\w-]*\s*:|@keyframes",
        "Movimento no CSS: skill `emil:animate`; respeite `prefers-reduced-motion`.",
    ),
    "claude-sdk": (
        r"\b(using Anthropic|AnthropicClient|Anthropic\.)",
        "SDK do Claude: skill `claude-api` antes de escrever.",
    ),
}


def unseen(marker_dir: Path, key: str) -> bool:
    marker = marker_dir / key
    if marker.exists():
        return False
    marker.touch()
    return True


def main() -> None:
    event = json.load(sys.stdin)
    name = event["hook_event_name"]
    if name == "UserPromptSubmit":
        hints, text = PROMPT_HINTS, event.get("prompt", "")
    else:
        tool_input = event.get("tool_input", {})
        written = tool_input.get("content") or tool_input.get("new_string") or ""
        hints, text = FILE_HINTS, f"{tool_input.get('file_path', '')}\n{written}"

    owner = f"{event.get('session_id', 'session')}-{event.get('agent_id', 'main')}"
    marker_dir = Path(tempfile.gettempdir()) / "zelar-skill-hints" / owner
    marker_dir.mkdir(parents=True, exist_ok=True)

    found = [
        hint
        for key, (pattern, hint) in hints.items()
        if re.search(pattern, text, re.IGNORECASE | re.MULTILINE)
        and unseen(marker_dir, f"{name}-{key}")
    ]
    if found:
        context = "\n".join(found)
        print(json.dumps({"hookSpecificOutput": {"hookEventName": name, "additionalContext": context}}))


main()
