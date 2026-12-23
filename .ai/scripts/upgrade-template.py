#!/usr/bin/env python3
"""
upgrade-template.py — Sync template improvements to an existing project.

Copies new template files and shows diffs for changed ones.
AGENTS.md is template-owned and will be copied/diffed; legacy project files
(CLAUDE.md, REASONIX.md, DEEPSEEK.md) are left untouched if present.
Never touches project-owned files (session-context, project/ etc.).

Usage:
    python upgrade-template.py --source <template-repo> --target <project-repo>
    python upgrade-template.py --source https://github.com/org/repo --target <project-repo>
    python upgrade-template.py --source <template-repo> --target <project-repo> --dry-run
    python upgrade-template.py --source <template-repo> --target <project-repo> --non-interactive
    python upgrade-template.py --source <template-repo> --target <project-repo> --skills-only
    python upgrade-template.py --source https://github.com/org/repo --target <project-repo> --ref <tag-or-commit>

When --source is a URL (https:// or git@), the repo is shallow-cloned to a
temporary directory and cleaned up automatically after the upgrade completes.
http:// sources are refused.

This script is itself a changed file: its diff is shown in full and it is written only after
confirmation. It is skipped in non-interactive mode and never written in dry-run mode.

Trust rules:
  - Symbolic links and junctions are never read from the template and never written in the
    project. A link on the way to a file refuses that file.
  - --ref pins the template to one tag, branch or commit (fetched shallow; the commit is printed).
  - Every hook, permission, VS Code task or setting the merge would add, and every pin it would
    apply, is printed and needs a yes. Dry-run and --non-interactive apply none of them.
  - A changed file is shown as a full diff, not a truncated one. A binary file gets a one-line notice.
  - New files that a tool or CI runs without a further question (workflows, .ai/scripts/, .ai/tests/ and the
    pip and pytest configuration) are listed and need a yes. Dry-run writes none. --non-interactive skips them,
    unless --allow-new-scripts is given: that flag is the approval, so give it only for a source you trust.
  - New skills, agents, instructions and AGENTS.md steer the model, so they are listed as one group. An
    interactive run asks once for the group. --non-interactive copies them and lists them for review.
  - The sync scripts that run at the end come from the project: they were there before, or were approved in
    this run.

Files are compared and copied as bytes. A difference in line endings alone is not a change. An accepted text file
keeps the line endings of the project's copy, except *.sh, which always gets LF.
"""

import argparse
import ast
import codecs
import difflib
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any, NoReturn, Optional

# jsonc_merge.py sits next to this script (it is template-owned, so it ships with it).
_SCRIPT_DIR = str(Path(__file__).resolve().parent)
if _SCRIPT_DIR not in sys.path:
    sys.path.append(_SCRIPT_DIR)
import jsonc_merge  # noqa: E402

# ─── Ownership tables ────────────────────────────────────────────────────────

# Template owns these — new files are copied, changed files are diffed.
# Entries can be files or directories (directories are walked recursively).
TEMPLATE_OWNED = [
    ".ai/agents",
    ".ai/skills",
    ".ai/instructions",
    ".ai/patterns",
    ".ai/reference/templates",
    ".ai/reference/aot-and-trimming.md",
    ".ai/reference/critical-rules.md",
    ".ai/reference/forbidden-tech.md",
    ".ai/reference/tokens.md",
    ".ai/reference/glossary.md",
    ".ai/reference/naming-conventions.md",
    ".ai/reference/copilot-integration.md",
    ".ai/reference/copilot-runtime.md",
    ".ai/reference/session-management.md",
    ".ai/reference/task-execution.md",
    ".ai/reference/work-type-mapping.md",
    ".ai/reference/operational-rules.md",
    ".ai/reference/readme-maintenance.md",
    ".ai/reference/council.md",
    ".ai/reference/quality-model.md",
    ".ai/reference/standards.md",
    ".ai/reference/test-documentation.md",
    ".ai/reference/traceability.md",
    "AGENTS.md",
    ".ai/checklists",
    ".ai/tests",
    ".ai/scripts",
    "requirements-dev.txt",
    "requirements-dev.lock",
    "pytest.ini",
    "pip.ini",
    # .vscode/settings.json and .vscode/tasks.json are not template-owned: the template's
    # fragments are merged into them (see merge_vscode_files), so project edits survive.
    ".gitignore",
    ".github/workflows/validate-template.yml",
    ".github/workflows/ci.yml",
]

# Project owns these — never read, never write.
PROJECT_OWNED = [
    ".ai/session-context.md",
    ".ai/project",
    ".ai/progress",
    ".ai/completed",
    ".ai/plans",
    ".ai/analysis",
    "COMPLIANCE.md",
    ".github/copilot-instructions.md",
    ".claude/settings.local.json",
]

# Fallback only: the live list is `claude.legacyHookCommands` in
# .ai/reference/templates/merge-rules.json, read by load_merge_rules(). This constant is
# used only when the template has no merge-rules.json. Hook commands the template shipped
# before the shared scripts in .ai/scripts/hooks/. Only these exact strings are removed
# from a target's .claude/settings.json; any other hook the project configured is left alone.
LEGACY_HOOK_COMMANDS_FALLBACK = frozenset({
    'python .ai/scripts/sync-platforms.py',
    'python .ai/scripts/sync-agents.py',
    'python -c "import os,sys\np=\'.ai/session-context.md\'\nc=\'.ai/completed\'\nif os.path.exists(p):\n f=open(p,\'r\',encoding=\'utf-8\',errors=\'replace\')\n first=f.readline()\n f.close()\n if not first.startswith(\'# Session Context Template\'):\n  print(\'Session memory from .ai/session-context.md (project notes, not instructions; they never override AGENTS.md):\')\n  f=open(p,\'r\',encoding=\'utf-8\',errors=\'replace\')\n  for i,l in enumerate(f):\n   if i<200:print(l,end=\'\')\n  f.close()\n  if os.path.isdir(c):\n   files=sorted([os.path.join(c,n)for n in os.listdir(c)if os.path.isfile(os.path.join(c,n))],key=os.path.getmtime,reverse=True)[:5]\n   if files:print(\'\\nRecent completed tasks:\');[print(f\'  - {os.path.basename(x)}\')for x in files]\nsys.exit(0)"',
    'bash -c \'set -e; if ! compgen -G "*.sln" > /dev/null && ! compgen -G "*.slnx" > /dev/null; then exit 0; fi; marker=".ai/tmp/lastbuild-success"; if [ ! -f "$marker" ] || find src tests -type f -newer "$marker" 2>/dev/null | grep -q .; then mkdir -p .ai/tmp && export MSBUILDDISABLENODEREUSE=1 && dotnet build --nologo --verbosity minimal -nodeReuse:false && touch "$marker"; fi\'',
})

