"""Tests for the adapter rules in .ai/scripts/sync-platforms.py.

Prompt adapters (.claude/commands, .github/prompts) are linked to .ai/prompts/
only while that directory holds at least one file. Otherwise they are legacy:
removed when they are links or empty directories, and real content is reported
as CONFLICT and left in place.

A skills or agents adapter that holds the project's own files gets one link per
item instead, and those files are never touched. Every test works in a temporary directory; the
script's SCRIPT_DIR is redirected there, so the real repository is never touched.
"""

import importlib.util
import json
import shutil
import subprocess
import sys
from pathlib import Path

import pytest

TESTS_DIR = Path(__file__).resolve().parent
SCRIPT = TESTS_DIR.parent / "scripts" / "sync-platforms.py"

_spec = importlib.util.spec_from_file_location("sync_platforms_under_test", SCRIPT)
sp = importlib.util.module_from_spec(_spec)
sys.modules[_spec.name] = sp
_spec.loader.exec_module(sp)

CLAUDE_COMMANDS = ".claude/commands"
COPILOT_PROMPTS = ".github/prompts"


@pytest.fixture
def root(tmp_path, monkeypatch) -> Path:
    """A fake repository root. sync-platforms resolves every path against SCRIPT_DIR."""
    monkeypatch.setattr(sp, "SCRIPT_DIR", tmp_path)
    return tmp_path


def _add_prompt(root: Path, name: str = "sample.prompt.md") -> None:
    prompts = root / ".ai" / "prompts"
    prompts.mkdir(parents=True, exist_ok=True)
    (prompts / name).write_text("# sample prompt\n", encoding="utf-8")


def _legacy_link(root: Path, rel: str) -> None:
    """A link at rel pointing at a directory that holds nothing the template owns."""
    source = root / "legacy-source"
    source.mkdir(exist_ok=True)
    assert sp._create_link(root / rel, source), f"could not create link at {rel}"


def _is_link(path: Path) -> bool:
    return sp._is_link(path)


# ─── prompts_active ──────────────────────────────────────────────────────────

def test_prompts_inactive_when_dir_absent(root):
    assert sp.prompts_active() is False


def test_prompts_inactive_when_dir_empty(root):
    (root / ".ai" / "prompts").mkdir(parents=True)
    assert sp.prompts_active() is False


def test_prompts_inactive_when_only_subdirectories(root):
    (root / ".ai" / "prompts" / "empty-sub").mkdir(parents=True)
    assert sp.prompts_active() is False


def test_prompts_active_with_nested_file(root):
    nested = root / ".ai" / "prompts" / "group"
    nested.mkdir(parents=True)
    (nested / "deep.prompt.md").write_text("x", encoding="utf-8")
    assert sp.prompts_active() is True


# ─── no prompts: links are removed ───────────────────────────────────────────

@pytest.mark.parametrize("prompts_state", ["absent", "empty"])
def test_no_prompts_removes_prompt_links(root, prompts_state, capsys):
    if prompts_state == "empty":
        (root / ".ai" / "prompts").mkdir(parents=True)
    _legacy_link(root, CLAUDE_COMMANDS)
    _legacy_link(root, COPILOT_PROMPTS)

    assert sp.sync_all(dry_run=False, tools=("claude", "copilot")) == 0

    assert not _is_link(root / CLAUDE_COMMANDS)
    assert not (root / CLAUDE_COMMANDS).exists()
    assert not _is_link(root / COPILOT_PROMPTS)
    assert not (root / COPILOT_PROMPTS).exists()
    out = capsys.readouterr().out
    assert "prompt adapters are legacy" in out
    assert "REMOVE" in out


def test_no_prompts_removes_empty_prompt_directories(root):
    (root / CLAUDE_COMMANDS).mkdir(parents=True)
    (root / COPILOT_PROMPTS).mkdir(parents=True)

    assert sp.sync_all(dry_run=False, tools=("claude", "copilot")) == 0

    assert not (root / CLAUDE_COMMANDS).exists()
    assert not (root / COPILOT_PROMPTS).exists()


def test_no_prompts_still_removes_retired_instructions_link(root):
    _legacy_link(root, ".claude/instructions")
    _add_prompt(root)  # prompts state must not affect the always-legacy instructions path

    assert sp.sync_all(dry_run=False, tools=("claude",)) == 0

    assert not (root / ".claude" / "instructions").exists()
    assert not _is_link(root / ".claude" / "instructions")


# ─── prompts with files: links are created ───────────────────────────────────