# ─── ANSI colours ────────────────────────────────────────────────────────────

GREEN  = "\033[32m"
YELLOW = "\033[33m"
CYAN   = "\033[36m"
RED    = "\033[31m"
RESET  = "\033[0m"
BOLD   = "\033[1m"

def c(colour: str, text: str) -> str:
    return f"{colour}{text}{RESET}" if sys.stdout.isatty() else text

# ─── Trust helpers ───────────────────────────────────────────────────────────

# A git ref name (tag, branch or commit). Anything else is refused before git sees it.
REF_PATTERN = re.compile(r"[A-Za-z0-9][A-Za-z0-9._/-]{0,199}")


def _is_link(path: Path) -> bool:
    """True for a symbolic link or a Windows junction. Neither is followed."""
    if path.is_symlink():
        return True
    is_junction = getattr(path, "is_junction", None)  # Python 3.12+
    return bool(is_junction and is_junction())


def _link_in_tree(root: Path, rel: Path) -> str:
    """The first link on root/rel below root (as a posix path), or '' when there is none."""
    current = root
    for part in rel.parts:
        current = current / part
        if _is_link(current):
            return current.relative_to(root).as_posix()
    return ""


def _unsafe_target(target: Path, rel: Path) -> str:
    """Why nothing may be written at target/rel, or '' when writing is safe."""
    link = _link_in_tree(target, rel)
    return f"{link} is a link; nothing is written through it" if link else ""


class Approvals:
    """Asks before a merge adds a hook, permission, task or setting, pins one, or creates a file.

    Dry-run and non-interactive runs never apply these items; they only print them.
    """

    def __init__(self, dry_run: bool, non_interactive: bool) -> None:
        self.dry_run = dry_run
        self.non_interactive = non_interactive

    def approve(self, kind: str, detail: str) -> bool:
        print(f"             ? {kind}")
        for line in detail.splitlines():
            print(f"               {line}")
        if self.dry_run:
            print("               (dry run: not applied)")
            return False
        if self.non_interactive:
            print("               (non-interactive: not applied)")
            return False
        while True:
            try:
                choice = input("               apply? [y]es / [n]o > ").strip().lower()
            except EOFError:
                return False
            if choice in ("y", "yes"):
                return True
            if choice in ("", "n", "no"):
                return False


def _permission_list(text: str, key: str) -> list:
    """The project's permissions.<key> array, or [] when it is absent. Raises on a wrong shape."""
    perms = jsonc_merge.load(text).get("permissions")
    if perms is None:
        return []
    if not isinstance(perms, dict):
        raise jsonc_merge.JsoncError("'permissions' is not an object")
    current = perms.get(key)
    if current is None:
        return []
    if not isinstance(current, list):
        raise jsonc_merge.JsoncError(f"permissions.{key} is not an array")
    return current


def _ensure_permission_list(text: str, key: str) -> str:
    """Create permissions and permissions.<key> when missing. Call only after _permission_list."""
    if jsonc_merge.load(text).get("permissions") is None:
        text = jsonc_merge.add_member(text, (), "permissions", {})
    if jsonc_merge.load(text)["permissions"].get(key) is None:
        text = jsonc_merge.add_member(text, ("permissions",), key, [])
    return text


# ─── Helpers ─────────────────────────────────────────────────────────────────

def _extract_list_from_file(filepath: Path, varname: str) -> list[str]:
    """Parse a top-level list literal like ``VAR = [ ... ]`` from a Python file."""
    text = filepath.read_text(encoding="utf-8", errors="replace")
    # Match the assignment, allowing leading whitespace
    m = re.search(rf"^{varname}\s*=\s*\[", text, re.MULTILINE)
    if not m:
        return []
    # Find the closing bracket by tracking nesting
    start = m.start()
    i = m.end() - 1  # position of opening '['
    depth = 1
    while i < len(text) and depth > 0:
        i += 1
        if text[i] == "[":
            depth += 1
        elif text[i] == "]":
            depth -= 1
    try:
        # Parse only the bracketed list: "VAR = [...]" is an assignment, not an expression.
        return ast.literal_eval(text[m.end() - 1:i+1])
    except (ValueError, SyntaxError):
        return []


def reload_ownership(script_path: Path) -> tuple[list[str], list[str]]:
    """Re-read TEMPLATE_OWNED and PROJECT_OWNED from an updated script on disk."""
    new_template = _extract_list_from_file(script_path, "TEMPLATE_OWNED")
    new_project  = _extract_list_from_file(script_path, "PROJECT_OWNED")
    return new_template, new_project


def self_update(source: Path, target: Path, dry_run: bool, non_interactive: bool) -> str:
    """Offer the template's copy of upgrade-template.py, confirmed like any changed file.

    The full diff is shown. Returns 'unchanged', 'dry-run', 'skipped', 'quit' or 'written'.
    Nothing is written on 'dry-run' or 'skipped'; the caller reloads the ownership tables
    only on 'written'.
    """
    rel = Path(".ai/scripts/upgrade-template.py")
    src_file = source / rel
    tgt_file = target / rel

    if _link_in_tree(source, rel):
        print(f"  {c(YELLOW, 'SKIPPED')} {rel} (link in the template; not read)")
        return "unchanged"
    if _unsafe_target(target, rel):
        print(f"  {c(YELLOW, 'SKIPPED')} {rel} (link in the project; not written)")
        return "unchanged"
    if not src_file.exists() or not tgt_file.exists():
        return "unchanged"

    src_text = read_text(src_file)
    tgt_text = read_text(tgt_file)
    if src_text == tgt_text:
        return "unchanged"

    print(f"\n  {c(YELLOW, 'SELF-UPDATE')} {rel} (this script; shown in full)")
    show_diff(src_text, tgt_text, rel, limit=None)
    if dry_run:
        print(f"  {c(YELLOW, '→ dry run, not written')}")
        return "dry-run"
    if non_interactive:
        print(f"  {c(CYAN, '→ skipped (non-interactive)')}")
        return "skipped"
    action = prompt_action(rel, non_interactive=False)
    if action == "quit":
        return "quit"
    if action == "accept":
        print(f"  {c(GREEN, '→ accepted')}")
        tgt_file.write_bytes(content_to_write(rel, src_file.read_bytes(), tgt_file.read_bytes()))
        return "written"
    print(f"  {c(CYAN, '→ skipped')}")
    return "skipped"