def test_prompts_with_file_creates_both_links(root, capsys):
    _add_prompt(root)

    assert sp.sync_all(dry_run=False, tools=("claude", "copilot")) == 0

    prompts = root / ".ai" / "prompts"
    for rel in (CLAUDE_COMMANDS, COPILOT_PROMPTS):
        link = root / rel
        assert _is_link(link), f"{rel} should be a link"
        assert (link / "sample.prompt.md").is_file(), f"{rel} should expose the prompt file"
    assert "linking prompt adapters" in capsys.readouterr().out
    assert prompts.is_dir()


def test_prompts_link_is_idempotent(root, capsys):
    _add_prompt(root)
    assert sp.sync_all(dry_run=False, tools=("claude", "copilot")) == 0
    capsys.readouterr()

    assert sp.sync_all(dry_run=False, tools=("claude", "copilot")) == 0

    out = capsys.readouterr().out
    assert f"OK       {CLAUDE_COMMANDS} -> .ai/prompts" in out
    assert f"OK       {COPILOT_PROMPTS} -> .ai/prompts" in out


def test_prompts_respect_tool_selection(root):
    _add_prompt(root)

    assert sp.sync_all(dry_run=False, tools=("copilot",)) == 0

    assert _is_link(root / COPILOT_PROMPTS)
    assert not (root / CLAUDE_COMMANDS).exists()


def test_dry_run_creates_nothing(root):
    _add_prompt(root)

    assert sp.sync_all(dry_run=True, tools=("claude", "copilot")) == 0

    assert not (root / CLAUDE_COMMANDS).exists()
    assert not (root / COPILOT_PROMPTS).exists()


# ─── real content is never deleted ───────────────────────────────────────────

def test_real_prompts_dir_with_files_is_conflict_when_prompts_active(root, capsys):
    _add_prompt(root)
    real = root / COPILOT_PROMPTS
    real.mkdir(parents=True)
    (real / "hand-written.prompt.md").write_text("keep me", encoding="utf-8")

    assert sp.sync_all(dry_run=False, tools=("claude", "copilot")) == 0

    assert not _is_link(real), "a real directory must not be replaced by a link"
    assert (real / "hand-written.prompt.md").read_text(encoding="utf-8") == "keep me"
    assert f"CONFLICT {COPILOT_PROMPTS} -> .ai/prompts" in capsys.readouterr().out


def test_real_prompts_dir_with_files_is_conflict_when_prompts_inactive(root, capsys):
    real = root / COPILOT_PROMPTS
    real.mkdir(parents=True)
    (real / "hand-written.prompt.md").write_text("keep me", encoding="utf-8")

    assert sp.sync_all(dry_run=False, tools=("copilot",)) == 0

    assert (real / "hand-written.prompt.md").read_text(encoding="utf-8") == "keep me"
    assert "CONFLICT     .github/prompts" in capsys.readouterr().out


def test_real_claude_commands_with_files_is_conflict_and_kept(root):
    real = root / CLAUDE_COMMANDS
    real.mkdir(parents=True)
    (real / "old.md").write_text("keep me", encoding="utf-8")

    assert sp.sync_all(dry_run=False, tools=("claude",)) == 0

    assert (real / "old.md").read_text(encoding="utf-8") == "keep me"


def test_remove_legacy_targets_never_deletes_real_files(root):
    real = root / COPILOT_PROMPTS
    real.mkdir(parents=True)
    (real / "keep.md").write_text("x", encoding="utf-8")

    removed, conflicts, failures = sp.remove_legacy_targets(dry_run=False, prompts_on=False)

    assert (real / "keep.md").is_file()
    assert COPILOT_PROMPTS in conflicts
    assert failures == 0
    assert removed == 0


# ─── junctions without a shell ───────────────────────────────────────────────

def test_link_round_trip_never_spawns_a_shell(root, monkeypatch):
    """Create and remove a link without cmd.exe, and leave the link's target intact."""
    calls = []
    monkeypatch.setattr(subprocess, "run", lambda *a, **k: calls.append(a) or None)
    source = root / "canonical"
    source.mkdir()
    (source / "item.md").write_text("x", encoding="utf-8")
    link = root / ".claude" / "skills"

    assert sp._create_link(link, source)
    assert (link / "item.md").exists()
    assert sp._rmdir(link)
    assert not _is_link(link)
    assert (source / "item.md").exists(), "removing the link must not delete its target"
    assert calls == [], "junction handling must not spawn a process"


# ─── own skills and agents next to the template's ────────────────────────────

OWN_SKILL = ".claude/skills/own-report/SKILL.md"


def _write(root: Path, rel: str, text: str) -> None:
    path = root / rel
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text, encoding="utf-8")


def _read(root: Path, rel: str) -> str:
    return (root / rel).read_text(encoding="utf-8")