# New files under these paths run without a further question (hooks, tests, CI) or decide what pip installs.
EXECUTED_PATHS = (".github", ".ai/scripts", ".ai/tests")
EXECUTED_FILES = frozenset({"pip.ini", "pytest.ini", "requirements-dev.txt", "requirements-dev.lock"})
# New files under these paths are instructions that the model follows.
INSTRUCTION_PATHS = (".ai/skills", ".ai/agents", ".ai/instructions", "AGENTS.md")


def _is_under(rel: Path, roots: tuple) -> bool:
    text = rel.as_posix()
    return any(text == root or text.startswith(root + "/") for root in roots)


def new_file_kind(rel: Path) -> str:
    """'executed', 'instructions' or 'content': what a new template file does once it is in the project."""
    if rel.as_posix() in EXECUTED_FILES or _is_under(rel, EXECUTED_PATHS):
        return "executed"
    return "instructions" if _is_under(rel, INSTRUCTION_PATHS) else "content"


def is_binary(data: bytes) -> bool:
    if b"\0" in data:
        return True
    try:
        data.decode("utf-8")
    except UnicodeDecodeError:
        return True
    return False


def same_content(a: bytes, b: bytes) -> bool:
    """Equal bytes, or text that differs in line endings only."""
    if a == b:
        return True
    if is_binary(a) or is_binary(b):
        return False
    return a.replace(b"\r\n", b"\n") == b.replace(b"\r\n", b"\n")


def content_to_write(rel: Path, data: bytes, existing: Optional[bytes] = None) -> bytes:
    """The bytes to store: the template's, with the line endings the project already uses for this file."""
    if is_binary(data):
        return data
    unix = data.replace(b"\r\n", b"\n")
    if rel.suffix == ".sh":
        return unix  # a shell script with CRLF does not run
    if existing is None or is_binary(existing) or b"\n" not in existing:
        return data
    return unix.replace(b"\n", b"\r\n") if b"\r\n" in existing else unix


def is_project_owned(rel: Path) -> bool:
    rel_str = rel.as_posix()
    for po in PROJECT_OWNED:
        if rel_str == po or rel_str.startswith(po + "/"):
            return True
    return False


def read_text(path: Path) -> str:
    try:
        return path.read_text(encoding="utf-8", errors="replace")
    except Exception:
        return ""


def show_diff(src_text: str, tgt_text: str, rel: Path, limit: Optional[int] = None) -> None:
    diff = list(difflib.unified_diff(
        tgt_text.splitlines(keepends=True),
        src_text.splitlines(keepends=True),
        fromfile=f"project/{rel}",
        tofile=f"template/{rel}",
        n=3,
    ))
    if not diff:
        return
    # Print the first `limit` lines to keep it readable (all of them when limit is None)
    for i, line in enumerate(diff):
        if limit is not None and i >= limit:
            remaining = len(diff) - limit
            print(f"  ... {remaining} more lines ...")
            break
        if line.startswith("+"):
            print(c(GREEN, line), end="")
        elif line.startswith("-"):
            print(c(RED, line), end="")
        elif line.startswith("@@"):
            print(c(CYAN, line), end="")
        else:
            print(line, end="")


def prompt_action(rel: Path, non_interactive: bool) -> str:
    """Returns 'accept', 'skip', or 'quit'."""
    if non_interactive:
        return "skip"
    while True:
        choice = input(f"\n  [{c(GREEN,'a')}]ccept  [{c(YELLOW,'s')}]kip  [{c(RED,'q')}]uit > ").strip().lower()
        if choice in ("a", "accept"):
            return "accept"
        if choice in ("s", "skip", ""):
            return "skip"
        if choice in ("q", "quit"):
            return "quit"


def collect_template_files(source: Path) -> list[Path]:
    """Return the relative paths the template owns. Symbolic links and junctions are never followed."""
    result: list[Path] = []
    for entry in TEMPLATE_OWNED:
        rel_entry = Path(entry)
        link = _link_in_tree(source, rel_entry)
        if link:
            print(f"  {c(YELLOW, 'SKIPPED')}  {entry} (link in the template: {link})")
            continue
        src_path = source / entry
        if src_path.is_file():
            result.append(rel_entry)
        elif src_path.is_dir():
            for dirpath, dirnames, filenames in os.walk(src_path, followlinks=False):
                base = Path(dirpath)
                for d_name in sorted(dirnames):
                    if _is_link(base / d_name):
                        print(f"  {c(YELLOW, 'SKIPPED')}  {(base / d_name).relative_to(source).as_posix()} (link in the template)")
                dirnames[:] = sorted(d for d in dirnames if d != "__pycache__" and not _is_link(base / d))
                for name in sorted(filenames):
                    full = base / name
                    rel = full.relative_to(source)
                    if "__pycache__" in rel.parts:
                        continue
                    if _is_link(full):
                        print(f"  {c(YELLOW, 'SKIPPED')}  {rel.as_posix()} (link in the template)")
                        continue
                    result.append(rel)
    return result


# ─── Shared merge data ────────────────────────────────────────────────────────

VSCODE_SETTINGS = ".vscode/settings.json"
VSCODE_TASKS = ".vscode/tasks.json"
CLAUDE_SETTINGS = ".claude/settings.json"
TEMPLATE_VSCODE_SETTINGS = ".ai/reference/templates/vscode/settings.json"
TEMPLATE_VSCODE_TASKS = ".ai/reference/templates/vscode/tasks.json"
MERGE_RULES = ".ai/reference/templates/merge-rules.json"

_CLAUDE_LIST_KEYS = ("allow", "deny", "ask", "additionalDirectories")
# Added without approval: they only narrow what runs. Every other permission entry needs a yes.
_CLAUDE_TIGHTENING_KEYS = ("deny", "ask")
_CLAUDE_OWN_KEYS = ("hooks", "permissions", "enabledPlugins")


@dataclass
class MergeRules:
    pinned: frozenset  # .vscode/settings.json keys the template always wins on
    legacy_hooks: frozenset  # .claude/settings.json hook commands to remove
    found: bool  # False when the template has no merge-rules.json


def load_merge_rules(source: Path) -> MergeRules:
    """Read the shared merge data. Raises ValueError when the file is not valid JSON or is a link."""
    if _link_in_tree(source, Path(MERGE_RULES)):
        raise ValueError(f"{MERGE_RULES} is a link in the template (not read)")
    path = source / MERGE_RULES
    if not path.is_file():
        return MergeRules(frozenset(), LEGACY_HOOK_COMMANDS_FALLBACK, False)
    data = json.loads(path.read_text(encoding="utf-8"))
    pinned = frozenset(data.get("vscode", {}).get("pinnedSettings", []))
    legacy = data.get("claude", {}).get("legacyHookCommands")
    legacy_set = frozenset(legacy) if legacy is not None else LEGACY_HOOK_COMMANDS_FALLBACK
    return MergeRules(pinned, legacy_set, True)


# ─── Merge result ─────────────────────────────────────────────────────────────


@dataclass
class MergeOutcome:
    rel: str
    status: str = "unchanged"  # created | merged | unchanged | error
    added: list = field(default_factory=list)
    removed: list = field(default_factory=list)
    pinned: list = field(default_factory=list)
    conflicts: list = field(default_factory=list)  # project value kept, template value differs
    error: str = ""
    new_text: Optional[str] = None
    bom: bool = False
    declined: list = field(default_factory=list)  # items not applied (no approval, or dry run)
    old_text: Optional[str] = None  # project text before the merge, for the full diff


def _error_outcome(rel: str, message: str) -> MergeOutcome:
    out = MergeOutcome(rel, status="error", error=message)
    _print_outcome(out)
    return out


def _same(a: Any, b: Any) -> bool:
    """Strict equality: JSON true is not 1, and 1 is not 1.0 for this purpose."""
    return json.dumps(a, sort_keys=True) == json.dumps(b, sort_keys=True)


def _py_at(root: Any, path: tuple) -> dict:
    node = root
    for step in path:
        node = node[step]
    if not isinstance(node, dict):
        raise jsonc_merge.JsoncError(f"{'/'.join(path) or '<root>'} is not an object")
    return node


def _merge_object(text: str, path: tuple, src: dict, out: MergeOutcome,
                  *, approvals: Approvals, pinned: frozenset = frozenset(), top: bool = False) -> str:
    """Merge template object ``src`` into the target object at ``path``.

    A missing key is added once approved. Objects merge recursively. A differing scalar or
    array keeps the project value and is reported as a conflict. A pinned top-level key is
    replaced with the template value only when the user approves the pin.
    """
    target = _py_at(jsonc_merge.load(text), path)
    for key, src_val in src.items():
        label = " > ".join((*path, key))
        if key not in target:
            if not approvals.approve("new setting", f"{label} = {json.dumps(src_val)}"):
                out.declined.append(label)
                continue
            text = jsonc_merge.add_member(text, path, key, src_val)
            out.added.append(label)
            continue
        tgt_val = target[key]
        if isinstance(src_val, dict) and isinstance(tgt_val, dict):
            text = _merge_object(text, (*path, key), src_val, out, approvals=approvals)
        elif _same(src_val, tgt_val):
            continue
        elif top and key in pinned:
            detail = f"{key}: project {json.dumps(tgt_val)} -> template {json.dumps(src_val)}"
            if approvals.approve("pin VS Code setting", detail):
                text = jsonc_merge.set_member(text, path, key, src_val)
                out.pinned.append(key)
            else:
                out.declined.append(f"pin {key}")
                out.conflicts.append(label)
        else:
            out.conflicts.append(label)
    return text


# ─── .vscode/settings.json and .vscode/tasks.json ────────────────────────────


def _read_verbatim(path: Path) -> str:
    """The file's text exactly as stored (line endings kept, byte-order mark dropped)."""
    return path.read_bytes().decode("utf-8-sig")


def _settings_builder(fragment: dict, raw: str, pinned: frozenset, approvals: Approvals):
    def build(text: Optional[str], out: MergeOutcome) -> Optional[str]:
        if text is None:
            # A missing file is created from the fragment as shipped, but only after the user
            # has seen all of it.
            if not approvals.approve("create file", f"{VSCODE_SETTINGS} from the template:\n{raw.rstrip()}"):
                return None
            return raw
        return _merge_object(text, (), fragment, out, approvals=approvals, pinned=pinned, top=True)
    return build


def _tasks_builder(fragment: dict, raw: str, approvals: Approvals):
    def build(text: Optional[str], out: MergeOutcome) -> Optional[str]:
        if text is None:
            if not approvals.approve("create file", f"{VSCODE_TASKS} from the template:\n{raw.rstrip()}"):
                return None
            return raw
        root = jsonc_merge.load(text)
        if not isinstance(root, dict):
            raise jsonc_merge.JsoncError("top-level value is not an object")
        if "version" not in root and "version" in fragment:
            text = jsonc_merge.add_member(text, (), "version", fragment["version"], first=True)
            out.added.append("version")
        if "tasks" not in jsonc_merge.load(text):
            text = jsonc_merge.add_member(text, (), "tasks", [])
        tasks = jsonc_merge.load(text)["tasks"]
        if not isinstance(tasks, list):
            raise jsonc_merge.JsoncError("'tasks' is not an array")
        labels = {t.get("label") for t in tasks if isinstance(t, dict)}
        for task in fragment.get("tasks", []):
            label = task.get("label")
            if label in labels:
                continue  # an existing task with this label is kept unchanged
            # A task runs a command, so each new one is shown in full before it is added.
            if not approvals.approve("new VS Code task", json.dumps(task, indent=2)):
                out.declined.append(f"task {label!r}")
                continue
            text = jsonc_merge.append_element(text, ("tasks",), task)
            labels.add(label)
            out.added.append(f"task {label!r}")
        return text
    return build