@pytest.fixture
def mixed(root) -> Path:
    """A project with committed skills and agents of its own in the Claude folders."""
    _write(root, ".ai/skills/architect/SKILL.md", "architect\n")
    _write(root, ".ai/skills/review/SKILL.md", "review\n")
    _write(root, ".ai/agents/lead.md", "lead\n")
    _write(root, ".ai/agents/tester.md", "tester\n")
    _write(root, OWN_SKILL, "mine\n")
    _write(root, ".claude/agents/own.md", "own\n")
    return root


def _sync_claude(dry_run: bool = False) -> None:
    assert sp.sync_all(dry_run=dry_run, tools=("claude",)) == 0


def test_mixed_folder_gets_one_link_per_item(mixed):
    _sync_claude()

    assert not _is_link(mixed / ".claude/skills")
    for rel in (".claude/skills/architect", ".claude/skills/review", ".claude/agents/lead.md"):
        assert _is_link(mixed / rel), rel
    assert _read(mixed, ".claude/skills/architect/SKILL.md") == "architect\n"
    assert _read(mixed, ".claude/agents/lead.md") == "lead\n"
    assert _read(mixed, OWN_SKILL) == "mine\n"
    assert _read(mixed, ".claude/agents/own.md") == "own\n"


def test_own_item_wins_and_only_that_item_is_a_conflict(mixed, capsys):
    _write(mixed, ".claude/skills/review/SKILL.md", "my review\n")
    _write(mixed, ".claude/agents/lead.md", "my lead\n")

    _sync_claude()

    out = capsys.readouterr().out
    assert "CONFLICT .claude/skills/review " in out
    assert "CONFLICT .claude/agents/lead.md " in out
    assert "CONFLICT .claude/skills ->" not in out
    assert "move its files" not in out
    assert _read(mixed, ".claude/skills/review/SKILL.md") == "my review\n"
    assert _read(mixed, ".claude/agents/lead.md") == "my lead\n"
    assert _is_link(mixed / ".claude/skills/architect")


def test_second_sync_of_a_mixed_folder_changes_nothing(mixed, capsys):
    _sync_claude()
    capsys.readouterr()

    _sync_claude()

    assert "\n0 item(s) changed." in capsys.readouterr().out


def test_dry_run_of_a_mixed_folder_writes_nothing(mixed, capsys):
    _sync_claude(dry_run=True)

    out = capsys.readouterr().out
    assert "WOULD CREATE .claude/skills/architect -> .ai/skills/architect" in out
    assert "WOULD CREATE .claude/agents/lead.md -> .ai/agents/lead.md" in out
    assert not (mixed / ".claude/skills/architect").exists()
    assert not (mixed / ".claude/agents/lead.md").exists()
    assert not (mixed / ".ai/tmp").exists()


def test_removed_items_lose_their_link_and_own_links_stay(mixed):
    _sync_claude()
    _write(mixed, "elsewhere/SKILL.md", "elsewhere\n")
    assert sp._create_link(mixed / ".claude/skills/own-link", mixed / "elsewhere")
    assert sp._create_link(mixed / ".claude/skills/alias", mixed / ".ai/skills/architect")
    shutil.rmtree(mixed / ".ai/skills/review")
    (mixed / ".ai/agents/tester.md").unlink()

    _sync_claude()

    for rel in (".claude/skills/review", ".claude/agents/tester.md"):
        assert not _is_link(mixed / rel) and not (mixed / rel).exists(), rel
    for rel in (".claude/skills/own-link", ".claude/skills/alias", ".claude/skills/architect"):
        assert _is_link(mixed / rel), rel


def test_removed_source_folder_still_cleans_up_links(mixed):
    _sync_claude()
    shutil.rmtree(mixed / ".ai/skills")

    _sync_claude()

    assert not _is_link(mixed / ".claude/skills/architect")
    assert _read(mixed, OWN_SKILL) == "mine\n"


def test_copied_file_item_follows_its_source_until_edited(mixed, monkeypatch, capsys):
    monkeypatch.setattr(sp, "_link_file", lambda target, source: shutil.copyfile(source, target))
    _sync_claude()
    assert ".claude/agents/lead.md" in json.loads(_read(mixed, sp.RECORD_FILE))["files"]

    _write(mixed, ".ai/agents/lead.md", "lead v2\n")
    _sync_claude()
    assert _read(mixed, ".claude/agents/lead.md") == "lead v2\n"

    _write(mixed, ".claude/agents/tester.md", "my tester\n")
    capsys.readouterr()
    _sync_claude()
    assert "CONFLICT .claude/agents/tester.md " in capsys.readouterr().out

    (mixed / ".ai/agents/lead.md").unlink()
    (mixed / ".ai/agents/tester.md").unlink()
    _sync_claude()
    assert not (mixed / ".claude/agents/lead.md").exists()
    assert _read(mixed, ".claude/agents/tester.md") == "my tester\n"