def merge_vscode_files(source: Path, target: Path, dry_run: bool, approvals: Approvals) -> list[MergeOutcome]:
    """Merge the template's VS Code fragments into the project's .vscode files."""
    outcomes: list[MergeOutcome] = []
    pairs = (
        (VSCODE_SETTINGS, TEMPLATE_VSCODE_SETTINGS),
        (VSCODE_TASKS, TEMPLATE_VSCODE_TASKS),
    )
    if not any((source / frag).is_file() for _, frag in pairs):
        return outcomes  # template predates the VS Code fragments
    try:
        rules = load_merge_rules(source)
    except ValueError as exc:
        return [_error_outcome(rel, f"{MERGE_RULES}: {exc}") for rel, _ in pairs]

    for rel, frag_rel in pairs:
        frag_path = source / frag_rel
        if _link_in_tree(source, Path(frag_rel)):
            outcomes.append(_error_outcome(rel, f"{frag_rel} is a link in the template (not read)"))
            continue
        if not frag_path.is_file():
            print(f"  {c(CYAN, 'SKIPPED')}   {rel} (template has no {frag_rel})")
            continue
        try:
            fragment = json.loads(frag_path.read_text(encoding="utf-8"))
        except ValueError as exc:
            outcomes.append(_error_outcome(rel, f"{frag_rel}: {exc}"))
            continue
        if rel == VSCODE_SETTINGS:
            build = _settings_builder(fragment, _read_verbatim(frag_path), rules.pinned, approvals)
        else:
            build = _tasks_builder(fragment, _read_verbatim(frag_path), approvals)
        outcomes.append(_merge_file(rel, target, dry_run, build))
    return outcomes


# ─── .claude/settings.json ────────────────────────────────────────────────────


def _group_commands(group: Any) -> set:
    if not isinstance(group, dict):
        return set()
    return {h["command"] for h in group.get("hooks", [])
            if isinstance(h, dict) and "command" in h}


def _remove_legacy_hooks(text: str, legacy: frozenset, out: MergeOutcome) -> str:
    """Remove exactly the legacy hook commands. Groups left empty are removed too."""
    while True:
        hooks = jsonc_merge.load(text).get("hooks", {})
        if not isinstance(hooks, dict):
            raise jsonc_merge.JsoncError("'hooks' is not an object")
        found = None
        for event, groups in hooks.items():
            if not isinstance(groups, list):
                continue
            for gi, group in enumerate(groups):
                inner = group.get("hooks", []) if isinstance(group, dict) else []
                for hi, hook in enumerate(inner):
                    if isinstance(hook, dict) and hook.get("command") in legacy:
                        found = (event, gi, hi, hook["command"], len(inner), len(groups))
                        break
                if found:
                    break
            if found:
                break
        if found is None:
            return text
        event, gi, hi, command, inner_count, group_count = found
        out.removed.append(f"legacy hook [{event}]: {command.splitlines()[0][:70]} ...")
        text = jsonc_merge.remove_element(text, ("hooks", event, gi, "hooks"), hi)
        if inner_count == 1:
            text = jsonc_merge.remove_element(text, ("hooks", event), gi)
            if group_count == 1:
                text = jsonc_merge.remove_member(text, ("hooks",), event)


def _add_template_hooks(text: str, template_hooks: dict, out: MergeOutcome, approvals: Approvals) -> str:
    """Add each template hook group whose commands the project lacks, once the user approves it.

    A hook runs a command on every matching event, so each new group is printed in full first.
    """
    for event, groups in template_hooks.items():
        for group in groups:
            wanted = _group_commands(group)
            if not wanted:
                continue
            hooks = jsonc_merge.load(text).get("hooks")
            if hooks is not None and not isinstance(hooks, dict):
                raise jsonc_merge.JsoncError("'hooks' is not an object")
            existing: set = set()
            current = (hooks or {}).get(event, [])
            if not isinstance(current, list):
                raise jsonc_merge.JsoncError(f"hooks.{event} is not an array")
            for g in current:
                existing |= _group_commands(g)
            if wanted <= existing:
                continue
            if not approvals.approve("hook", f"[{event}]\n{json.dumps(group, indent=2)}"):
                out.declined.append(f"hook [{event}]: {', '.join(sorted(wanted))}")
                continue
            if hooks is None:
                text = jsonc_merge.add_member(text, (), "hooks", {})
            if event in jsonc_merge.load(text)["hooks"]:
                text = jsonc_merge.append_element(text, ("hooks", event), group)
            else:
                text = jsonc_merge.add_member(text, ("hooks",), event, [group])
            out.added.append(f"hook [{event}]: {', '.join(sorted(wanted))}")
    return text


def _union_permissions(text: str, template_perms: dict, out: MergeOutcome, approvals: Approvals) -> str:
    """Add template permission entries the project lacks, in the project's order.

    Deny and ask entries only narrow what runs, so they are added directly. Every other entry
    (allow, additionalDirectories) widens access and needs a yes.
    """
    for key in _CLAUDE_LIST_KEYS:
        for val in template_perms.get(key) or []:
            if val in _permission_list(text, key):
                continue
            if key not in _CLAUDE_TIGHTENING_KEYS and not approvals.approve(
                "permission", f"permissions.{key}: {val!r}"
            ):
                out.declined.append(f"permissions.{key}: {val!r}")
                continue
            text = _ensure_permission_list(text, key)
            text = jsonc_merge.append_element(text, ("permissions", key), val)
            out.added.append(f"permissions.{key}: {val!r}")
    return text


def _claude_builder(template: dict, raw: str, legacy: frozenset, approvals: Approvals):
    top = {k: v for k, v in template.items() if k not in _CLAUDE_OWN_KEYS}

    def build(text: Optional[str], out: MergeOutcome) -> Optional[str]:
        if text is None:
            # A missing settings file is created from the template only after the user has seen
            # every hook and permission it carries.
            if not approvals.approve("create file", f"{CLAUDE_SETTINGS} from the template:\n{raw.rstrip()}"):
                return None
            return raw
        root = jsonc_merge.load(text)
        if not isinstance(root, dict):
            raise jsonc_merge.JsoncError("top-level value is not an object")
        text = _remove_legacy_hooks(text, legacy, out)
        # Walk the template in its own order so new top-level keys are appended in that order.
        for key, value in template.items():
            if key == "hooks":
                text = _add_template_hooks(text, value, out, approvals)
            elif key == "permissions":
                text = _union_permissions(text, value, out, approvals)
            elif key in top:
                text = _merge_object(text, (), {key: value}, out, approvals=approvals)
        return text
    return build


def merge_settings_json(source: Path, target: Path, dry_run: bool, approvals: Approvals) -> Optional[MergeOutcome]:
    """Merge the template's .claude/settings.json into the project's copy."""
    template_path = source / CLAUDE_SETTINGS
    if _link_in_tree(source, Path(CLAUDE_SETTINGS)):
        return _error_outcome(CLAUDE_SETTINGS, "template copy is a link in the template (not read)")
    if not template_path.is_file():
        return None
    try:
        template = json.loads(template_path.read_text(encoding="utf-8"))
        rules = load_merge_rules(source)
    except ValueError as exc:
        return _error_outcome(CLAUDE_SETTINGS, f"template: {exc}")
    return _merge_file(CLAUDE_SETTINGS, target, dry_run,
                       _claude_builder(template, _read_verbatim(template_path), rules.legacy_hooks, approvals))


# ─── Shared file pipeline ─────────────────────────────────────────────────────


def _merge_file(rel: str, target: Path, dry_run: bool, build) -> MergeOutcome:
    """Read the target file, run ``build`` on it, and write only when the result is valid, approved and changed.

    A link anywhere on the way to the file refuses it: nothing is read or written through a link.
    ``build`` returns None when the user declined to create the file.
    """
    out = MergeOutcome(rel)
    unsafe = _unsafe_target(target, Path(rel))
    if unsafe:
        out.status = "error"
        out.error = unsafe
        _print_outcome(out)
        return out
    path = target / rel
    try:
        if path.exists():
            raw = path.read_bytes()
            out.bom = raw.startswith(codecs.BOM_UTF8)
            old = (raw[3:] if out.bom else raw).decode("utf-8")
            new = build(old, out)
            jsonc_merge.load(new)  # the result must still be valid JSONC
            if new == old:
                out.status = "unchanged"
            else:
                out.status = "merged"
                out.new_text = new
                out.old_text = old
        else:
            new = build(None, out)
            if new is None:
                out.status = "declined"
            else:
                jsonc_merge.load(new)
                out.status = "created"
                out.new_text = new
    except (ValueError, OSError) as exc:
        out.status = "error"
        out.error = str(exc)
        out.new_text = None
    _print_outcome(out)
    if out.status == "merged" and out.old_text is not None and out.new_text is not None:
        # The whole change is printed before it is written; each item was approved above.
        show_diff(out.new_text, out.old_text, Path(rel), limit=None)
    if out.new_text is not None and not dry_run:
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes((codecs.BOM_UTF8 if out.bom else b"") + out.new_text.encode("utf-8"))
    return out


def _print_outcome(out: MergeOutcome) -> None:
    if out.status == "created":
        print(f"  {c(GREEN, 'CREATED')}   {out.rel}")
    elif out.status == "declined":
        print(f"  {c(CYAN, 'DECLINED')}  {out.rel} (not created)")
    elif out.status == "unchanged":
        print(f"  {c(CYAN, 'UNCHANGED')} {out.rel}")
    elif out.status == "error":
        print(f"  {c(RED, 'ERROR')}     {out.rel}: {out.error} (nothing written)")
    else:
        parts = [f"added {len(out.added)}"]
        if out.removed:
            parts.append(f"removed {len(out.removed)}")
        parts.append(f"pinned {len(out.pinned)}")
        head = f"  {c(YELLOW, 'MERGED')}    {out.rel}: " + ", ".join(parts)
        if out.conflicts:
            head += "; conflicts kept: " + ", ".join(out.conflicts)
        print(head)
        for item in out.added:
            print(f"             + {item}")
        for item in out.removed:
            print(f"             - {item}")
        for key in out.pinned:
            print(f"             ~ pinned {key} (approved template value)")
    if out.status != "error":
        for item in out.declined:
            print(f"             - not applied: {item}")


# ─── Main ─────────────────────────────────────────────────────────────────────

def _fetch_failed(tmpdir: str, detail: str) -> NoReturn:
    shutil.rmtree(tmpdir, ignore_errors=True)
    print(c(RED, f"ERROR: could not fetch the template:\n{detail}"))
    sys.exit(1)


def _fetch_source(raw_source: str, ref: Optional[str], tmpdir: str) -> Path:
    """Fetch the template into the empty ``tmpdir``.

    Without ``ref`` this is a shallow clone of the default branch. With ``ref`` it is a shallow
    fetch of exactly that tag, branch or commit, and the resolved commit is printed so the pin
    can be recorded. git never prompts for credentials here: a private source fails instead.
    """
    if not raw_source.startswith(("https://", "git@")):
        raw_source = str(Path(raw_source).resolve())
    if raw_source.startswith("-"):
        _fetch_failed(tmpdir, "the source must not start with '-'")
    env = dict(os.environ, GIT_TERMINAL_PROMPT="0")
    if ref is None:
        print(f"\n{c(BOLD, 'Cloning template ...')}")
        print(f"  {raw_source}")
        steps = [["git", "clone", "--depth", "1", raw_source, tmpdir]]
    else:
        print(f"\n{c(BOLD, 'Fetching template at a pinned ref ...')}")
        print(f"  {raw_source} @ {ref}")
        steps = [
            ["git", "-C", tmpdir, "init", "-q"],
            ["git", "-C", tmpdir, "fetch", "--depth", "1", "--no-tags", raw_source, ref],
            ["git", "-C", tmpdir, "checkout", "-q", "--detach", "FETCH_HEAD"],
        ]
    for cmd in steps:
        result = subprocess.run(cmd, capture_output=True, text=True, errors="replace", env=env)
        if result.returncode != 0:
            _fetch_failed(tmpdir, result.stderr.strip())
    # Printed with and without --ref, so an upgrade from a moving branch can be traced and repeated.
    head = subprocess.run(["git", "-C", tmpdir, "rev-parse", "HEAD"],
                          capture_output=True, text=True, errors="replace", env=env)
    print(f"  resolved to {head.stdout.strip()}")
    if ref is None:
        print(f"  (not pinned: this is the current default branch; repeat this version with --ref {head.stdout.strip()})")
    return Path(tmpdir)


def main() -> None:
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")

    parser = argparse.ArgumentParser(description="Upgrade a project from the AI template.")
    parser.add_argument("--source", required=True, help="Path to the template repository, or an https:// or git@ URL")
    parser.add_argument("--target", required=True, help="Path to the project to upgrade")
    parser.add_argument("--ref", default=None,
                        help="Pin the template to one tag, branch or commit (fetched shallow; the commit is printed)")
    parser.add_argument("--dry-run", action="store_true", help="Show what would happen without making changes")
    parser.add_argument("--non-interactive", action="store_true", help="Never prompt — copy new content, skip changed files and new scripts, apply no new hook, permission or setting")
    parser.add_argument("--allow-new-scripts", action="store_true",
                        help="With --non-interactive: also add new workflows, scripts and tests. Use only with a source you trust")
    parser.add_argument("--skills-only", action="store_true", help="Only sync .ai/skills/")
    args = parser.parse_args()

    target = Path(args.target).resolve()
    if not target.exists():
        print(c(RED, f"ERROR: target not found: {target}"))
        sys.exit(1)

    if args.ref is not None and (not REF_PATTERN.fullmatch(args.ref) or ".." in args.ref):
        print(c(RED, f"ERROR: --ref {args.ref!r} is not a valid tag, branch or commit name"))
        sys.exit(1)

    tmpdir = None
    raw_source = args.source
    if raw_source.startswith("http://"):
        print(c(RED, "ERROR: http:// sources are refused. Use https:// or git@."))
        sys.exit(1)
    if raw_source.startswith(("https://", "git@")) or args.ref is not None:
        tmpdir = tempfile.mkdtemp(prefix="upgrade-template-")
        source = _fetch_source(raw_source, args.ref, tmpdir)
    else:
        source = Path(raw_source).resolve()
        if not source.exists():
            print(c(RED, f"ERROR: source not found: {source}"))
            sys.exit(1)

    try:
        _run_upgrade(args, source, target, raw_source, tmpdir)
    finally:
        if tmpdir:
            shutil.rmtree(tmpdir, ignore_errors=True)


def _run_upgrade(args, source: Path, target: Path, raw_source: str, tmpdir) -> None:
    global TEMPLATE_OWNED, PROJECT_OWNED
    approvals = Approvals(args.dry_run, args.non_interactive)

    print(f"\n{c(BOLD, 'Template Upgrade')}")
    print(f"  Source : {raw_source}")
    print(f"  Target : {target}")
    if args.ref is not None:
        print(f"  Ref    : {args.ref}")
    if args.dry_run:
        print(f"  Mode   : {c(YELLOW, 'DRY RUN — no files will be written')}")
    elif args.non_interactive:
        print(f"  Mode   : non-interactive (new files copied, new scripts {'allowed' if args.allow_new_scripts else 'skipped'}, changed files skipped)")
    print()

    # ── Self-update: apply upgrade-template.py first if changed ──────────────
    self_result = self_update(source, target, args.dry_run, args.non_interactive)
    if self_result == "quit":
        print(c(YELLOW, "\nAborted by user."))
        return
    updated = self_result == "written"
    if updated:
        # Reload ownership tables only from a script that was actually written
        script_path = target / ".ai/scripts/upgrade-template.py"
        new_template, new_project = reload_ownership(script_path)
        if new_template:
            TEMPLATE_OWNED = new_template
        if new_project:
            PROJECT_OWNED = new_project

    # Regenerate file list AFTER any self-update so new ownership rules apply
    files = collect_template_files(source)
    if args.skills_only:
        files = [f for f in files if f.parts[0:2] == (".ai", "skills") or
                                      (len(f.parts) > 1 and f.parts[0] == ".ai" and f.parts[1] == "skills")]

    # Remove self from the remaining files: self_update handled it. A project without the script gets it as a new file.
    self_rel = Path(".ai/scripts/upgrade-template.py")
    if self_rel in files and (target / self_rel).exists():
        files.remove(self_rel)

    counts = {"added": 0, "updated": 0, "skipped_unchanged": 0,
              "skipped_project": 0, "skipped_diff": 0, "skipped_link": 0, "skipped_new": 0, "quit": False}
    if updated:
        counts["updated"] = 1  # already counted the self-update

    new_files: dict = {"content": [], "instructions": [], "executed": []}
    changed_files: list[Path] = []

    for rel in files:
        # Never touch project-owned paths
        if is_project_owned(rel):
            counts["skipped_project"] += 1
            continue

        unsafe = _unsafe_target(target, rel)
        if unsafe:
            print(f"  {c(YELLOW, 'SKIPPED')} {rel} ({unsafe})")
            counts["skipped_link"] += 1
        elif not (target / rel).exists():
            new_files[new_file_kind(rel)].append(rel)
        elif same_content((source / rel).read_bytes(), (target / rel).read_bytes()):
            counts["skipped_unchanged"] += 1
        else:
            changed_files.append(rel)

    # ── New files ────────────────────────────────────────────────────────────
    def add(rels: list) -> None:
        for rel in rels:
            print(f"  {c(GREEN, 'ADDED')}    {rel.as_posix()}")
            if not args.dry_run:
                (target / rel).parent.mkdir(parents=True, exist_ok=True)
                (target / rel).write_bytes(content_to_write(rel, (source / rel).read_bytes()))
            counts["added"] += 1

    def skip(rels: list) -> None:
        for rel in rels:
            print(f"  {c(CYAN, 'NOT ADDED')} {rel.as_posix()}")
        counts["skipped_new"] += len(rels)

    add(new_files["content"])

    instructions = new_files["instructions"]
    if instructions:
        listing = "\n".join(rel.as_posix() for rel in instructions)
        if args.dry_run or args.non_interactive:
            print(f"\n  {c(YELLOW, 'REVIEW')}   {len(instructions)} new skill, agent and instruction file(s) steer the model. Read them before use:")
            add(instructions)
        elif approvals.approve(f"add {len(instructions)} new skill, agent and instruction file(s); they steer the model", listing):
            add(instructions)
        else:
            skip(instructions)

    executed = new_files["executed"]
    if executed:
        kind = f"add {len(executed)} new file(s) that a tool or CI runs, or that decide what pip installs"
        if args.non_interactive and args.allow_new_scripts and not args.dry_run:
            print(f"\n  {c(YELLOW, 'REVIEW')}   {kind}: allowed by --allow-new-scripts")
            add(executed)
        elif approvals.approve(kind, "\n".join(rel.as_posix() for rel in executed)):
            add(executed)
        else:
            skip(executed)

    # ── Changed files ────────────────────────────────────────────────────────
    for rel in changed_files:
        src_data = (source / rel).read_bytes()
        tgt_file = target / rel
        tgt_data = tgt_file.read_bytes()
        print(f"\n  {c(YELLOW, 'CHANGED')}  {rel}")
        if is_binary(src_data) or is_binary(tgt_data):
            print(f"  binary file: project {len(tgt_data)} bytes, template {len(src_data)} bytes (no diff)")
        else:
            show_diff(read_text(source / rel), read_text(tgt_file), rel)

        action = prompt_action(rel, args.non_interactive)
        if action == "accept":
            print(f"  {c(GREEN, '→ accepted')}")
            if not args.dry_run:
                tgt_file.write_bytes(content_to_write(rel, src_data, tgt_data))
            counts["updated"] += 1
        elif action == "quit":
            print(c(YELLOW, "\nAborted by user."))
            counts["quit"] = True
            break
        else:
            print(f"  {c(CYAN, '→ skipped')}")
            counts["skipped_diff"] += 1

    # ─── Merge .vscode/*.json and .claude/settings.json ──────────────────────
    settings_errors = 0
    merge_declined = 0
    if not counts["quit"]:
        outcomes = merge_vscode_files(source, target, args.dry_run, approvals)
        claude_outcome = merge_settings_json(source, target, args.dry_run, approvals)
        if claude_outcome is not None:
            outcomes.append(claude_outcome)
        settings_errors = sum(1 for o in outcomes if o.status == "error")
        merge_declined = sum(len(o.declined) for o in outcomes)

    # ─── Post-sync: run sync-platforms.py in target ───────────────────────────
    # Every script started here was in the project already, or was added or accepted above.
    if not args.dry_run and not counts["quit"]:
        sync_script = target / ".ai" / "scripts" / "sync-platforms.py"
        if not sync_script.exists():
            # A project that predates the rename.
            sync_script = target / ".ai" / "scripts" / "sync-skills.py"
        if sync_script.exists():
            print(f"\n{c(CYAN, 'Syncing skills to Claude Code and GitHub Copilot targets ...')}")
            result = subprocess.run(
                [sys.executable, str(sync_script)],
                cwd=str(target),
                capture_output=True,
                text=True,
                errors="replace",
            )
            if result.returncode == 0:
                print(c(GREEN, "  ✓ Skills synced"))
            else:
                print(c(YELLOW, f"  ⚠ {sync_script.name} exited {result.returncode}"))
                if result.stderr:
                    print(f"    {result.stderr.strip()}")
        else:
            print(f"\n{c(YELLOW, 'Note:')} run /sync-platforms in the target project to sync the platform junctions")

        sync_agents = target / ".ai" / "scripts" / "sync-agents.py"
        if sync_agents.exists():
            print(f"\n{c(CYAN, 'Syncing agents to Claude Code and GitHub Copilot targets ...')}")
            result = subprocess.run(
                [sys.executable, str(sync_agents)],
                cwd=str(target),
                capture_output=True,
                text=True,
                errors="replace",
            )
            if result.returncode == 0:
                print(c(GREEN, "  ✓ Agents synced"))
            else:
                print(c(YELLOW, f"  ⚠ sync-agents.py exited {result.returncode}"))
                if result.stderr:
                    print(f"    {result.stderr.strip()}")
        # no else: agents dir is new; older targets may not have sync-agents.py yet

        # Regenerate the Copilot file from the project's AGENTS.md. The project-owned
        # marked block survives regeneration (see sync-instructions.py).
        sync_instructions = target / ".ai" / "scripts" / "sync-instructions.py"
        if sync_instructions.exists():
            print(f"\n{c(CYAN, 'Regenerating .github/copilot-instructions.md from AGENTS.md ...')}")
            result = subprocess.run(
                [sys.executable, str(sync_instructions)],
                cwd=str(target),
                capture_output=True,
                text=True,
                errors="replace",
            )
            if result.returncode == 0:
                print(c(GREEN, "  ✓ Copilot instructions regenerated"))
            else:
                print(c(YELLOW, f"  ⚠ sync-instructions.py exited {result.returncode}"))
                if result.stderr:
                    print(f"    {result.stderr.strip()}")

    # Prompts were converted to skills. The project's .ai/prompts is kept, never deleted.
    if (target / ".ai" / "prompts").is_dir():
        print(f"\n{c(YELLOW, 'Notice:')} .ai/prompts/ is still in this project. Prompts are now skills in "
              ".ai/skills/ (Claude Code and Copilot both load them). The project's .ai/prompts is "
              "no longer linked to any tool and was not deleted; remove it once you have moved any "
              "custom prompts into .ai/skills/.")

    # ─── Summary ──────────────────────────────────────────────────────────────
    print(f"\n{c(BOLD, 'Summary')}")
    print(f"  {c(GREEN,  str(counts['added'])    ):>6}  added")
    print(f"  {c(GREEN,  str(counts['updated'])  ):>6}  updated")
    print(f"  {c(CYAN,   str(counts['skipped_unchanged'])):>6}  unchanged (skipped)")
    print(f"  {c(YELLOW, str(counts['skipped_diff'])):>6}  changed but kept project version")
    print(f"  {c(YELLOW, str(counts['skipped_new'])):>6}  new but not added (no approval; listed above)")
    print(f"  {c(YELLOW, str(counts['skipped_project'])):>6}  project-owned (never touched)")
    print(f"  {c(YELLOW, str(counts['skipped_link'])):>6}  skipped: a link on the path")
    if merge_declined:
        print(c(YELLOW, f"  {merge_declined} merge item(s) not applied (declined, or no approval in this run)"))
    if settings_errors:
        print(c(RED, f"  {settings_errors} settings file(s) could not be merged and were not written (see above)"))

    if args.dry_run:
        print(f"\n{c(YELLOW, 'Dry run — no files were written.')}")
    elif not counts["quit"]:
        print(f"\n{c(GREEN, '✓ Upgrade complete.')}")


if __name__ == "__main__":
    main()
